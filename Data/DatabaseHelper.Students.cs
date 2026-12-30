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
    /// Student profiles.
    public static partial class DatabaseHelper
    {
        // ===================== STUDENTS =====================

        public static List<Student> GetStudents()
        {
            var list = new List<Student>();
            using var conn = Open();
            using var cmd = new SqliteCommand(@"
                SELECT Id, Lrn, LastName, FirstName, MiddleInitial, GradeLevel, Section, Gender, COALESCE(AcademicYear, '')
                FROM Students
                ORDER BY LastName COLLATE NOCASE, FirstName COLLATE NOCASE", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new Student(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4),
                                     r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8)));
            return list;
        }

        public static List<string> GetStudentSections()
        {
            var list = new List<string>();
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "SELECT DISTINCT Section FROM Students WHERE TRIM(Section) <> '' ORDER BY Section COLLATE NOCASE", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add(r.GetString(0));
            return list;
        }

        public static List<(string GradeLevel, string Section)> GetClasses()
        {
            var list = new List<(string, string)>();
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "SELECT DISTINCT GradeLevel, Section FROM Students WHERE GradeLevel <> '' OR Section <> ''", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read()) list.Add((r.GetString(0), r.GetString(1)));

            string[] order = StudentFieldsControl.GradeLevels;
            return list
                .OrderBy(c => { int i = Array.IndexOf(order, c.Item1); return i < 0 ? 999 : i; })
                .ThenBy(c => c.Item2, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static bool LrnInUse(string lrn, int exceptStudentId)
        {
            if (string.IsNullOrWhiteSpace(lrn)) return false;
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "SELECT COUNT(1) FROM Students WHERE Lrn = @lrn AND Id <> @id", conn);
            cmd.Parameters.AddWithValue("@lrn", lrn.Trim());
            cmd.Parameters.AddWithValue("@id", exceptStudentId);
            return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L) > 0;
        }

        public static int AddStudent(Student s)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand(@"
                INSERT INTO Students (Lrn, Name, LastName, FirstName, MiddleInitial, GradeLevel, Section, Gender, AcademicYear, CreatedAt)
                VALUES (@lrn, @name, @last, @first, @mi, @grade, @section, @gender, @year, @created);
                SELECT last_insert_rowid();", conn);
            BindStudent(cmd, s);
            cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        public static void UpdateStudent(Student s)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand(@"
                UPDATE Students SET Lrn=@lrn, Name=@name, LastName=@last, FirstName=@first, MiddleInitial=@mi,
                    GradeLevel=@grade, Section=@section, Gender=@gender, AcademicYear=@year
                WHERE Id=@id", conn);
            BindStudent(cmd, s);
            cmd.Parameters.AddWithValue("@id", s.Id);
            cmd.ExecuteNonQuery();
        }

        private static void BindStudent(SqliteCommand cmd, Student s)
        {
            cmd.Parameters.AddWithValue("@lrn", s.Lrn);
            cmd.Parameters.AddWithValue("@name", s.Name);
            cmd.Parameters.AddWithValue("@last", s.LastName);
            cmd.Parameters.AddWithValue("@first", s.FirstName);
            cmd.Parameters.AddWithValue("@mi", s.MiddleInitial);
            cmd.Parameters.AddWithValue("@grade", s.GradeLevel);
            cmd.Parameters.AddWithValue("@section", s.Section);
            cmd.Parameters.AddWithValue("@gender", s.Gender);
            cmd.Parameters.AddWithValue("@year", s.AcademicYear);
        }

        public static void DeleteStudent(int studentId)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();
            using (var grades = new SqliteCommand("DELETE FROM StudentGrades WHERE StudentId=@id", conn, tx))
            {
                grades.Parameters.AddWithValue("@id", studentId);
                grades.ExecuteNonQuery();
            }
            using (var unlink = new SqliteCommand("UPDATE ExamResults SET StudentId = NULL WHERE StudentId=@id", conn, tx))
            {
                unlink.Parameters.AddWithValue("@id", studentId);
                unlink.ExecuteNonQuery();
            }
            using (var student = new SqliteCommand("DELETE FROM Students WHERE Id=@id", conn, tx))
            {
                student.Parameters.AddWithValue("@id", studentId);
                student.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }
}
