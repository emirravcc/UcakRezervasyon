using System.IO;
using Microsoft.Data.SqlClient;

namespace UcakRezervasyon.Servisler;

/// <summary>Kullanıcıya gösterilmek üzere yazılmış iş kuralı hatası.</summary>
public class IsKuraliHatasi(string mesaj) : Exception(mesaj);

public static class Hata
{
    /// <summary>Teknik hatayı kullanıcının anlayacağı cümleye çevirir, beklenmeyenleri dosyaya kaydeder.</summary>
    public static string Mesaj(Exception ex)
    {
        if (ex is IsKuraliHatasi) return ex.Message;
        if (ex is SqlException sql)
        {
            // 50000 ve üzeri: saklı yordam ve tetikleyicilerdeki THROW mesajları
            foreach (SqlError h in sql.Errors) if (h.Number >= 50000) return h.Message;
            switch (sql.Number)
            {
                case 2601 or 2627: return "Bu kayıt zaten var. Lütfen farklı bir değer girin.";
                case 547: return "Bu kayıt başka kayıtlarla ilişkili veya girilen değer kurallara uymuyor.";
                case 1205: return "Aynı anda başka bir işlem yapıldı. Lütfen tekrar deneyin.";
                case -2 or -1 or 2 or 53 or 26 or 40: Kaydet(ex); return "Veritabanı sunucusuna ulaşılamıyor. SQL Server hizmetinin çalıştığından emin olun.";
            }
        }
        Kaydet(ex);
        return "Beklenmeyen bir hata oluştu. Ayrıntılar hata.log dosyasına yazıldı.";
    }

    private static void Kaydet(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(Ayarlar.Klasor, "hata.log"), $"{DateTime.Now:s} {ex}\n\n"); }
        catch (IOException) { /* günlük yazılamıyorsa uygulama yine de çalışmalı */ }
    }
}
