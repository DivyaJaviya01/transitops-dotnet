using System;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using MySql.Data.MySqlClient;
using TransitOPS_net.Data;

namespace TransitOPS_net.Helpers
{
    /// <summary>
    /// Issues and redeems single-use password reset tokens.
    /// Only the SHA-256 hash of a token is stored; the raw value lives in the
    /// reset link, so a database leak alone cannot be used to take over accounts.
    /// </summary>
    public static class PasswordResetHelper
    {
        private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(30);
        private static readonly object SchemaLock = new object();
        private static volatile bool _schemaEnsured;

        public static void EnsureSchema()
        {
            if (_schemaEnsured) return;

            lock (SchemaLock)
            {
                if (_schemaEnsured) return;

                const string ddl = @"
                    CREATE TABLE IF NOT EXISTS PasswordResetTokens (
                        Id        INT AUTO_INCREMENT PRIMARY KEY,
                        UserId    INT NOT NULL,
                        TokenHash CHAR(64) NOT NULL,
                        ExpiresAt DATETIME NOT NULL,
                        UsedAt    DATETIME NULL,
                        CreatedAt DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        CONSTRAINT fk_ResetTokens_User FOREIGN KEY (UserId) REFERENCES Users (Id) ON DELETE CASCADE,
                        UNIQUE KEY uq_ResetTokens_Hash (TokenHash),
                        INDEX idx_ResetTokens_User (UserId)
                    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

                using (var conn = DBHelper.GetConnection())
                using (var cmd = new MySqlCommand(ddl, conn))
                {
                    cmd.ExecuteNonQuery();
                }

                _schemaEnsured = true;
            }
        }

        /// <summary>
        /// Invalidates any outstanding tokens for the user and returns a new raw
        /// token to embed in the reset link.
        /// </summary>
        public static string CreateToken(int userId)
        {
            EnsureSchema();

            byte[] bytes = new byte[32];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(bytes);
            }

            string rawToken = Base64UrlEncode(bytes);
            string tokenHash = Sha256Hex(rawToken);

            using (var conn = DBHelper.GetConnection())
            {
                using (var clear = new MySqlCommand(
                    "DELETE FROM PasswordResetTokens WHERE UserId = @uid AND UsedAt IS NULL", conn))
                {
                    clear.Parameters.AddWithValue("@uid", userId);
                    clear.ExecuteNonQuery();
                }

                using (var insert = new MySqlCommand(
                    @"INSERT INTO PasswordResetTokens (UserId, TokenHash, ExpiresAt)
                      VALUES (@uid, @hash, @expires)", conn))
                {
                    insert.Parameters.AddWithValue("@uid", userId);
                    insert.Parameters.AddWithValue("@hash", tokenHash);
                    insert.Parameters.AddWithValue("@expires", DateTime.UtcNow.Add(TokenLifetime));
                    insert.ExecuteNonQuery();
                }
            }

            return rawToken;
        }

        public static bool IsTokenValid(string rawToken)
        {
            if (string.IsNullOrWhiteSpace(rawToken)) return false;
            EnsureSchema();

            using (var conn = DBHelper.GetConnection())
            using (var cmd = new MySqlCommand(
                @"SELECT COUNT(*) FROM PasswordResetTokens
                  WHERE TokenHash = @hash
                    AND UsedAt IS NULL
                    AND ExpiresAt > UTC_TIMESTAMP()", conn))
            {
                cmd.Parameters.AddWithValue("@hash", Sha256Hex(rawToken));
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        /// <summary>
        /// Sets the new password and burns the token in one transaction.
        /// </summary>
        public static bool ResetPassword(string rawToken, string newPassword, out string email)
        {
            email = null;
            if (string.IsNullOrWhiteSpace(rawToken) || string.IsNullOrEmpty(newPassword)) return false;
            EnsureSchema();

            string tokenHash = Sha256Hex(rawToken);

            using (var conn = DBHelper.GetConnection())
            using (var tx = conn.BeginTransaction())
            {
                int userId;
                string userEmail;

                using (var select = new MySqlCommand(
                    @"SELECT t.UserId, u.Email
                      FROM PasswordResetTokens t
                      INNER JOIN Users u ON u.Id = t.UserId
                      WHERE t.TokenHash = @hash
                        AND t.UsedAt IS NULL
                        AND t.ExpiresAt > UTC_TIMESTAMP()
                      FOR UPDATE", conn, tx))
                {
                    select.Parameters.AddWithValue("@hash", tokenHash);
                    using (var reader = select.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            tx.Rollback();
                            return false;
                        }

                        userId = Convert.ToInt32(reader["UserId"]);
                        userEmail = Convert.ToString(reader["Email"]);
                    }
                }

                using (var updateUser = new MySqlCommand(
                    "UPDATE Users SET PasswordHash = @password WHERE Id = @uid", conn, tx))
                {
                    updateUser.Parameters.AddWithValue("@password", PasswordHelper.Hash(newPassword));
                    updateUser.Parameters.AddWithValue("@uid", userId);
                    updateUser.ExecuteNonQuery();
                }

                using (var burn = new MySqlCommand(
                    "UPDATE PasswordResetTokens SET UsedAt = UTC_TIMESTAMP() WHERE TokenHash = @hash", conn, tx))
                {
                    burn.Parameters.AddWithValue("@hash", tokenHash);
                    burn.ExecuteNonQuery();
                }

                using (var clear = new MySqlCommand(
                    "DELETE FROM PasswordResetTokens WHERE UserId = @uid AND UsedAt IS NULL", conn, tx))
                {
                    clear.Parameters.AddWithValue("@uid", userId);
                    clear.ExecuteNonQuery();
                }

                tx.Commit();
                email = userEmail;
                return true;
            }
        }

        public static string BuildResetUrl(string rawToken, HttpRequest request)
        {
            string path = VirtualPathUtility.ToAbsolute("~/Guest/ResetPassword.aspx");
            string authority = request != null && request.Url != null
                ? request.Url.GetLeftPart(UriPartial.Authority)
                : string.Empty;

            return authority + path + "?token=" + HttpUtility.UrlEncode(rawToken);
        }

        private static string Base64UrlEncode(byte[] data)
        {
            return Convert.ToBase64String(data)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        private static string Sha256Hex(string value)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
                var builder = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash)
                {
                    builder.Append(b.ToString("x2"));
                }
                return builder.ToString();
            }
        }
    }
}
