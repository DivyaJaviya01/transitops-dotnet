using System;
using System.Security.Cryptography;

namespace TransitOPS_net.Helpers
{
    public static class PasswordHelper
    {
        // OWASP-style PBKDF2-HMAC-SHA256 work factor. Existing stored hashes
        // keep their own iteration count, so raising this does not invalidate
        // accounts created before this change.
        public const int Iterations = 210000;

        public static string Hash(string password)
        {
            byte[] salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(salt);
            }

            using (var derive = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
            {
                byte[] hash = derive.GetBytes(20);
                return Iterations + "|" + Convert.ToBase64String(salt) + "|" + Convert.ToBase64String(hash);
            }
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash)) return false;
            string[] parts = storedHash.Split('|');
            if (parts.Length != 3) return false;
            if (!int.TryParse(parts[0], out int iterations) || iterations <= 0) return false;

            byte[] salt = Convert.FromBase64String(parts[1]);
            byte[] expectedHash = Convert.FromBase64String(parts[2]);

            using (var derive = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
            {
                byte[] actualHash = derive.GetBytes(20);
                return FixedTimeEquals(actualHash, expectedHash);
            }
        }

        /// <summary>
        /// Constant-time comparison so verification time does not leak how many
        /// leading bytes of the hash matched.
        /// </summary>
        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;

            int difference = 0;
            for (int i = 0; i < left.Length; i++)
            {
                difference |= left[i] ^ right[i];
            }
            return difference == 0;
        }
    }
}
