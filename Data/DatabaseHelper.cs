using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace OMR_Form
{
    /// Local SQLite database. This file: connection + creating the tables (InitializeDatabase). One more file per area: Users, Terms, Exams, Students, Grades, Settings, Results, Schemes, Seed, Migrations.
    public static partial class DatabaseHelper
    {
        public const string SettingAutoApply = "student_auto_apply_scanned_scores";
        public const string SettingCardsPerRow = "students_cards_per_row";

        public const string DefaultAdminEmail = "omrscanner.admin@gmail.com";
        public const string DefaultAdminPassword = "1234Admin1234@";

        private static readonly string DbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OMR_Form",
            "users.db");

        private static string ConnectionString => $"Data Source={DbPath}";

        private static SqliteConnection Open()
        {
            var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            return conn;
        }


        // ===================== SETUP + MIGRATIONS =====================

        public static void InitializeDatabase()
        {
            string? folder = Path.GetDirectoryName(DbPath);
            if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            using var conn = Open();

            string sql = @"
                CREATE TABLE IF NOT EXISTS Users (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Email TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL,
                    Salt TEXT NOT NULL,
                    CreatedAt TEXT NOT NULL,
                    OnboardingCompleted INTEGER NOT NULL DEFAULT 0
                );

                CREATE TABLE IF NOT EXISTS Terms (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Name TEXT NOT NULL UNIQUE,
                    SchoolYear TEXT NOT NULL DEFAULT '',
                    IsActive INTEGER NOT NULL DEFAULT 0,
                    SortOrder INTEGER NOT NULL DEFAULT 0,
                    CreatedAt TEXT NOT NULL
                );

                INSERT OR IGNORE INTO Terms (Id, Name, SchoolYear, IsActive, SortOrder, CreatedAt)
                VALUES (1, 'Term 1', '', 1, 1, datetime('now'));

                CREATE TABLE IF NOT EXISTS Exams (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Title TEXT NOT NULL,
                    ItemCount INTEGER NOT NULL,
                    CreatedAt TEXT NOT NULL,
                    Component TEXT NOT NULL DEFAULT '',
                    IsManual INTEGER NOT NULL DEFAULT 0,
                    TermId INTEGER NOT NULL DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS AnswerKeys (
                    ExamId INTEGER NOT NULL,
                    ItemNo INTEGER NOT NULL,
                    Answer TEXT NOT NULL,
                    PRIMARY KEY (ExamId, ItemNo)
                );

                CREATE TABLE IF NOT EXISTS ExamResults (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    ExamId INTEGER NOT NULL,
                    StudentLrn TEXT NOT NULL,
                    StudentName TEXT NOT NULL,
                    SourceFile TEXT NOT NULL,
                    Score INTEGER NOT NULL,
                    Total INTEGER NOT NULL,
                    Flagged INTEGER NOT NULL,
                    ScannedAt TEXT NOT NULL,
                    StudentId INTEGER,
                    Deleted INTEGER NOT NULL DEFAULT 0,
                    DeletedAt TEXT
                );

                CREATE TABLE IF NOT EXISTS StudentAnswers (
                    ResultId INTEGER NOT NULL,
                    ItemNo INTEGER NOT NULL,
                    Detected TEXT NOT NULL,
                    IsCorrect INTEGER,
                    Status TEXT NOT NULL,
                    PRIMARY KEY (ResultId, ItemNo)
                );

                CREATE TABLE IF NOT EXISTS Students (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Lrn TEXT NOT NULL DEFAULT '',
                    Name TEXT NOT NULL,
                    GradeLevel TEXT NOT NULL,
                    Section TEXT NOT NULL DEFAULT '',
                    Gender TEXT NOT NULL DEFAULT '',
                    AcademicYear TEXT NOT NULL DEFAULT '',
                    CreatedAt TEXT NOT NULL,
                    LastName TEXT NOT NULL DEFAULT '',
                    FirstName TEXT NOT NULL DEFAULT '',
                    MiddleInitial TEXT NOT NULL DEFAULT ''
                );

                CREATE UNIQUE INDEX IF NOT EXISTS UX_Students_Lrn
                    ON Students(Lrn) WHERE Lrn <> '';

                CREATE TABLE IF NOT EXISTS StudentGrades (
                    StudentId INTEGER NOT NULL,
                    ExamId INTEGER NOT NULL,
                    Grade REAL,
                    Source TEXT NOT NULL DEFAULT '',
                    UpdatedAt TEXT NOT NULL,
                    PRIMARY KEY (StudentId, ExamId)
                );

                CREATE TABLE IF NOT EXISTS AppSettings (
                    SettingKey TEXT PRIMARY KEY,
                    SettingValue TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS GradingSchemes (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    OwnerEmail TEXT NOT NULL,
                    GradeLevel TEXT NOT NULL DEFAULT '',
                    Section TEXT NOT NULL DEFAULT '',
                    Transmute INTEGER NOT NULL DEFAULT 0,
                    PassingMark REAL NOT NULL DEFAULT 75,
                    UNIQUE (OwnerEmail, GradeLevel, Section)
                );

                CREATE TABLE IF NOT EXISTS SchemeComponents (
                    SchemeId INTEGER NOT NULL,
                    Name TEXT NOT NULL,
                    Weight REAL NOT NULL,
                    SortOrder INTEGER NOT NULL DEFAULT 0,
                    PRIMARY KEY (SchemeId, Name)
                );

                CREATE INDEX IF NOT EXISTS IX_ExamResults_Exam_Lrn
                    ON ExamResults(ExamId, StudentLrn, ScannedAt DESC);";

            using (var cmd = new SqliteCommand(sql, conn))
                cmd.ExecuteNonQuery();

            EnsureColumn(conn, "Exams", "Component", "TEXT NOT NULL DEFAULT ''");
            EnsureColumn(conn, "Exams", "IsManual", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumn(conn, "Exams", "TermId", "INTEGER NOT NULL DEFAULT 1");
            EnsureColumn(conn, "ExamResults", "StudentId", "INTEGER");
            EnsureColumn(conn, "ExamResults", "Deleted", "INTEGER NOT NULL DEFAULT 0");
            EnsureColumn(conn, "ExamResults", "DeletedAt", "TEXT");
            EnsureColumn(conn, "Students", "LastName", "TEXT NOT NULL DEFAULT ''");
            EnsureColumn(conn, "Students", "FirstName", "TEXT NOT NULL DEFAULT ''");
            EnsureColumn(conn, "Students", "MiddleInitial", "TEXT NOT NULL DEFAULT ''");
            EnsureColumn(conn, "Students", "AcademicYear", "TEXT NOT NULL DEFAULT ''");

            using (var idx1 = new SqliteCommand(
                "CREATE INDEX IF NOT EXISTS IX_ExamResults_Student ON ExamResults(StudentId, ExamId)", conn))
                idx1.ExecuteNonQuery();
            using (var idx2 = new SqliteCommand(
                "CREATE INDEX IF NOT EXISTS IX_Exams_Term ON Exams(TermId, Id DESC)", conn))
                idx2.ExecuteNonQuery();

            // First-run welcome screen flag. Accounts that existed before this column was added have obviously used
            // the app already, so they are marked as done: only NEW emails get the welcome screen.
            bool onboardingColumnIsNew = !HasColumn(conn, "Users", "OnboardingCompleted");
            EnsureColumn(conn, "Users", "OnboardingCompleted", "INTEGER NOT NULL DEFAULT 0");
            if (onboardingColumnIsNew)
            {
                using var markExisting = new SqliteCommand("UPDATE Users SET OnboardingCompleted = 1", conn);
                markExisting.ExecuteNonQuery();
            }

            MigrateStudentNames(conn);
            EnsureDefaultAdminAccount();
        }
    }
}
