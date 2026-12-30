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
    /// Grading weights per teacher and per class.
    public static partial class DatabaseHelper
    {
        // ===================== GRADING SCHEMES =====================

        private static string NormalizeOwner(string owner) => (owner ?? "").Trim().ToLowerInvariant();

        private static GradingScheme? ReadScheme(SqliteConnection conn, string owner, string grade, string section)
        {
            int id;
            bool transmute;
            double passing;
            using (var cmd = new SqliteCommand(@"
                SELECT Id, Transmute, PassingMark FROM GradingSchemes
                WHERE OwnerEmail = @o AND GradeLevel = @g COLLATE NOCASE AND Section = @s COLLATE NOCASE", conn))
            {
                cmd.Parameters.AddWithValue("@o", owner);
                cmd.Parameters.AddWithValue("@g", grade);
                cmd.Parameters.AddWithValue("@s", section);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) return null;
                id = r.GetInt32(0);
                transmute = r.GetInt32(1) == 1;
                passing = r.GetDouble(2);
            }

            var scheme = new GradingScheme { Id = id, GradeLevel = grade, Section = section, Transmute = transmute, PassingMark = passing };
            using (var cmd = new SqliteCommand(
                "SELECT Name, Weight FROM SchemeComponents WHERE SchemeId = @id ORDER BY SortOrder", conn))
            {
                cmd.Parameters.AddWithValue("@id", id);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    scheme.Components.Add(new SchemeComponent(r.GetString(0), r.GetDouble(1)));
            }
            return scheme;
        }

        public static GradingScheme GetScheme(string owner, string gradeLevel, string section)
        {
            owner = NormalizeOwner(owner);
            using var conn = Open();

            if (gradeLevel.Length > 0 || section.Length > 0)
            {
                var own = ReadScheme(conn, owner, gradeLevel, section);
                if (own != null && own.Components.Count > 0) { own.Origin = "class"; return own; }
            }

            var def = ReadScheme(conn, owner, "", "");
            if (def != null && def.Components.Count > 0) { def.Origin = "default"; return def; }

            return GradingScheme.BuiltIn();
        }

        public static GradingScheme? GetExactScheme(string owner, string gradeLevel, string section)
        {
            using var conn = Open();
            var s = ReadScheme(conn, NormalizeOwner(owner), gradeLevel, section);
            if (s != null) s.Origin = (gradeLevel.Length == 0 && section.Length == 0) ? "default" : "class";
            return s;
        }

        public static void SaveScheme(string owner, GradingScheme scheme)
        {
            owner = NormalizeOwner(owner);
            using var conn = Open();
            using var tx = conn.BeginTransaction();

            int id;
            using (var find = new SqliteCommand(@"
                SELECT Id FROM GradingSchemes
                WHERE OwnerEmail = @o AND GradeLevel = @g COLLATE NOCASE AND Section = @s COLLATE NOCASE", conn, tx))
            {
                find.Parameters.AddWithValue("@o", owner);
                find.Parameters.AddWithValue("@g", scheme.GradeLevel);
                find.Parameters.AddWithValue("@s", scheme.Section);
                object? o = find.ExecuteScalar();
                id = o == null ? 0 : Convert.ToInt32(o);
            }

            if (id == 0)
            {
                using var ins = new SqliteCommand(@"
                    INSERT INTO GradingSchemes (OwnerEmail, GradeLevel, Section, Transmute, PassingMark)
                    VALUES (@o, @g, @s, @t, @p); SELECT last_insert_rowid();", conn, tx);
                ins.Parameters.AddWithValue("@o", owner);
                ins.Parameters.AddWithValue("@g", scheme.GradeLevel);
                ins.Parameters.AddWithValue("@s", scheme.Section);
                ins.Parameters.AddWithValue("@t", scheme.Transmute ? 1 : 0);
                ins.Parameters.AddWithValue("@p", scheme.PassingMark);
                id = Convert.ToInt32(ins.ExecuteScalar());
            }
            else
            {
                using var upd = new SqliteCommand(
                    "UPDATE GradingSchemes SET Transmute = @t, PassingMark = @p WHERE Id = @id", conn, tx);
                upd.Parameters.AddWithValue("@t", scheme.Transmute ? 1 : 0);
                upd.Parameters.AddWithValue("@p", scheme.PassingMark);
                upd.Parameters.AddWithValue("@id", id);
                upd.ExecuteNonQuery();

                using var clear = new SqliteCommand("DELETE FROM SchemeComponents WHERE SchemeId = @id", conn, tx);
                clear.Parameters.AddWithValue("@id", id);
                clear.ExecuteNonQuery();
            }

            for (int i = 0; i < scheme.Components.Count; i++)
            {
                using var comp = new SqliteCommand(
                    "INSERT INTO SchemeComponents (SchemeId, Name, Weight, SortOrder) VALUES (@id, @n, @w, @i)", conn, tx);
                comp.Parameters.AddWithValue("@id", id);
                comp.Parameters.AddWithValue("@n", scheme.Components[i].Name);
                comp.Parameters.AddWithValue("@w", scheme.Components[i].Weight);
                comp.Parameters.AddWithValue("@i", i);
                comp.ExecuteNonQuery();
            }

            tx.Commit();
        }

        public static void DeleteScheme(string owner, string gradeLevel, string section)
        {
            owner = NormalizeOwner(owner);
            using var conn = Open();
            using var tx = conn.BeginTransaction();
            using (var comps = new SqliteCommand(@"
                DELETE FROM SchemeComponents WHERE SchemeId IN
                    (SELECT Id FROM GradingSchemes WHERE OwnerEmail = @o AND GradeLevel = @g COLLATE NOCASE AND Section = @s COLLATE NOCASE)", conn, tx))
            {
                comps.Parameters.AddWithValue("@o", owner);
                comps.Parameters.AddWithValue("@g", gradeLevel);
                comps.Parameters.AddWithValue("@s", section);
                comps.ExecuteNonQuery();
            }
            using (var scheme = new SqliteCommand(@"
                DELETE FROM GradingSchemes WHERE OwnerEmail = @o AND GradeLevel = @g COLLATE NOCASE AND Section = @s COLLATE NOCASE", conn, tx))
            {
                scheme.Parameters.AddWithValue("@o", owner);
                scheme.Parameters.AddWithValue("@g", gradeLevel);
                scheme.Parameters.AddWithValue("@s", section);
                scheme.ExecuteNonQuery();
            }
            tx.Commit();
        }

        public static List<string> GetComponentNames(string owner)
        {
            owner = NormalizeOwner(owner);
            var names = new List<string>();
            using (var conn = Open())
            using (var cmd = new SqliteCommand(@"
                SELECT c.Name FROM SchemeComponents c
                JOIN GradingSchemes s ON s.Id = c.SchemeId
                WHERE s.OwnerEmail = @o
                ORDER BY (s.GradeLevel = '' AND s.Section = '') DESC, c.SortOrder", conn))
            {
                cmd.Parameters.AddWithValue("@o", owner);
                using var r = cmd.ExecuteReader();
                while (r.Read()) names.Add(r.GetString(0));
            }
            if (names.Count == 0)
                names.AddRange(GradingScheme.BuiltIn().Components.Select(c => c.Name));
            return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
