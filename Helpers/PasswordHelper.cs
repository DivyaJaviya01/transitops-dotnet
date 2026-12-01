using System;
using System.Security.Cryptography;
using System.Linq;

namespace TransitOPS_net.Helpers
{
    public static class PasswordHelper
    {
        public const int Iterations = 10000;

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
                return actualHash.Length == expectedHash.Length && actualHash.SequenceEqual(expectedHash);
            }
        }
    }
}
