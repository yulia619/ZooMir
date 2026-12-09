using System.Security.Cryptography;
using System.Text;

namespace ZooMir.API.Services;

public static class PasswordService
{
    private const int Iterations = 600000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);

        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return $"PBKDF2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(storedHash))
            return false;

        storedHash = storedHash.Trim();

        try
        {
            if (storedHash.StartsWith("PBKDF2$", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = storedHash.Split('$');

                if (parts.Length != 4)
                    return false;

                if (!int.TryParse(parts[1], out int iterations) || iterations < 1 || iterations > 2000000)
                    return false;

                byte[] salt = Convert.FromBase64String(parts[2]);
                byte[] expectedHash = Convert.FromBase64String(parts[3]);

                if (salt.Length != SaltSize || expectedHash.Length != HashSize)
                    return false;

                byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashSize);

                return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
            }

            if (storedHash.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                storedHash = storedHash.Substring(2);

            if (storedHash.Length == 64)
            {
                byte[] expectedHash = Convert.FromHexString(storedHash);

                byte[] utf8Hash = SHA256.HashData(Encoding.UTF8.GetBytes(password));
                byte[] unicodeHash = SHA256.HashData(Encoding.Unicode.GetBytes(password));

                bool utf8Valid = CryptographicOperations.FixedTimeEquals(utf8Hash, expectedHash);
                bool unicodeValid = CryptographicOperations.FixedTimeEquals(unicodeHash, expectedHash);

                return utf8Valid | unicodeValid;
            }

            return false;
        }
        catch (FormatException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}