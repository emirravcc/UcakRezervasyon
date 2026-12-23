using System.Text;
using UcakRezervasyon.Belgeler;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Testler;

[Trait("Tur", "Birim")]
public class BirimTestleri
{
    [Theory]
    [InlineData("10000000146", true)]
    [InlineData("10000000147", false)]
    [InlineData("00000000000", false)]
    [InlineData("1000000014", false)]
    [InlineData("1000000014a", false)]
    [InlineData(null, false)]
    public void Tc_kontrol_basamagi(string? tc, bool beklenen) => Assert.Equal(beklenen, Dogrulama.TcGecerliMi(tc));

    [Fact]
    public void Puan_yonlere_sinir_asilmadan_dagitilir()
    {
        Assert.Equal([500, 200], PuanKurali.Dagit(700, [1000m, 900m]));
        Assert.Equal([300, 0], PuanKurali.Dagit(300, [1000m, 900m]));
        Assert.Equal(449, PuanKurali.EnFazla(899.99m));
    }

    [Fact]
    public void Uretilen_ornek_tcler_gecerlidir()
    {
        var r = new Random(1);
        for (int i = 0; i < 500; i++) Assert.True(Dogrulama.TcGecerliMi(VeritabaniKurucu.OrnekTc(r)));
    }

    [Theory]
    [InlineData("4242 4242 4242 4242", true)]
    [InlineData("4242 4242 4242 4241", false)]
    [InlineData("0000 0000 0000 0000", false)]
    [InlineData("", false)]
    public void Kart_luhn(string kart, bool beklenen) => Assert.Equal(beklenen, Dogrulama.KartGecerliMi(kart));

    [Theory]
    [InlineData("12/26", true)]
    [InlineData("11/26", false)]
    [InlineData("13/27", false)]
    [InlineData("1227", false)]
    public void Kart_son_kullanma(string metin, bool beklenen) => Assert.Equal(beklenen, Dogrulama.SonKullanmaGecerliMi(metin, new DateTime(2026, 12, 31)));

    [Fact]
    public void Yas_dogum_gununde_artar()
    {
        Assert.Equal(17, Dogrulama.YasHesapla(new(2008, 6, 15), new(2026, 6, 14)));
        Assert.Equal(18, Dogrulama.YasHesapla(new(2008, 6, 15), new(2026, 6, 15)));
    }

    [Fact]
    public void Sifre_ozeti_tuzludur_ve_dogrulanir()
    {
        var a = SifreServisi.Olustur("Deneme123");
        var b = SifreServisi.Olustur("Deneme123");
        Assert.NotEqual(a.Hash, b.Hash);
        Assert.True(SifreServisi.DogruMu("Deneme123", a.Hash, a.Tuz));
        Assert.False(SifreServisi.DogruMu("deneme123", a.Hash, a.Tuz));
    }

    [Fact]
    public void Kullanici_turu_menuyu_belirler()
    {
        Kullanici admin = Kullanici.Olustur("Admin", 1, "Ali Can", "a@b.com", null, true, default), yolcu = Kullanici.Olustur("Musteri", 2, "Ece Su", "e@b.com", null, true, default);
        Assert.IsType<Yonetici>(admin);
        Assert.IsType<Musteri>(yolcu);
        Assert.Contains(admin.Menu, m => m.Ekran == Ekran.Kullanicilar);
        Assert.DoesNotContain(yolcu.Menu, m => m.Ekran is Ekran.Kullanicilar or Ekran.Pano or Ekran.Ucuslar);
    }

    [Fact]
    public void Servis_saatleri_gece_yarisini_gecer()
    {
        var h = new ServisHatti { IlkSefer = new(5, 0, 0), SonSefer = new(1, 30, 0), SiklikDk = 30, SureDk = 45 };
        var gun = new DateTime(2026, 5, 10);
        Assert.Equal([gun.AddHours(1), gun.AddHours(1.5), gun.AddHours(5)], h.SonrakiSeferler(gun.AddMinutes(40), 3));
        Assert.Equal([gun.AddHours(9.5)], h.SonrakiSeferler(gun.AddHours(9.25), 1));
    }

    [Fact]
    public void Ucus_takibi_ilerleme_durum_ve_mesafe()
    {
        var k = new DateTime(2026, 5, 10, 10, 0, 0);
        var u = new Ucus { KalkisZamani = k, VarisZamani = k.AddHours(2) };
        Assert.Equal((0d, 0.25, 1d), (UcusTakip.Ilerleme(u, k.AddHours(-1)), UcusTakip.Ilerleme(u, k.AddMinutes(30)), UcusTakip.Ilerleme(u, k.AddHours(3))));
        Assert.Equal(["Planlandı", "Biniş", "Havada", "İndi"], new[] { -60, -40, 0, 120 }.Select(d => UcusTakip.Durum(u, k.AddMinutes(d))));
        Havalimani ist = new() { Enlem = 41.2753, Boylam = 28.7519 }, lhr = new() { Enlem = 51.47, Boylam = -0.4543 };
        Assert.InRange(UcusTakip.MesafeKm(ist, lhr), 2450, 2560);
    }

    [Theory]
    [InlineData(0, "Klasik", 0)]
    [InlineData(2000, "Gümüş", 0.5)]
    [InlineData(3000, "Altın", 0)]
    [InlineData(9000, "Platin", 1)]
    public void Uyelik_seviyesi(int puan, string ad, double ilerleme)
    {
        var s = UyelikSeviyesi.Bul(puan);
        Assert.Equal((ad, ilerleme), (s.Ad, s.Ilerleme(puan)));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("abc", 1)]
    [InlineData("abcdefg1", 2)]
    [InlineData("abcdefghijk1", 3)]
    [InlineData("Abcdefghijk1!", 4)]
    public void Sifre_gucu(string sifre, int beklenen) => Assert.Equal(beklenen, Dogrulama.SifreGucu(sifre));

    [Fact]
    public void Pdf_belgeleri_uretilir()
    {
        var rez = new Rezervasyon { Pnr = "ABC234", UcusNo = "SK1", KalkisKod = "IST", VarisKod = "ADB", KalkisSehir = "İstanbul", VarisSehir = "İzmir", KalkisZamani = DateTime.Now.AddDays(1), VarisZamani = DateTime.Now.AddDays(1.1), ToplamTutar = 100 };
        var bilet = new Bilet { YolcuAd = "Gül", YolcuSoyad = "Işık", TcKimlikNo = "10000000146", KoltukNo = "12A" };
        PdfBelge[] belgeler =
        [
            new BiletPdf(rez, [bilet]),
            new YolcuListesiPdf(new Ucus { UcusNo = "SK1", EkonomiKapasite = 10, KalkisZamani = DateTime.Now }, [bilet]),
            new GelirRaporuPdf(DateTime.Today, DateTime.Today, [new(DateTime.Today, 100, 1)], [new("IST → ADB", 1, 100)], [new("+5 kg bagaj", 1, 250)])
        ];
        Assert.All(belgeler, b => Assert.StartsWith("%PDF", Encoding.ASCII.GetString(b.Olustur(), 0, 4)));
        Assert.Equal("100******46", bilet.MaskeliTc);
    }
}
