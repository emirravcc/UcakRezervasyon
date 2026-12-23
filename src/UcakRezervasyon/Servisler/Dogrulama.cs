using System.Net.Mail;

namespace UcakRezervasyon.Servisler;

/// <summary>Veritabanına gitmeden önce yapılan giriş denetimleri. Yan etkisi yoktur, birim testleri vardır.</summary>
public static class Dogrulama
{
    /// <summary>T.C. kimlik numarası: 11 hane, ilk hane 0 olamaz, son iki hane kontrol basamağıdır.</summary>
    public static bool TcGecerliMi(string? tc)
    {
        if (tc is not { Length: 11 } || !tc.All(char.IsAsciiDigit) || tc[0] == '0') return false;
        var h = tc.Select(c => c - '0').ToArray();
        int tekler = h[0] + h[2] + h[4] + h[6] + h[8], ciftler = h[1] + h[3] + h[5] + h[7];
        return ((tekler * 7 - ciftler) % 10 + 10) % 10 == h[9] && h.Take(10).Sum() % 10 == h[10];
    }

    /// <summary>Kart numarası için Luhn algoritması.</summary>
    public static bool KartGecerliMi(string? kart)
    {
        var n = (kart ?? "").Replace(" ", "");
        if (n.Length is < 13 or > 19 || !n.All(char.IsAsciiDigit) || n.All(c => c == '0')) return false;
        int toplam = 0;
        for (int i = 0; i < n.Length; i++)
        {
            int r = n[^(i + 1)] - '0';
            if (i % 2 == 1 && (r *= 2) > 9) r -= 9;
            toplam += r;
        }
        return toplam % 10 == 0;
    }

    /// <summary>AA/YY biçimindeki son kullanma tarihi; kart ayın son gününe kadar geçerlidir.</summary>
    public static bool SonKullanmaGecerliMi(string? metin, DateTime bugun)
    {
        var p = (metin ?? "").Split('/');
        if (p.Length != 2 || p[1].Length != 2 || !int.TryParse(p[0], out var ay) || !int.TryParse(p[1], out var yil) || ay is < 1 or > 12 || yil < 0) return false;
        return new DateTime(2000 + yil, ay, 1).AddMonths(1) > bugun.Date;
    }

    public static bool EpostaGecerliMi(string? eposta) =>
        !string.IsNullOrWhiteSpace(eposta) && MailAddress.TryCreate(eposta, out var a) && a.Address == eposta && a.Host.Contains('.');

    /// <summary>Boşluk, tire, parantez ve baştaki + yok sayılır; 10-13 rakam beklenir.</summary>
    public static bool TelefonGecerliMi(string telefon)
    {
        var t = telefon.Trim();
        return t.All(c => char.IsAsciiDigit(c) || " -()+".Contains(c)) && t.LastIndexOf('+') <= 0 && t.Count(char.IsAsciiDigit) is >= 10 and <= 13;
    }

    /// <summary>Yazım farkını yok sayar: "+90 532 123 45 67" ile "0532 123 45 67" aynıdır.</summary>
    public static bool TelefonAyniMi(string a, string b)
    {
        static string Son10(string t) { var r = new string(t.Where(char.IsAsciiDigit).ToArray()); return r.Length >= 10 ? r[^10..] : ""; }
        return Son10(a) != "" && Son10(a) == Son10(b);
    }

    /// <summary>0 = boş, 1 = zayıf, 2 = orta, 3 = güçlü, 4 = çok güçlü.</summary>
    public static int SifreGucu(string s)
    {
        if (s.Length == 0) return 0;
        if (!SifreGucluMu(s)) return 1;
        return 2 + (s.Length >= 12 ? 1 : 0) + (s.Any(char.IsUpper) && s.Any(char.IsLower) && s.Any(c => !char.IsLetterOrDigit(c)) ? 1 : 0);
    }

    /// <summary>Şifre en az 8 karakter olmalı, harf ve rakam içermelidir.</summary>
    public static bool SifreGucluMu(string s) => s.Length >= 8 && s.Any(char.IsLetter) && s.Any(char.IsDigit);

    public static int YasHesapla(DateTime dogum, DateTime tarih)
    {
        int yas = tarih.Year - dogum.Year;
        return dogum.Date > tarih.Date.AddYears(-yas) ? yas - 1 : yas;
    }
}
