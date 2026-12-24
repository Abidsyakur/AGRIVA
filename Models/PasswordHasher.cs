using System;
using System.Security.Cryptography;

namespace AGRIVA.Models
{
    /// <summary>Hash PBKDF2 dengan salt terpisah agar sesuai skema tb_kredensial.</summary>
    public static class PasswordHasher
    {
        public const int DefaultIterations = 100000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public static void CreateCredentials(string password, out string passwordHash, out string salt, out int iterations)
        {
            if (password == null) throw new ArgumentNullException("password");
            iterations = DefaultIterations;
            byte[] saltBytes = new byte[SaltSize];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(saltBytes);
            byte[] hashBytes;
            using (var derive = new Rfc2898DeriveBytes(password, saltBytes, iterations, HashAlgorithmName.SHA256))
                hashBytes = derive.GetBytes(HashSize);
            salt = Convert.ToBase64String(saltBytes);
            passwordHash = Convert.ToBase64String(hashBytes);
        }

        public static bool Verify(string password, string passwordHash, string salt, int iterations)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(passwordHash) ||
                string.IsNullOrEmpty(salt) || iterations < 1000) return false;
            try
            {
                byte[] saltBytes = Convert.FromBase64String(salt);
                byte[] expected = Convert.FromBase64String(passwordHash);
                if (saltBytes.Length < 8 || expected.Length < 16 || expected.Length > 128) return false;
                byte[] actual;
                using (var derive = new Rfc2898DeriveBytes(password, saltBytes, iterations, HashAlgorithmName.SHA256))
                    actual = derive.GetBytes(expected.Length);
                if (actual.Length != expected.Length) return false;
                int diff = 0;
                for (int i = 0; i < actual.Length; i++) diff |= actual[i] ^ expected[i];
                return diff == 0;
            }
            catch (FormatException) { return false; }
            catch (CryptographicException) { return false; }
            catch (ArgumentException) { return false; }
        }

        // Compatibility helpers for credentials written by earlier AGRIVA builds.
        public static string Hash(string password)
        {
            string hash, salt;
            int iterations;
            CreateCredentials(password, out hash, out salt, out iterations);
            return FormatLegacy(hash, salt, iterations);
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash)) return false;
            try
            {
                string[] parts = storedHash.Split('$');
                if (parts.Length != 4 || parts[0] != "PBKDF2-SHA256") return false;
                int iterations = int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                return Verify(password, parts[3], parts[2], iterations);
            }
            catch { return false; }
        }

        public static string FormatLegacy(string hash, string salt, int iterations)
        {
            return "PBKDF2-SHA256$" + iterations.ToString(System.Globalization.CultureInfo.InvariantCulture) + "$" + salt + "$" + hash;
        }
    }
}
