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
    /// Exams, manual assessments and answer keys.
    public static partial class DatabaseHelper
    {
        // ===================== EXAMS + ANSWER KEYS =====================

        public static int CreateExam(string title, string[] answers, string component = "", int? termId = null)
        {
            int targetTerm = termId ?? AppSession.ActiveTermId;
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            int examId;
            using (var cmd = new SqliteCommand(
                "INSERT INTO Exams (Title, ItemCount, CreatedAt, Component, IsManual, TermId) VALUES (@t, @n, @d, @c, 0, @term); SELECT last_insert_rowid();", conn, tx))
            {
                cmd.Parameters.AddWithValue("@t", title);
                cmd.Parameters.AddWithValue("@n", answers.Length);
                cmd.Parameters.AddWithValue("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                cmd.Parameters.AddWithValue("@c", component);
                cmd.Parameters.AddWithValue("@term", targetTerm);
                examId = Convert.ToInt32(cmd.ExecuteScalar());
            }

            for (int i = 0; i < answers.Length; i++)
            {
                using var cmd = new SqliteCommand(
                    "INSERT INTO AnswerKeys (ExamId, ItemNo, Answer) VALUES (@e, @i, @a)", conn, tx);
                cmd.Parameters.AddWithValue("@e", examId);
                cmd.Parameters.AddWithValue("@i", i + 1);
                cmd.Parameters.AddWithValue("@a", answers[i]);
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
            return examId;
        }

        public static int CreateManualAssessment(string title, int totalPoints, string component, int? termId = null)
        {
            int targetTerm = termId ?? AppSession.ActiveTermId;
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "INSERT INTO Exams (Title, ItemCount, CreatedAt, Component, IsManual, TermId) VALUES (@t, @n, @d, @c, 1, @term); SELECT last_insert_rowid();", conn);
            cmd.Parameters.AddWithValue("@t", title);
            cmd.Parameters.AddWithValue("@n", totalPoints);
            cmd.Parameters.AddWithValue("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.Parameters.AddWithValue("@c", component);
            cmd.Parameters.AddWithValue("@term", targetTerm);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public static void ConvertManualToExam(int examId, string title, string[] answers, string component)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            using (var cmd = new SqliteCommand(
                @"UPDATE Exams
                  SET Title = @t, ItemCount = @n, Component = @c, IsManual = 0
                  WHERE Id = @id AND IsManual = 1", conn, tx))
            {
                cmd.Parameters.AddWithValue("@t", title);
                cmd.Parameters.AddWithValue("@n", answers.Length);
                cmd.Parameters.AddWithValue("@c", component);
                cmd.Parameters.AddWithValue("@id", examId);
                if (cmd.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Assessment is not manual or no longer exists.");
            }

            using (var del = new SqliteCommand("DELETE FROM AnswerKeys WHERE ExamId = @id", conn, tx))
            {
                del.Parameters.AddWithValue("@id", examId);
                del.ExecuteNonQuery();
            }

            for (int i = 0; i < answers.Length; i++)
            {
                using var cmd = new SqliteCommand(
                    "INSERT INTO AnswerKeys (ExamId, ItemNo, Answer) VALUES (@e, @i, @a)", conn, tx);
                cmd.Parameters.AddWithValue("@e", examId);
                cmd.Parameters.AddWithValue("@i", i + 1);
                cmd.Parameters.AddWithValue("@a", answers[i]);
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
        }

        public static List<ExamInfo> GetExams() => GetExamsByTerm(null, includeManual: false);

        public static List<ExamInfo> GetAllAssessments() => GetExamsByTerm(null, includeManual: true);

        public static List<ExamInfo> GetExamsByTerm(int? termId, bool includeManual = false)
        {
            var list = new List<ExamInfo>();
            using var conn = Open();
            var clauses = new List<string>();
            if (!includeManual) clauses.Add("IsManual = 0");
            if (termId.HasValue) clauses.Add("TermId = @termId");
            string where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : "";

            using var cmd = new SqliteCommand(
                $"SELECT Id, Title, ItemCount, Component, IsManual, TermId FROM Exams {where} ORDER BY Id DESC", conn);
            if (termId.HasValue) cmd.Parameters.AddWithValue("@termId", termId.Value);

            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new ExamInfo(r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetString(3), r.GetInt32(4) == 1, r.GetInt32(5)));
            return list;
        }

        public static void SetExamComponent(int examId, string component)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("UPDATE Exams SET Component = @c WHERE Id = @id", conn);
            cmd.Parameters.AddWithValue("@c", component);
            cmd.Parameters.AddWithValue("@id", examId);
            cmd.ExecuteNonQuery();
        }

        public static void DeleteManualAssessment(int examId)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();
            using (var c1 = new SqliteCommand("DELETE FROM StudentGrades WHERE ExamId = @id", conn, tx))
            {
                c1.Parameters.AddWithValue("@id", examId);
                c1.ExecuteNonQuery();
            }
            using (var c2 = new SqliteCommand("DELETE FROM Exams WHERE Id = @id AND IsManual = 1", conn, tx))
            {
                c2.Parameters.AddWithValue("@id", examId);
                c2.ExecuteNonQuery();
            }
            tx.Commit();
        }

        public static (int ActiveResults, int DeletedResults, int RecordedGrades) GetExamDependencyCounts(int examId)
        {
            using var conn = Open();

            int active = 0, deleted = 0, grades = 0;
            using (var cmd = new SqliteCommand(@"
                SELECT
                    COALESCE(SUM(CASE WHEN Deleted = 0 THEN 1 ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN Deleted = 1 THEN 1 ELSE 0 END), 0)
                FROM ExamResults WHERE ExamId = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", examId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    active = r.GetInt32(0);
                    deleted = r.GetInt32(1);
                }
            }

            using (var cmd = new SqliteCommand("SELECT COUNT(1) FROM StudentGrades WHERE ExamId = @id", conn))
            {
                cmd.Parameters.AddWithValue("@id", examId);
                grades = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
            }

            return (active, deleted, grades);
        }

        public static void DeleteScannedExam(int examId)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            using (var c1 = new SqliteCommand(@"
                DELETE FROM StudentAnswers
                WHERE ResultId IN (SELECT Id FROM ExamResults WHERE ExamId = @id)", conn, tx))
            {
                c1.Parameters.AddWithValue("@id", examId);
                c1.ExecuteNonQuery();
            }
            using (var c2 = new SqliteCommand("DELETE FROM ExamResults WHERE ExamId = @id", conn, tx))
            {
                c2.Parameters.AddWithValue("@id", examId);
                c2.ExecuteNonQuery();
            }
            using (var c3 = new SqliteCommand("DELETE FROM AnswerKeys WHERE ExamId = @id", conn, tx))
            {
                c3.Parameters.AddWithValue("@id", examId);
                c3.ExecuteNonQuery();
            }
            using (var c4 = new SqliteCommand("DELETE FROM StudentGrades WHERE ExamId = @id", conn, tx))
            {
                c4.Parameters.AddWithValue("@id", examId);
                c4.ExecuteNonQuery();
            }
            using (var c5 = new SqliteCommand("DELETE FROM Exams WHERE Id = @id", conn, tx))
            {
                c5.Parameters.AddWithValue("@id", examId);
                c5.ExecuteNonQuery();
            }

            tx.Commit();
        }

        public static string[] GetAnswerKey(int examId)
        {
            var list = new List<string>();
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "SELECT Answer FROM AnswerKeys WHERE ExamId = @e ORDER BY ItemNo", conn);
            cmd.Parameters.AddWithValue("@e", examId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(r.GetString(0));
            return list.ToArray();
        }
    }
}
