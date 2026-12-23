namespace UcakRezervasyon.Modeller;

public enum KoltukSinifi { Ekonomi, Business }

public class Havalimani
{
    public int Id { get; init; }
    public string Kod { get; init; } = "";
    public string Ad { get; init; } = "";
    public string Sehir { get; init; } = "";
    public string Ulke { get; init; } = "";
    public double? Enlem { get; init; }
    public double? Boylam { get; init; }
    public string Gorunum => $"{Sehir} ({Kod})";
    public override string ToString() => Gorunum;
}

public class Ucak
{
    public int Id { get; init; }
    public string KuyrukNo { get; init; } = "";
    public string Model { get; init; } = "";
    public int BusinessSira { get; init; }
    public int EkonomiSira { get; init; }
    public int Kapasite => BusinessSira * 4 + EkonomiSira * 6;
    public override string ToString() => $"{KuyrukNo} · {Model}";
}

public class Ucus
{
    public int Id { get; init; }
    public string UcusNo { get; init; } = "";
    public int UcakId { get; init; }
    public string UcakModel { get; init; } = "";
    public string KuyrukNo { get; init; } = "";
    public int KalkisId { get; init; }
    public string KalkisKod { get; init; } = "";
    public string KalkisSehir { get; init; } = "";
    public int VarisId { get; init; }
    public string VarisKod { get; init; } = "";
    public string VarisSehir { get; init; } = "";
    public DateTime KalkisZamani { get; init; }
    public DateTime VarisZamani { get; init; }
    public decimal EkonomiFiyat { get; init; }
    public decimal BusinessFiyat { get; init; }
    public decimal GuncelEkonomi { get; init; }
    public decimal GuncelBusiness { get; init; }
    public int EkonomiKapasite { get; init; }
    public int BusinessKapasite { get; init; }
    public int EkonomiDolu { get; init; }
    public int BusinessDolu { get; init; }
    public string Durum { get; init; } = "Planlandi";

    public int Kapasite => EkonomiKapasite + BusinessKapasite;
    public int Dolu => EkonomiDolu + BusinessDolu;
    public double DolulukYuzde => Kapasite == 0 ? 0 : 100.0 * Dolu / Kapasite;
    public string DolulukMetni => $"{Dolu}/{Kapasite}";
    public string Rota => $"{KalkisKod} → {VarisKod}";
    public string SureMetni { get { var s = VarisZamani - KalkisZamani; return s.TotalHours >= 1 ? $"{(int)s.TotalHours} sa {s.Minutes} dk" : $"{s.Minutes} dk"; } }
    public string DurumMetni => Durum == "Iptal" ? "İptal" : KalkisZamani <= DateTime.Now ? "Kalktı" : "Planlandı";

    public decimal FiyatGetir(KoltukSinifi sinif) => sinif == KoltukSinifi.Business ? GuncelBusiness : GuncelEkonomi;
    public int BosKoltuk(KoltukSinifi sinif) =>
        sinif == KoltukSinifi.Business ? BusinessKapasite - BusinessDolu : EkonomiKapasite - EkonomiDolu;
}

public class Koltuk
{
    public int Id { get; init; }
    public int SiraNo { get; init; }
    public char Harf { get; init; }
    public KoltukSinifi Sinif { get; init; }
    public bool DoluMu { get; init; }
    public string No => $"{SiraNo}{Harf}";
}

public class Yolcu
{
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public string TcKimlikNo { get; set; } = "";
    public DateTime DogumTarihi { get; set; }
    public char Cinsiyet { get; set; } = 'E';
    public required Koltuk Koltuk { get; init; }
    public string AdSoyad => $"{Ad.Trim()} {Soyad.Trim()}";
}

public class Rezervasyon
{
    public int Id { get; init; }
    public string Pnr { get; init; } = "";
    public string KullaniciAd { get; init; } = "";
    public int UcusId { get; init; }
    public string UcusNo { get; init; } = "";
    public string KalkisKod { get; init; } = "";
    public string KalkisSehir { get; init; } = "";
    public string VarisKod { get; init; } = "";
    public string VarisSehir { get; init; } = "";
    public DateTime KalkisZamani { get; init; }
    public DateTime VarisZamani { get; init; }
    public decimal ToplamTutar { get; init; }
    public string Durum { get; init; } = "";
    public DateTime OlusturmaTarihi { get; init; }
    public int YolcuSayisi { get; init; }
    public int CheckInSayisi { get; init; }
    public decimal IadeOrani { get; init; }
    public int TaksitSayisi { get; init; } = 1;
    public decimal VadeFarki { get; init; }
    public decimal EkTutar { get; init; }
    public int KullanilanPuan { get; init; }
    /// <summary>Gidiş-dönüş alındıysa diğer yönün rezervasyonu.</summary>
    public int? BagliId { get; init; }
    public string BagliPnr { get; init; } = "";
    public bool DonusMu { get; init; }
    public string YonMetni => BagliId is null ? "" : DonusMu ? $"Dönüş · gidiş PNR {BagliPnr}" : $"Gidiş · dönüş PNR {BagliPnr}";
    public string OdemeMetni => TaksitMetni + (KullanilanPuan > 0 ? $", {KullanilanPuan:N0} puan kullanıldı" : "");
    private string TaksitMetni => TaksitSayisi == 1 ? "Tek çekim" : VadeFarki == 0 ? $"{TaksitSayisi} taksit, vade farksız" : $"{TaksitSayisi} taksit, vade farkı {VadeFarki:N2} TL";

