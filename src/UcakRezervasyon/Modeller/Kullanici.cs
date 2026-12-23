using UcakRezervasyon.Servisler;

namespace UcakRezervasyon.Modeller;

/// <summary>Menüden açılabilen ekranlar.</summary>
public enum Ekran { Pano, UcusAra, Takip, Ulasim, Rezervasyonlarim, Seyahatlerim, Profil, Ucuslar, Ucaklar, Havalimanlari, Rezervasyonlar, Kullanicilar, Raporlar, Degerlendirmeler }

public record MenuOgesi(Ekran Ekran, string Baslik, string Simge);

/// <summary>
/// Sisteme giriş yapan herkesin ortak özellikleri (soyut sınıf).
/// Menü ve yetkiler alt sınıflarda belirlenir; arayüz kullanıcının türünü sormaz (çok biçimlilik).
/// </summary>
public abstract class Kullanici
{
    public int Id { get; init; }
    public string AdSoyad { get; set; } = "";
    public string Eposta { get; init; } = "";
    public string? Telefon { get; set; }
    public bool AktifMi { get; init; } = true;
    public DateTime KayitTarihi { get; init; }

    // Ayrıntılı profil. Cinsiyet, T.C. kimlik no ve telefon kayıtta zorunludur; eski hesaplarda boş olabilir
    public DateTime? DogumTarihi { get; set; }
    public char? Cinsiyet { get; set; }
    public string? TcKimlikNo { get; set; }
    public string? Sehir { get; set; }
    public string? KoltukTercihi { get; set; }
    public string? AcilKisi { get; set; }
    public string? AcilTelefon { get; set; }

    /// <summary>Yaş saklanmaz, her okunduğunda doğum tarihinden hesaplanır.</summary>
    public int? Yas => DogumTarihi is { } d ? Dogrulama.YasHesapla(d, DateTime.Today) : null;
    public string CinsiyetMetni => Cinsiyet switch { 'K' => "Kadın", 'E' => "Erkek", _ => "" };

    /// <summary>Doldurulmamış profil alanlarının adları.</summary>
    public IReadOnlyList<string> EksikAlanlar =>
        new (string Ad, bool Dolu)[]
        {
            ("telefon", !string.IsNullOrEmpty(Telefon)), ("doğum tarihi", DogumTarihi != null), ("cinsiyet", Cinsiyet != null), ("T.C. kimlik no", TcKimlikNo != null),
            ("şehir", Sehir != null), ("koltuk tercihi", KoltukTercihi != null), ("acil durum kişisi", AcilKisi != null && AcilTelefon != null)
        }.Where(a => !a.Dolu).Select(a => a.Ad).ToList();

    /// <summary>Ad ve e-posta zaten zorunlu olduğundan toplam 9 alan üzerinden hesaplanır.</summary>
    public int DolulukYuzde => (int)Math.Round(100.0 * (9 - EksikAlanlar.Count) / 9);

    public abstract string Rol { get; }
    public abstract string RolAdi { get; }
    public abstract bool YoneticiMi { get; }
    public abstract IReadOnlyList<MenuOgesi> Menu { get; }

    public string BasHarfler => string.Concat(
        AdSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpper(p[0])));

    /// <summary>Veritabanındaki role göre doğru alt sınıfı üretir (basit fabrika metodu).</summary>
    public static Kullanici Olustur(string rol, int id, string adSoyad, string eposta, string? telefon, bool aktifMi, DateTime kayit) =>
        rol == "Admin"
            ? new Yonetici { Id = id, AdSoyad = adSoyad, Eposta = eposta, Telefon = telefon, AktifMi = aktifMi, KayitTarihi = kayit }
            : new Musteri { Id = id, AdSoyad = adSoyad, Eposta = eposta, Telefon = telefon, AktifMi = aktifMi, KayitTarihi = kayit };
}

public sealed class Musteri : Kullanici
{
    public override string Rol => "Musteri";
    public override string RolAdi => "Yolcu";
    public override bool YoneticiMi => false;
    public override IReadOnlyList<MenuOgesi> Menu { get; } =
    [
        new(Ekran.UcusAra, "Uçuş Ara", "\uE709"),
        new(Ekran.Rezervasyonlarim, "Rezervasyonlarım", "\uE8A5"),
        new(Ekran.Seyahatlerim, "Seyahatlerim", "\uE81C"),
        new(Ekran.Takip, "Canlı Uçuş Takibi", "\uE909"),
        new(Ekran.Ulasim, "Şehre Ulaşım", "\uE806"),
        new(Ekran.Profil, "Profilim", "\uE77B"),
    ];
}

public sealed class Yonetici : Kullanici
{
    public override string Rol => "Admin";
    public override string RolAdi => "Yönetici";
    public override bool YoneticiMi => true;
    public override IReadOnlyList<MenuOgesi> Menu { get; } =
    [
        new(Ekran.Pano, "Gösterge Paneli", "\uE80F"),
        new(Ekran.UcusAra, "Bilet Satışı", "\uE7BF"),
        new(Ekran.Ucuslar, "Uçuşlar", "\uE787"),
        new(Ekran.Takip, "Canlı Uçuş Takibi", "\uE909"),
        new(Ekran.Rezervasyonlar, "Rezervasyonlar", "\uE8A5"),
        new(Ekran.Ucaklar, "Uçaklar", "\uE709"),
        new(Ekran.Havalimanlari, "Havalimanları", "\uE707"),
        new(Ekran.Ulasim, "Şehre Ulaşım", "\uE806"),
        new(Ekran.Kullanicilar, "Kullanıcılar", "\uE716"),
        new(Ekran.Degerlendirmeler, "Değerlendirmeler", "\uE734"),
        new(Ekran.Raporlar, "Raporlar", "\uE9F9"),
        new(Ekran.Profil, "Profilim", "\uE77B"),
    ];
}
