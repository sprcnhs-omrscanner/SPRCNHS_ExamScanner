using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace OMR_Form
{
    /// Teacher accounts: register, log in, first-run tutorial flag.
    public static partial class DatabaseHelper
    {
        // ===================== USERS =====================

        public static bool EmailExists(string email)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("SELECT COUNT(1) FROM Users WHERE Email = @email", conn);
            cmd.Parameters.AddWithValue("@email", email.ToLower().Trim());
            return Convert.ToInt64(cmd.ExecuteScalar() ?? 0L) > 0;
        }

        public static bool RegisterUser(string email, string password)
        {
            if (EmailExists(email))
                return false;

            string salt = GenerateSalt();
            string hash = HashPassword(password, salt);

            using var conn = Open();
            using var cmd = new SqliteCommand(@"
                INSERT INTO Users (Email, PasswordHash, Salt, CreatedAt)
                VALUES (@email, @hash, @salt, @created);", conn);
            cmd.Parameters.AddWithValue("@email", email.ToLower().Trim());
            cmd.Parameters.AddWithValue("@hash", hash);
            cmd.Parameters.AddWithValue("@salt", salt);
            cmd.Parameters.AddWithValue("@created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();
            return true;
        }

        public static bool ValidateLogin(string email, string password)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("SELECT PasswordHash, Salt FROM Users WHERE Email = @email", conn);
            cmd.Parameters.AddWithValue("@email", email.ToLower().Trim());

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
                return false;

            string storedHash = reader.GetString(0);
            string salt = reader.GetString(1);
            return storedHash == HashPassword(password, salt);
        }

        // ----- first-run welcome screen -----

        /// True once this email has pressed Skip or Next on the welcome screen (an unknown email counts as done,
        /// so the screen is never shown for an account that does not exist).
        public static bool HasCompletedOnboarding(string email)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("SELECT OnboardingCompleted FROM Users WHERE Email = @email", conn);
            cmd.Parameters.AddWithValue("@email", email.ToLower().Trim());
            object? value = cmd.ExecuteScalar();
            return value == null || value == DBNull.Value || Convert.ToInt32(value) == 1;
        }

        public static void MarkOnboardingCompleted(string email)
        {
            using var conn = Open();
            using var cmd = new SqliteCommand("UPDATE Users SET OnboardingCompleted = 1 WHERE Email = @email", conn);
            cmd.Parameters.AddWithValue("@email", email.ToLower().Trim());
            cmd.ExecuteNonQuery();
        }

        private static string GenerateSalt()
        {
            byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
            return Convert.ToBase64String(saltBytes);
        }

        private static string HashPassword(string password, string salt)
        {
            byte[] saltBytes = Convert.FromBase64String(salt);
            byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, saltBytes, 100000, HashAlgorithmName.SHA256, 32);
            return Convert.ToBase64String(hash);
        }
    }
}
