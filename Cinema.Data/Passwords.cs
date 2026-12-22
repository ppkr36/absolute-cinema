using System.Security.Cryptography;

namespace Cinema.Data;

public static class Passwords
{
    const int SaltSize = 16;
    const int KeySize = 32;
    const int Iterations = 600_000;

    public static string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return Convert.ToBase64String(salt.Concat(key).ToArray());
    }

    public static bool Verify(string password, string hash)
    {
        var bytes = new byte[SaltSize + KeySize];
        if (!Convert.TryFromBase64String(hash, bytes, out int length) || length != bytes.Length)
            return false;

        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, bytes[..SaltSize], Iterations, HashAlgorithmName.SHA256, KeySize);
        return CryptographicOperations.FixedTimeEquals(key, bytes.AsSpan(SaltSize));
    }
}
