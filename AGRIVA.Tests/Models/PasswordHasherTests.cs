using Microsoft.VisualStudio.TestTools.UnitTesting;
using AGRIVA.Models;

namespace AGRIVA.Tests.Models
{
    [TestClass]
    public class PasswordHasherTests
    {
        [TestMethod]
        public void Hash_AndVerify_WithCorrectPassword_ReturnsTrue()
        {
            string hash = PasswordHasher.Hash("contoh-password");

            Assert.IsTrue(PasswordHasher.Verify("contoh-password", hash));
        }

        [TestMethod]
        public void Verify_WithWrongPassword_ReturnsFalse()
        {
            string hash = PasswordHasher.Hash("password-benar");

            Assert.IsFalse(PasswordHasher.Verify("password-salah", hash));
        }

        [TestMethod]
        public void Hash_CalledTwice_ProducesDifferentHashesBecauseSaltIsRandom()
        {
            string firstHash = PasswordHasher.Hash("password-sama");
            string secondHash = PasswordHasher.Hash("password-sama");

            Assert.AreNotEqual(firstHash, secondHash);
            Assert.IsTrue(PasswordHasher.Verify("password-sama", firstHash));
            Assert.IsTrue(PasswordHasher.Verify("password-sama", secondHash));
        }

        [TestMethod]
        public void Verify_WithNullOrEmptyInput_ReturnsFalse()
        {
            Assert.IsFalse(PasswordHasher.Verify(null, "hash"));
            Assert.IsFalse(PasswordHasher.Verify("", "hash"));
            Assert.IsFalse(PasswordHasher.Verify("password", null));
            Assert.IsFalse(PasswordHasher.Verify("password", ""));
        }

        [TestMethod]
        public void Verify_WithMalformedHash_ReturnsFalse()
        {
            Assert.IsFalse(PasswordHasher.Verify("password", "bukan-format-hash"));
            Assert.IsFalse(PasswordHasher.Verify("password", "PBKDF2-SHA256$abc$%%%$%%%"));
        }


        [TestMethod]
        public void CreateCredentials_StoresHashAndSaltSeparately_AndVerifiesPassword()
        {
            string hash, salt;
            int iterations;
            PasswordHasher.CreateCredentials("password-baru", out hash, out salt, out iterations);

            Assert.IsFalse(string.IsNullOrWhiteSpace(hash));
            Assert.IsFalse(string.IsNullOrWhiteSpace(salt));
            Assert.AreNotEqual(hash, salt);
            Assert.IsTrue(PasswordHasher.Verify("password-baru", hash, salt, iterations));
            Assert.IsFalse(PasswordHasher.Verify("password-salah", hash, salt, iterations));
            Assert.IsTrue(iterations >= PasswordHasher.DefaultIterations);
        }

        [TestMethod]
        public void CreateCredentials_UsesRandomSaltForSamePassword()
        {
            string firstHash, firstSalt, secondHash, secondSalt;
            int firstIterations, secondIterations;
            PasswordHasher.CreateCredentials("sama", out firstHash, out firstSalt, out firstIterations);
            PasswordHasher.CreateCredentials("sama", out secondHash, out secondSalt, out secondIterations);

            Assert.AreNotEqual(firstSalt, secondSalt);
            Assert.AreNotEqual(firstHash, secondHash);
            Assert.IsTrue(PasswordHasher.Verify("sama", firstHash, firstSalt, firstIterations));
            Assert.IsTrue(PasswordHasher.Verify("sama", secondHash, secondSalt, secondIterations));
        }


        [TestMethod]
        public void CreateCredentials_PreservesLeadingAndTrailingPasswordSpaces()
        {
            const string passwordWithSpaces = "  password-AGRIVA  ";
            string hash, salt;
            int iterations;
            PasswordHasher.CreateCredentials(passwordWithSpaces, out hash, out salt, out iterations);

            Assert.IsTrue(PasswordHasher.Verify(passwordWithSpaces, hash, salt, iterations));
            Assert.IsFalse(PasswordHasher.Verify("password-AGRIVA", hash, salt, iterations));
        }

        [TestMethod]
        public void Hash_WithNullPassword_ThrowsArgumentNullException()
        {
            Assert.ThrowsException<System.ArgumentNullException>(
                () => PasswordHasher.Hash(null));
        }
    }
}
