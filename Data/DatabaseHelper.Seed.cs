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
    /// Default admin account and demo data created on a brand-new database.
    public static partial class DatabaseHelper
    {
        public static void EnsureDefaultAdminAccount()
        {
            string email = DefaultAdminEmail.Trim().ToLowerInvariant();
            if (!EmailExists(email))
                RegisterUser(email, DefaultAdminPassword);

            SeedDemoDataIfEmpty();
        }

        private static void SeedDemoDataIfEmpty()
        {
            using var conn = Open();

            long studentCount = Convert.ToInt64(
                new SqliteCommand("SELECT COUNT(1) FROM Students", conn).ExecuteScalar() ?? 0L);
            long examCount = Convert.ToInt64(
                new SqliteCommand("SELECT COUNT(1) FROM Exams", conn).ExecuteScalar() ?? 0L);

            if (studentCount > 0 || examCount > 0)
                return;

            int term1Id = 1;
            string defaultYear = "2026-2027";
            using (var tCmd = new SqliteCommand("SELECT Id, SchoolYear FROM Terms ORDER BY SortOrder, Id LIMIT 1", conn))
            using (var r = tCmd.ExecuteReader())
            {
                if (r.Read())
                {
                    term1Id = r.GetInt32(0);
                    string sy = r.IsDBNull(1) ? "" : r.GetString(1).Trim();
                    if (!string.IsNullOrWhiteSpace(sy)) defaultYear = sy;
                }
            }

            var demoStudents = new[]
            {
                new Student(0, "100000000001", "Dela Cruz", "Juan", "C", "Grade 10", "Rizal", "Male", defaultYear),
                new Student(0, "100000000002", "Santos", "Maria", "L", "Grade 10", "Rizal", "Female", defaultYear),
                new Student(0, "100000000003", "Reyes", "Pedro", "M", "Grade 10", "Rizal", "Male", defaultYear),
                new Student(0, "100000000004", "Mendoza", "Ana", "R", "Grade 10", "Rizal", "Female", defaultYear)
            };

            var ids = new List<int>();
            foreach (var s in demoStudents)
            {
                using var chk = new SqliteCommand("SELECT Id FROM Students WHERE Lrn = @lrn LIMIT 1", conn);
                chk.Parameters.AddWithValue("@lrn", s.Lrn);
                object? existing = chk.ExecuteScalar();
                if (existing != null && existing != DBNull.Value)
                    ids.Add(Convert.ToInt32(existing));
                else
                    ids.Add(AddStudent(s));
            }

            string[] key = { "A", "B", "C", "D", "A" };
            int examId = CreateExam("Sample Quiz 1", key, "Written Works / Quizzes", term1Id);

            double[] sampleScores = { 5, 4, 3, 5 };
            for (int i = 0; i < ids.Count && i < sampleScores.Length; i++)
                SetStudentGrade(ids[i], examId, sampleScores[i], "manual");
        }
    }
}