    public string Rota => $"{KalkisKod} → {VarisKod}";
    public bool IptalMi => Durum == "Iptal";
    public bool CheckInYapildi => CheckInSayisi > 0;
    public bool GecmisMi => KalkisZamani <= DateTime.Now;
    /// <summary>Uçak indi: rezervasyon artık Seyahatlerim sayfasında gösterilir.</summary>
    public bool TamamlandiMi => !IptalMi && VarisZamani <= DateTime.Now;
    public bool IptalEdilebilir => !IptalMi && !GecmisMi && !CheckInYapildi;
    public bool CheckInAcik => !IptalMi && !CheckInYapildi
        && KalkisZamani - DateTime.Now is var kalan && kalan <= TimeSpan.FromHours(24) && kalan >= TimeSpan.FromHours(1);
    public decimal IadeTutari => Math.Round(ToplamTutar * IadeOrani, 2);
    public string DurumMetni => IptalMi ? "İptal edildi" : TamamlandiMi ? "Tamamlandı" : GecmisMi ? "Uçuşta" : CheckInYapildi ? "Check-in yapıldı" : "Onaylandı";
}

public class Bilet
{
    public int Id { get; init; }
    public string YolcuAd { get; init; } = "";
    public string YolcuSoyad { get; init; } = "";
    public string TcKimlikNo { get; init; } = "";
    public string KoltukNo { get; init; } = "";
    public KoltukSinifi Sinif { get; init; }
    public decimal Fiyat { get; init; }
    public bool AktifMi { get; init; }
    public DateTime? CheckInZamani { get; init; }
    /// <summary>Bagaj ve yemek adları; yoksa boş.</summary>
    public string Ekler { get; init; } = "";
    public string AdSoyad => $"{YolcuAd} {YolcuSoyad}";
    /// <summary>Kişisel veri: ekranda ve PDF'te kimlik numarasının ortası gizlenir.</summary>
    public string MaskeliTc => TcKimlikNo.Length == 11 ? $"{TcKimlikNo[..3]}******{TcKimlikNo[^2..]}" : "";
}

public record GunlukGelir(DateTime Gun, decimal Net, int RezervasyonSayisi);
public record HatSatisi(string Rota, int BiletSayisi, decimal Ciro);
public record EkSatisi(string Ad, int Adet, decimal Ciro);
public record PanoOzeti(decimal BugunNet, decimal AyNet, int AktifRezervasyon, int BugunkuUcus, double OrtalamaDoluluk);

/// <summary>Bir günün en ucuz bilet fiyatı; uçuş yoksa Fiyat boştur.</summary>
public record GunFiyati(DateTime Gun, decimal? Fiyat);

public record TaksitSecenegi(int Sayi, decimal Tutar, decimal VadeFarki)
{
    public decimal Toplam => Tutar + VadeFarki;

    /// <summary>Vade farkı her yön için ayrı yuvarlanır; veritabanındaki ödeme kayıtlarıyla kuruşu kuruşuna aynı olur.</summary>
    public static List<TaksitSecenegi> Hesapla(IEnumerable<(int Sayi, decimal Oran)> oranlar, params decimal[] tutarlar) =>
        oranlar.Select(o => new TaksitSecenegi(o.Sayi, tutarlar.Sum(), tutarlar.Sum(t => Math.Round(t * o.Oran, 2, MidpointRounding.AwayFromZero)))).ToList();
    public string Baslik => Sayi == 1 ? "Tek çekim" : $"{Sayi} taksit";
    public string Aylik => Sayi == 1 ? $"{Toplam:N2} TL" : $"{Sayi} × {Math.Round(Toplam / Sayi, 2):N2} TL";
    public string Not => VadeFarki == 0 ? (Sayi == 1 ? "Peşin" : "Vade farksız") : $"Toplam {Toplam:N2} TL";
}

/// <summary>Havalimanından şehre giden servis hattı.</summary>
public class ServisHatti
{
    public string Firma { get; init; } = "";
    public string Varis { get; init; } = "";
    public string Duraklar { get; init; } = "";
    public TimeSpan IlkSefer { get; init; }
    public TimeSpan SonSefer { get; init; }
    public int SiklikDk { get; init; }
    public int SureDk { get; init; }

    /// <summary>Verilen andan sonraki seferleri hesaplar. Son sefer gece yarısını geçebilir (örnek: 05:00 – 01:30).</summary>
    public List<DateTime> SonrakiSeferler(DateTime an, int adet)
    {
        var sonuc = new List<DateTime>();
        for (var gun = an.Date.AddDays(-1); sonuc.Count < adet; gun = gun.AddDays(1))
        {
            var bitis = gun + SonSefer + (SonSefer < IlkSefer ? TimeSpan.FromDays(1) : TimeSpan.Zero);
            for (var z = gun + IlkSefer; z <= bitis && sonuc.Count < adet; z = z.AddMinutes(SiklikDk))
                if (z >= an) sonuc.Add(z);
        }
        return sonuc;
    }
}
