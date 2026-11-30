using System.Security.Cryptography;
using System.Text;

namespace LOGICA.Security;

/// <summary>
/// Helper de seguridad para ofuscación y cifrado simétrico AES-256 de cadenas de conexión
/// y datos sensibles. Permite almacenar valores con el prefijo "ENC:" en appsettings.json.
/// </summary>
public static class CryptoHelper
{
    private static readonly byte[] Key = Encoding.UTF8.GetBytes("F1nt3ch_S3cur1ty_K3y_2026_N3t10!"); // 32 bytes (256 bits)
    private static readonly byte[] Iv = Encoding.UTF8.GetBytes("1234567890123456"); // 16 bytes

    public static string Encrypt(string plainText)
    {
        if (string.IsNullOrEmpty(plainText)) return plainText;

        using var aes = Aes.Create();
        aes.Key = Key;
        aes.IV = Iv;

        using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream();
        using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
        using (var sw = new StreamWriter(cs))
        {
            sw.Write(plainText);
        }

        return Convert.ToBase64String(ms.ToArray());
    }

    public static string Decrypt(string cipherText)
    {
        if (string.IsNullOrEmpty(cipherText)) return cipherText;

        var buffer = Convert.FromBase64String(cipherText);

        using var aes = Aes.Create();
        aes.Key = Key;
        aes.IV = Iv;

        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream(buffer);
        using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
        using var sr = new StreamReader(cs);

        return sr.ReadToEnd();
    }
}
