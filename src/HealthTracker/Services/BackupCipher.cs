using System.Security.Cryptography;
using System.Text;

namespace HealthTracker.Services;

/// <summary>
/// 备份文件加密：AES-256-GCM + PBKDF2-SHA256 派生密钥。
/// 文件格式：magic "GZBAK1" + salt(16) + nonce(12) + 密文 + tag(16)。
/// </summary>
public static class BackupCipher
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("GZBAK1");

    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Iterations = 200_000;

    public static byte[] Encrypt(string plainText, string password)
    {
        var plain = Encoding.UTF8.GetBytes(plainText);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var key = DeriveKey(password, salt);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];

        using (var aes = new AesGcm(key, TagSize))
        {
            aes.Encrypt(nonce, plain, cipher, tag);
        }

        using var output = new MemoryStream();
        output.Write(Magic);
        output.Write(salt);
        output.Write(nonce);
        output.Write(cipher);
        output.Write(tag);

        return output.ToArray();
    }

    public static string Decrypt(byte[] data, string password)
    {
        if (data.Length < Magic.Length + SaltSize + NonceSize + TagSize)
        {
            throw new InvalidDataException("备份文件格式不正确。");
        }

        if (!data.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            throw new InvalidDataException("不是本应用生成的加密备份文件。");
        }

        var offset = Magic.Length;
        var salt = data.AsSpan(offset, SaltSize).ToArray();
        offset += SaltSize;
        var nonce = data.AsSpan(offset, NonceSize).ToArray();
        offset += NonceSize;

        var cipherLength = data.Length - offset - TagSize;
        var cipher = data.AsSpan(offset, cipherLength).ToArray();
        var tag = data.AsSpan(offset + cipherLength, TagSize).ToArray();

        var key = DeriveKey(password, salt);
        var plain = new byte[cipherLength];

        try
        {
            using var aes = new AesGcm(key, TagSize);
            aes.Decrypt(nonce, cipher, tag, plain);
        }
        catch (CryptographicException)
        {
            throw new InvalidDataException("解密失败，请检查加密口令是否正确。");
        }

        return Encoding.UTF8.GetString(plain);
    }

    private static byte[] DeriveKey(string password, byte[] salt)
    {
        using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, Iterations, HashAlgorithmName.SHA256);
        return pbkdf2.GetBytes(KeySize);
    }
}
