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
    /// Small key/value app settings.
    public static partial class DatabaseHelper
    {
        // ===================== SETTINGS =====================

        private static string ReadSetting(SqliteConnection conn, SqliteTransaction? tx, string key, string defaultValue)
        {
            using var cmd = new SqliteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey=@key", conn, tx);
            cmd.Parameters.AddWithValue("@key", key);
            return cmd.ExecuteScalar() as string ?? defaultValue;
        }

        public static string GetSetting(string key, string defaultValue)
        {
            using var conn = Open();
            return ReadSetting(conn, null, key, defaultValue);
        }

        public static void SetSetting(string key, string value)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand(@"
                INSERT INTO AppSettings (SettingKey, SettingValue) VALUES (@key, @value)
                ON CONFLICT(SettingKey) DO UPDATE SET SettingValue=excluded.SettingValue", conn);
            cmd.Parameters.AddWithValue("@key", key);
            cmd.Parameters.AddWithValue("@value", value);
            cmd.ExecuteNonQuery();
        }
    }
}
