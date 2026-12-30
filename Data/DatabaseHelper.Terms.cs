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
    /// Academic terms / school years.
    public static partial class DatabaseHelper
    {
        // ===================== TERMS =====================

        public static List<TermInfo> GetTerms()
        {
            var list = new List<TermInfo>();
            using var conn = Open();
            using var cmd = new SqliteCommand(
                "SELECT Id, Name, SchoolYear, IsActive, SortOrder FROM Terms ORDER BY SortOrder, Id", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                list.Add(new TermInfo(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetInt32(3) == 1, r.GetInt32(4)));
            return list;
        }

        public static int CreateTerm(string name, string schoolYear = "", bool setActive = false)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            int nextOrder = Convert.ToInt32(
                new SqliteCommand("SELECT COALESCE(MAX(SortOrder), 0) + 1 FROM Terms", conn, tx).ExecuteScalar() ?? 1);

            if (setActive)
            {
                using var clear = new SqliteCommand("UPDATE Terms SET IsActive = 0", conn, tx);
                clear.ExecuteNonQuery();
            }

            int id;
            using (var ins = new SqliteCommand(@"
                INSERT INTO Terms (Name, SchoolYear, IsActive, SortOrder, CreatedAt)
                VALUES (@n, @y, @a, @o, @d);
                SELECT last_insert_rowid();", conn, tx))
            {
                ins.Parameters.AddWithValue("@n", name.Trim());
                ins.Parameters.AddWithValue("@y", schoolYear.Trim());
                ins.Parameters.AddWithValue("@a", setActive ? 1 : 0);
                ins.Parameters.AddWithValue("@o", nextOrder);
                ins.Parameters.AddWithValue("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                id = Convert.ToInt32(ins.ExecuteScalar());
            }

            tx.Commit();
            return id;
        }

        public static void RenameTerm(int termId, string name, string schoolYear = "")
        {
            string trimmed = name.Trim();
            if (trimmed.Length == 0)
                throw new ArgumentException("Term name cannot be empty.", nameof(name));

            using var conn = Open();
            using var cmd = new SqliteCommand(
                "UPDATE Terms SET Name = @n, SchoolYear = @y WHERE Id = @id", conn);
            cmd.Parameters.AddWithValue("@n", trimmed);
            cmd.Parameters.AddWithValue("@y", schoolYear.Trim());
            cmd.Parameters.AddWithValue("@id", termId);
            if (cmd.ExecuteNonQuery() == 0)
                throw new InvalidOperationException("Term no longer exists.");
        }

        public static int GetTermExamCount(int termId)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("SELECT COUNT(1) FROM Exams WHERE TermId = @id", conn);
            cmd.Parameters.AddWithValue("@id", termId);
            return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
        }

        public static int DeleteTerm(int termId, int? reassignToTermId = null)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            int totalTerms = Convert.ToInt32(
                new SqliteCommand("SELECT COUNT(1) FROM Terms", conn, tx).ExecuteScalar() ?? 0);
            if (totalTerms <= 1)
                throw new InvalidOperationException("You cannot delete the only remaining term.");

            bool wasActive = false;
            using (var chk = new SqliteCommand("SELECT IsActive FROM Terms WHERE Id = @id", conn, tx))
            {
                chk.Parameters.AddWithValue("@id", termId);
                object? val = chk.ExecuteScalar();
                if (val == null || val == DBNull.Value)
                    throw new InvalidOperationException("Term no longer exists.");
                wasActive = Convert.ToInt32(val) == 1;
            }

            int examCount;
            using (var cnt = new SqliteCommand("SELECT COUNT(1) FROM Exams WHERE TermId = @id", conn, tx))
            {
                cnt.Parameters.AddWithValue("@id", termId);
                examCount = Convert.ToInt32(cnt.ExecuteScalar() ?? 0);
            }

            if (examCount > 0)
            {
                if (!reassignToTermId.HasValue || reassignToTermId.Value == termId)
                    throw new InvalidOperationException("Choose another term to move this term's exams into.");

                using (var move = new SqliteCommand(
                    "UPDATE Exams SET TermId = @target WHERE TermId = @old", conn, tx))
                {
                    move.Parameters.AddWithValue("@target", reassignToTermId.Value);
                    move.Parameters.AddWithValue("@old", termId);
                    move.ExecuteNonQuery();
                }
            }

            using (var del = new SqliteCommand("DELETE FROM Terms WHERE Id = @id", conn, tx))
            {
                del.Parameters.AddWithValue("@id", termId);
                del.ExecuteNonQuery();
            }

            int nextActiveId = AppSession.ActiveTermId;
            if (wasActive)
            {
                using var pick = new SqliteCommand(
                    "SELECT Id FROM Terms ORDER BY SortOrder, Id LIMIT 1", conn, tx);
                nextActiveId = Convert.ToInt32(pick.ExecuteScalar() ?? 1);

                using var clear = new SqliteCommand("UPDATE Terms SET IsActive = 0", conn, tx);
                clear.ExecuteNonQuery();
                using var set = new SqliteCommand("UPDATE Terms SET IsActive = 1 WHERE Id = @id", conn, tx);
                set.Parameters.AddWithValue("@id", nextActiveId);
                set.ExecuteNonQuery();
            }

            tx.Commit();
            return nextActiveId;
        }

        public static void SetActiveTerm(int termId)
        {
            using var conn = Open();
            using var tx = conn.BeginTransaction();
            using (var clear = new SqliteCommand("UPDATE Terms SET IsActive = 0", conn, tx))
                clear.ExecuteNonQuery();
            using (var set = new SqliteCommand("UPDATE Terms SET IsActive = 1 WHERE Id = @id", conn, tx))
            {
                set.Parameters.AddWithValue("@id", termId);
                set.ExecuteNonQuery();
            }
            tx.Commit();
        }
    }
}
