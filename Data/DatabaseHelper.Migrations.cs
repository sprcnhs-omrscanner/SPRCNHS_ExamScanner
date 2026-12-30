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
    /// Upgrades databases made by older versions of the app (adds columns, converts old data).
    public static partial class DatabaseHelper
    {
        private static bool HasColumn(SqliteConnection conn, string table, string column)
        {
            using var cmd = new SqliteCommand($"PRAGMA table_info({table})", conn);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static void EnsureColumn(SqliteConnection conn, string table, string column, string definition)
        {
            if (HasColumn(conn, table, column)) return;
            using var alter = new SqliteCommand($"ALTER TABLE {table} ADD COLUMN {column} {definition}", conn);
            alter.ExecuteNonQuery();
        }

        private static void MigrateStudentNames(SqliteConnection conn)
        {
            var rows = new List<(int Id, string Name)>();
            using (var q = new SqliteCommand("SELECT Id, Name FROM Students WHERE LastName = '' AND FirstName = ''", conn))
            using (var r = q.ExecuteReader())
                while (r.Read()) rows.Add((r.GetInt32(0), r.GetString(1)));
            if (rows.Count == 0) return;

            using var tx = conn.BeginTransaction();
            foreach (var (id, name) in rows)
            {
                SplitLegacyName(name, out string last, out string first, out string mi);
                using var u = new SqliteCommand(
                    "UPDATE Students SET LastName=@l, FirstName=@f, MiddleInitial=@m, Name=@n WHERE Id=@id", conn, tx);
                u.Parameters.AddWithValue("@l", last);
                u.Parameters.AddWithValue("@f", first);
                u.Parameters.AddWithValue("@m", mi);
                u.Parameters.AddWithValue("@n", Student.FormatName(last, first, mi));
                u.Parameters.AddWithValue("@id", id);
                u.ExecuteNonQuery();
            }
            tx.Commit();
        }

        private static void SplitLegacyName(string full, out string last, out string first, out string mi)
        {
            last = first = mi = "";
            string s = Regex.Replace(full.Trim(), @"\s+", " ");
            if (s.Length == 0) return;

            if (s.Contains(','))
            {
                int comma = s.IndexOf(',');
                last = s.Substring(0, comma).Trim();
                string rest = s.Substring(comma + 1).Trim();
                ExtractMiddleInitial(ref rest, out mi);
                first = rest;
                return;
            }

            var parts = s.Split(' ').ToList();
            if (parts.Count == 1) { last = parts[0]; return; }
            last = parts[parts.Count - 1];
            parts.RemoveAt(parts.Count - 1);
            string given = string.Join(" ", parts);
            ExtractMiddleInitial(ref given, out mi);
            first = given;
        }

        private static void ExtractMiddleInitial(ref string given, out string mi)
        {
            mi = "";
            var m = Regex.Match(given, @"^(.*\S)\s+([A-Za-z])\.?$");
            if (!m.Success) return;
            given = m.Groups[1].Value;
            mi = m.Groups[2].Value.ToUpperInvariant();
        }
    }
}
