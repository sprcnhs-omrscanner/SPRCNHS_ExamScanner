using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using OMR_Form.Services;

namespace OMR_Form
{
    /// Scan results: save, list, recycle bin, item analysis.
    public static partial class DatabaseHelper
    {
        // ===================== RESULTS =====================

        public static int SaveResult(int examId, string lrn, string name, string sourceFile, OmrResult result, int? studentId = null)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            if (studentId == null && !string.IsNullOrWhiteSpace(lrn))
            {
                using var find = new SqliteCommand("SELECT Id FROM Students WHERE Lrn = @l LIMIT 1", conn, tx);
                find.Parameters.AddWithValue("@l", lrn.Trim());
                object? o = find.ExecuteScalar();
                if (o != null && o != DBNull.Value) studentId = Convert.ToInt32(o);
            }

            int resultId;
            using (var cmd = new SqliteCommand(@"
                INSERT INTO ExamResults (ExamId, StudentId, StudentLrn, StudentName, SourceFile, Score, Total, Flagged, ScannedAt)
                VALUES (@e, @sid, @lrn, @name, @file, @score, @total, @flag, @d);
                SELECT last_insert_rowid();", conn, tx))
            {
                cmd.Parameters.AddWithValue("@e", examId);
                cmd.Parameters.AddWithValue("@sid", studentId.HasValue ? (object)studentId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@lrn", lrn);
                cmd.Parameters.AddWithValue("@name", name);
                cmd.Parameters.AddWithValue("@file", sourceFile);
                cmd.Parameters.AddWithValue("@score", result.Correct);
                cmd.Parameters.AddWithValue("@total", result.Total);
                cmd.Parameters.AddWithValue("@flag", result.Flagged);
                cmd.Parameters.AddWithValue("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                resultId = Convert.ToInt32(cmd.ExecuteScalar());
            }

            foreach (var q in result.Questions)
            {
                using var cmd = new SqliteCommand(@"
                    INSERT INTO StudentAnswers (ResultId, ItemNo, Detected, IsCorrect, Status)
                    VALUES (@r, @i, @det, @ok, @st)", conn, tx);
                cmd.Parameters.AddWithValue("@r", resultId);
                cmd.Parameters.AddWithValue("@i", q.Number);
                cmd.Parameters.AddWithValue("@det", q.Detected);
                cmd.Parameters.AddWithValue("@ok", q.Correct.HasValue ? (q.Correct.Value ? 1 : 0) : DBNull.Value);
                cmd.Parameters.AddWithValue("@st", q.Status);
                cmd.ExecuteNonQuery();
            }

            if (studentId.HasValue && ReadSetting(conn, tx, SettingAutoApply, "0") == "1")
            {
                using var auto = new SqliteCommand(@"
                    INSERT INTO StudentGrades (StudentId, ExamId, Grade, Source, UpdatedAt)
                    VALUES (@student, @exam, @score, 'scan', @updated)
                    ON CONFLICT(StudentId, ExamId) DO UPDATE SET
                        Grade = excluded.Grade, Source = 'scan', UpdatedAt = excluded.UpdatedAt
                    WHERE StudentGrades.Grade IS NULL OR StudentGrades.Source = 'scan'", conn, tx);
                auto.Parameters.AddWithValue("@student", studentId.Value);
                auto.Parameters.AddWithValue("@exam", examId);
                auto.Parameters.AddWithValue("@score", result.Correct);
                auto.Parameters.AddWithValue("@updated", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                auto.ExecuteNonQuery();
            }

            tx.Commit();
            return resultId;
        }

        public static DataTable GetResultsTable(int examId, bool deleted = false)
        {
            var table = new DataTable();
            using var conn = Open();
            string extra = deleted ? ", COALESCE(DeletedAt, '') AS 'Deleted on'" : "";
            using var cmd = new SqliteCommand($@"
                SELECT Id,
                       StudentName AS Name,
                       StudentLrn AS 'LRN / ID',
                       Score,
                       Total,
                       ROUND(100.0 * Score / Total, 1) AS Percent,
                       Flagged,
                       SourceFile AS 'File',
                       ScannedAt AS Scanned{extra}
                FROM ExamResults
                WHERE ExamId = @e AND Deleted = @d
                ORDER BY ScannedAt DESC, Id DESC", conn);
            cmd.Parameters.AddWithValue("@e", examId);
            cmd.Parameters.AddWithValue("@d", deleted ? 1 : 0);
            using var r = cmd.ExecuteReader();
            table.Load(r);
            return table;
        }

        public static int CountDeletedResults(int examId)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("SELECT COUNT(1) FROM ExamResults WHERE ExamId = @e AND Deleted = 1", conn);
            cmd.Parameters.AddWithValue("@e", examId);
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }

        public static List<int> GetDeletedResultIds(int examId)
        {
            var ids = new List<int>();
            using var conn = Open();
            using var cmd = new SqliteCommand("SELECT Id FROM ExamResults WHERE ExamId = @e AND Deleted = 1", conn);
            cmd.Parameters.AddWithValue("@e", examId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) ids.Add(r.GetInt32(0));
            return ids;
        }

        public static int SoftDeleteResults(IEnumerable<int> ids) => SetDeleted(ids, true);

        public static int RestoreResults(IEnumerable<int> ids) => SetDeleted(ids, false);

        private static int SetDeleted(IEnumerable<int> ids, bool deleted)
        {
            int changed = 0;
            using var conn = Open();
            using var tx = conn.BeginTransaction();
            foreach (int id in ids)
            {
                using var cmd = new SqliteCommand(
                    "UPDATE ExamResults SET Deleted = @d, DeletedAt = @t WHERE Id = @id", conn, tx);
                cmd.Parameters.AddWithValue("@d", deleted ? 1 : 0);
                cmd.Parameters.AddWithValue("@t", deleted ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") : DBNull.Value);
                cmd.Parameters.AddWithValue("@id", id);
                changed += cmd.ExecuteNonQuery();
            }
            tx.Commit();
            return changed;
        }

        public static int PurgeResults(IEnumerable<int> ids)
        {
            int purged = 0;
            using var conn = Open();
            using var tx = conn.BeginTransaction();
            foreach (int id in ids)
            {
                using (var answers = new SqliteCommand(@"
                    DELETE FROM StudentAnswers
                    WHERE ResultId = @id AND EXISTS (SELECT 1 FROM ExamResults WHERE Id = @id AND Deleted = 1)", conn, tx))
                {
                    answers.Parameters.AddWithValue("@id", id);
                    answers.ExecuteNonQuery();
                }
                using var res = new SqliteCommand("DELETE FROM ExamResults WHERE Id = @id AND Deleted = 1", conn, tx);
                res.Parameters.AddWithValue("@id", id);
                purged += res.ExecuteNonQuery();
            }
            tx.Commit();
            return purged;
        }

        public static List<ItemStat> GetItemAnalysis(int examId)
        {
            const string latest = @"
                WITH latest AS (
                    SELECT MAX(Id) AS Id FROM ExamResults
                    WHERE ExamId = @e AND Deleted = 0
                    GROUP BY COALESCE(CAST(StudentId AS TEXT), StudentLrn)
                )";

            var totals = new Dictionary<int, (int Total, int Correct)>();
            using var conn = Open();
            using (var cmd = new SqliteCommand(latest + @"
                SELECT sa.ItemNo, COUNT(*), SUM(CASE WHEN sa.IsCorrect = 1 THEN 1 ELSE 0 END)
                FROM StudentAnswers sa JOIN latest l ON l.Id = sa.ResultId
                GROUP BY sa.ItemNo", conn))
            {
                cmd.Parameters.AddWithValue("@e", examId);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    totals[r.GetInt32(0)] = (r.GetInt32(1), r.IsDBNull(2) ? 0 : r.GetInt32(2));
            }

            var wrong = new Dictionary<int, (string Option, int Count)>();
            using (var cmd = new SqliteCommand(latest + @"
                SELECT sa.ItemNo, sa.Detected, COUNT(*) AS c
                FROM StudentAnswers sa JOIN latest l ON l.Id = sa.ResultId
                WHERE sa.IsCorrect = 0 AND sa.Detected IN ('A','B','C','D')
                GROUP BY sa.ItemNo, sa.Detected", conn))
            {
                cmd.Parameters.AddWithValue("@e", examId);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    int item = r.GetInt32(0);
                    string option = r.GetString(1);
                    int count = r.GetInt32(2);
                    if (!wrong.TryGetValue(item, out var best) || count > best.Count)
                        wrong[item] = (option, count);
                }
            }

            return totals.OrderBy(t => t.Key)
                .Select(t =>
                {
                    wrong.TryGetValue(t.Key, out var w);
                    return new ItemStat(t.Key, t.Value.Total, t.Value.Correct, w.Option ?? "", w.Count);
                })
                .ToList();
        }
    }
}
