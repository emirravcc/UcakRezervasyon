using System.Security.Cryptography;

namespace UcakRezervasyon.Servisler;

/// <summary>Şifreleri tuzlu PBKDF2-SHA256 özeti olarak saklar; düz şifre hiçbir yere yazılmaz.</summary>
public static class SifreServisi
{
    private const int Tekrar = 200_000;

    public static (byte[] Hash, byte[] Tuz) Olustur(string sifre)
    {
        var tuz = RandomNumberGenerator.GetBytes(16);
        return (Ozetle(sifre, tuz), tuz);
    }

    public static bool DogruMu(string sifre, byte[] hash, byte[] tuz) =>
        CryptographicOperations.FixedTimeEquals(Ozetle(sifre, tuz), hash);

    private static byte[] Ozetle(string sifre, byte[] tuz) =>
        Rfc2898DeriveBytes.Pbkdf2(sifre, tuz, Tekrar, HashAlgorithmName.SHA256, 32);
}
