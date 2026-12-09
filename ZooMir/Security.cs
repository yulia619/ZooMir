using System;
using System.Security.Cryptography;

namespace ZooMir
{
    public static class Security
    {
        private const int Iterations = 600000;
        private const int SaltSize = 16;
        private const int HashSize = 32;

        public static string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("Введите пароль.");

            byte[] salt = new byte[SaltSize];

            using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
                rng.GetBytes(salt);

            byte[] hash;

            using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256))
                hash = pbkdf2.GetBytes(HashSize);

            return "PBKDF2$" + Iterations + "$" + Convert.ToBase64String(salt) + "$" + Convert.ToBase64String(hash);
        }

        public static bool Verify(string password, object storedHash)
        {
            if (string.IsNullOrEmpty(password) || storedHash == null || storedHash == DBNull.Value)
                return false;

            try
            {
                string[] parts = Convert.ToString(storedHash).Split('$');

                if (parts.Length != 4 || parts[0] != "PBKDF2")
                    return false;

                int iterations;

                if (!int.TryParse(parts[1], out iterations) || iterations < 1 || iterations > 2000000)
                    return false;

                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expected = Convert.FromBase64String(parts[3]);

                if (salt.Length < SaltSize || expected.Length != HashSize)
                    return false;

                byte[] actual;

                using (Rfc2898DeriveBytes pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256))
                    actual = pbkdf2.GetBytes(HashSize);

                int difference = 0;

                for (int i = 0; i < expected.Length; i++)
                    difference |= expected[i] ^ actual[i];

                return difference == 0;
            }
            catch
            {
                return false;
            }
        }
    }
}