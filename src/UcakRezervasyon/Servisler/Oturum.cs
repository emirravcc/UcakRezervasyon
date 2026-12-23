using UcakRezervasyon.Modeller;

namespace UcakRezervasyon.Servisler;

/// <summary>O an giriş yapmış kullanıcı.</summary>
public static class Oturum
{
    private static Kullanici? _aktif;
    public static Kullanici Aktif => _aktif ?? throw new InvalidOperationException("Oturum açılmadı.");
    public static void Ac(Kullanici k) => _aktif = k;
    public static void Kapat() => _aktif = null;
}
