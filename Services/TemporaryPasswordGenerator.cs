using System;
using System.Security.Cryptography;

namespace AGRIVA.Services
{
    /// <summary>Menghasilkan password sementara secara kriptografis untuk reset oleh Admin.</summary>
    public static class TemporaryPasswordGenerator
    {
        private const string Uppercase = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        private const string Lowercase = "abcdefghijkmnopqrstuvwxyz";
        private const string Digits = "23456789";
        private const string Symbols = "!@#$%";
        private const string Alphabet = Uppercase + Lowercase + Digits + Symbols;

        public static string Generate(int length = 16)
        {
            if (length < 12) throw new ArgumentOutOfRangeException("length", "Password sementara minimal 12 karakter.");

            var result = new char[length];
            using (var random = new RNGCryptoServiceProvider())
            {
                // Pastikan setiap password memiliki huruf besar, huruf kecil, dan angka.
                result[0] = RandomCharacter(random, Uppercase);
                result[1] = RandomCharacter(random, Lowercase);
                result[2] = RandomCharacter(random, Digits);
                for (int i = 3; i < result.Length; i++)
                    result[i] = RandomCharacter(random, Alphabet);

                // Fisher-Yates agar posisi karakter wajib tidak dapat ditebak.
                for (int i = result.Length - 1; i > 0; i--)
                {
                    int swapIndex = RandomIndex(random, i + 1);
                    char temporary = result[i];
                    result[i] = result[swapIndex];
                    result[swapIndex] = temporary;
                }
            }
            return new string(result);
        }

        private static char RandomCharacter(RandomNumberGenerator random, string alphabet)
        {
            return alphabet[RandomIndex(random, alphabet.Length)];
        }

        private static int RandomIndex(RandomNumberGenerator random, int exclusiveMaximum)
        {
            byte[] buffer = new byte[1];
            int limit = 256 - (256 % exclusiveMaximum);
            do { random.GetBytes(buffer); }
            while (buffer[0] >= limit);
            return buffer[0] % exclusiveMaximum;
        }
    }
}
