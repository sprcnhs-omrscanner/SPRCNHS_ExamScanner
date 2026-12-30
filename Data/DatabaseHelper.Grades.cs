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
    /// Grades the teacher records per student and assessment.
    public static partial class DatabaseHelper
    {
        // ===================== STUDENT GRADES =====================

        public static List<StudentGradeRow> GetStudentGrades(int studentId, string lrn)
            => GetStudentGradesByTerm(studentId, lrn, null);

        public static List<StudentGradeRow> GetStudentGradesByTerm(int studentId, string lrn, int? termId)
        {
            var list = new List<StudentGradeRow>();
            using var conn = Open();
            string termWhere = termId.HasValue ? "WHERE e.TermId = @termId" : "";
            using var cmd = new SqliteCommand($@"
                SELECT e.Id, e.Title, e.ItemCount,
                       (SELECT er.Score FROM ExamResults er
                         WHERE er.ExamId = e.Id AND er.Deleted = 0
                           AND (er.StudentId = @studentId OR (@lrn <> '' AND er.StudentLrn = @lrn))
                         ORDER BY er.ScannedAt DESC, er.Id DESC LIMIT 1) AS ScannedScore,
                       sg.Grade, COALESCE(sg.Source, ''), e.Component, e.IsManual,
                       e.TermId, COALESCE(t.Name, 'Term 1')
                FROM Exams e
                LEFT JOIN Terms t ON t.Id = e.TermId
                LEFT JOIN StudentGrades sg ON sg.ExamId = e.Id AND sg.StudentId = @studentId
                {termWhere}
                ORDER BY e.TermId DESC, e.Id DESC", conn);
            cmd.Parameters.AddWithValue("@lrn", lrn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            if (termId.HasValue) cmd.Parameters.AddWithValue("@termId", termId.Value);

            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new StudentGradeRow(r.GetInt32(0), r.GetString(1), r.GetInt32(2),
                    r.IsDBNull(3) ? null : r.GetDouble(3),
                    r.IsDBNull(4) ? null : r.GetDouble(4),
                    r.GetString(5), r.GetString(6), r.GetInt32(7) == 1,
                    r.GetInt32(8), r.GetString(9)));
            return list;
        }

        public static void SetStudentGrade(int studentId, int examId, double grade, string source)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand(@"
                INSERT INTO StudentGrades (StudentId, ExamId, Grade, Source, UpdatedAt)
                VALUES (@student, @exam, @grade, @source, @updated)
                ON CONFLICT(StudentId, ExamId) DO UPDATE SET
                    Grade=excluded.Grade, Source=excluded.Source, UpdatedAt=excluded.UpdatedAt", conn);
            cmd.Parameters.AddWithValue("@student", studentId);
            cmd.Parameters.AddWithValue("@exam", examId);
            cmd.Parameters.AddWithValue("@grade", grade);
            cmd.Parameters.AddWithValue("@source", source);
            cmd.Parameters.AddWithValue("@updated", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();
        }

        public static void ClearStudentGrade(int studentId, int examId)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "DELETE FROM StudentGrades WHERE StudentId=@student AND ExamId=@exam", conn);
            cmd.Parameters.AddWithValue("@student", studentId);
            cmd.Parameters.AddWithValue("@exam", examId);
            cmd.ExecuteNonQuery();
        }

        public static List<RecordedScore> GetRecordedScores() => GetRecordedScoresByTerm(null);

        public static List<RecordedScore> GetRecordedScoresByTerm(int? termId)
        {
            var list = new List<RecordedScore>();
            using var conn = Open();
            string where = termId.HasValue ? "AND e.TermId = @termId" : "";
            using var cmd = new SqliteCommand($@"
                SELECT g.StudentId, e.Id, e.Title, e.Component, e.ItemCount, g.Grade
                FROM StudentGrades g
                JOIN Exams e ON e.Id = g.ExamId
                WHERE g.Grade IS NOT NULL {where}", conn);
            if (termId.HasValue) cmd.Parameters.AddWithValue("@termId", termId.Value);

            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new RecordedScore(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetString(3),
                                           r.GetInt32(4), r.GetDouble(5)));
            return list;
        }
    }
}
