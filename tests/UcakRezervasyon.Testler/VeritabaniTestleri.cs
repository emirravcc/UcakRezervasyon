using System.IO;
using Microsoft.Data.SqlClient;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Testler;

/// <summary>Testler için geçici bir veritabanı kurar, bitince siler. Asıl veritabanına dokunmaz.</summary>
public class GeciciVeritabani : IAsyncLifetime
{
    private readonly string _ad = $"UcakTest_{Guid.NewGuid():N}";
    public async Task InitializeAsync() => await VeritabaniKurucu.HazirlaAsync(new Ayarlar { Veritabani = _ad }, demoVeri: false);
    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        var b = new SqlConnectionStringBuilder(Sql.BaglantiDizesi) { InitialCatalog = "master" };
        await using var c = new SqlConnection(b.ConnectionString);
        await c.OpenAsync();
        await new SqlCommand($"ALTER DATABASE [{_ad}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_ad}]", c).ExecuteNonQueryAsync();
    }
}

[Trait("Tur", "Veritabani"), Collection("Veritabani")]
public class VeritabaniTestleri : IClassFixture<GeciciVeritabani>
{
    private static int _sayac;
    private readonly Random _r = new(Interlocked.Increment(ref _sayac) * 7919);
    private readonly UcusDeposu _ucuslar = new();
    private readonly RezervasyonDeposu _rez = new();

    private static async Task<int> YolcuId() => (await new KullaniciDeposu().ListeleAsync(VeritabaniKurucu.YolcuEposta))[0].Id;

    /// <summary>Her test kendi uçağı ve uçuşuyla çalışır; testler birbirini etkilemez.</summary>
    private async Task<Ucus> YeniUcus(TimeSpan sonra, int ekonomiSira = 2, bool ters = false)
    {
        var kuyruk = $"T{Guid.NewGuid():N}"[..9];
        await new UcakDeposu().EkleAsync(kuyruk, "Test Uçağı", 1, ekonomiSira);
        var ucak = (await new UcakDeposu().ListeleAsync()).Single(u => u.KuyrukNo == kuyruk);
        var h = await new HavalimaniDeposu().ListeleAsync();
        var kalkis = DateTime.Now.Add(sonra);
        await _ucuslar.KaydetAsync(0, kuyruk, ucak.Id, h[ters ? 1 : 0].Id, h[ters ? 0 : 1].Id, kalkis, kalkis.AddHours(1), 1000, 3000);
        return (await _ucuslar.ListeleAsync(DateTime.Today, kalkis.AddDays(1), kuyruk)).Single();
    }

    private async Task<List<Yolcu>> Yolcular(Ucus u, int adet, KoltukSinifi sinif = KoltukSinifi.Ekonomi) =>
        (await _ucuslar.KoltuklarAsync(u.Id)).Where(k => !k.DoluMu && k.Sinif == sinif).Take(adet).Select(k => new Yolcu
        { Ad = "Test", Soyad = "Yolcu", TcKimlikNo = VeritabaniKurucu.OrnekTc(_r), DogumTarihi = new(1990, 1, 1), Koltuk = k }).ToList();

    private async Task<int> Al(Ucus u, List<Yolcu> y) => await _rez.OlusturAsync(await YolcuId(), u.Id, y, u.GuncelEkonomi * y.Count, "4242");

    private static async Task<int> HataNo(Func<Task> f) => (await Assert.ThrowsAsync<SqlException>(f)).Errors[0].Number;

    /// <summary>Yalnızca bu testin kullandığı yolcu hesabı; istenirse tamamlanmış uçuşla puan kazandırılır.</summary>
    private async Task<int> YeniUye(int puan = 0)
    {
        var eposta = $"u{Guid.NewGuid():N}@test.com";
        var d = new KullaniciDeposu();
        await d.EkleAsync("Puan Yolcusu", eposta, null, "Deneme123");
        int id = (await d.ListeleAsync(eposta))[0].Id;
        if (puan > 0)
        {
            var u = await YeniUcus(TimeSpan.FromDays(2));
            int r = await _rez.OlusturAsync(id, u.Id, await Yolcular(u, 1), u.GuncelEkonomi, "4242");
            await Sql.CalistirAsync("UPDATE dbo.Ucuslar SET KalkisZamani = DATEADD(DAY, -2, SYSDATETIME()), VarisZamani = DATEADD(HOUR, 1, DATEADD(DAY, -2, SYSDATETIME())) WHERE UcusId = @u; UPDATE dbo.Rezervasyonlar SET ToplamTutar = @t WHERE RezervasyonId = @r",
                ("@u", u.Id), ("@r", r), ("@t", puan * 10m));
        }
        return id;
    }

    private static SatisYonu Yon(Ucus u, List<Yolcu> y, int puan = 0, decimal ek = 0, params (int, int)[] ekler) => new(u.Id, y, ekler, u.GuncelEkonomi * y.Count + ek - puan, puan);

    [Fact]
    public async Task Gidis_donus_birlikte_satilir_ve_birbirine_baglanir()
    {
        int k = await YeniUye();
        Ucus g = await YeniUcus(TimeSpan.FromDays(3)), d = await YeniUcus(TimeSpan.FromDays(6), ters: true);
        var (gid, did) = await _rez.GidisDonusAsync(k, Yon(g, await Yolcular(g, 2)), Yon(d, await Yolcular(d, 2)), "4242", 6);
        Rezervasyon rg = (await _rez.GetirAsync(gid))!, rd = (await _rez.GetirAsync(did))!;
        Assert.Equal((did, rd.Pnr, false, gid, rg.Pnr, true), (rg.BagliId!.Value, rg.BagliPnr, rg.DonusMu, rd.BagliId!.Value, rd.BagliPnr, rd.DonusMu));
        // Ekrandaki taksit toplamı, iki ödeme kaydının toplamıyla kuruşu kuruşuna aynıdır
        var t = (await _rez.TaksitlerAsync(rg.ToplamTutar, rd.ToplamTutar)).Single(x => x.Sayi == 6);
        Assert.Equal(t.Toplam, rg.ToplamTutar + rg.VadeFarki + rd.ToplamTutar + rd.VadeFarki);
        // Bir yönün iptali diğerini etkilemez
        await _rez.IptalAsync(gid, k, false);
        Assert.Equal("Onaylandi", (await _rez.GetirAsync(did))!.Durum);
    }

    [Fact]
    public async Task Donus_satilamazsa_gidis_de_satilmaz()
    {
        int k = await YeniUye();
        Ucus g = await YeniUcus(TimeSpan.FromDays(3)), d = await YeniUcus(TimeSpan.FromDays(6), ters: true);
        var dy = await Yolcular(d, 1);
        await Al(d, [new Yolcu { Ad = "Önce", Soyad = "Alan", TcKimlikNo = VeritabaniKurucu.OrnekTc(_r), DogumTarihi = new(1990, 1, 1), Koltuk = dy[0].Koltuk }]);
        Assert.Equal(50005, await HataNo(async () => await _rez.GidisDonusAsync(k, Yon(g, await Yolcular(g, 1)), Yon(d, dy), "4242", 1)));
        Assert.Empty(await _rez.KullanicininAsync(k));
        Assert.Equal(0, (await _ucuslar.GetirAsync(g.Id))!.Dolu);
        // Ters yönde olmayan veya gidişten önceki uçuş dönüş olamaz
        Ucus ayni = await YeniUcus(TimeSpan.FromDays(6)), once = await YeniUcus(TimeSpan.FromDays(2), ters: true);
        foreach (var x in new[] { ayni, once })
            Assert.Equal(50051, await HataNo(async () => await _rez.GidisDonusAsync(k, Yon(g, await Yolcular(g, 1)), Yon(x, await Yolcular(x, 1)), "4242", 1)));
    }

    [Fact]
    public async Task Puan_yarisina_kadar_kullanilir_ve_iptalde_geri_gelir()
    {
        int k = await YeniUye(5000);
        Assert.Equal(5000, await _rez.KullanilabilirPuanAsync(k));
        var u = await YeniUcus(TimeSpan.FromDays(3));
        int yari = PuanKurali.EnFazla(u.GuncelEkonomi);
        Assert.Equal(50052, await HataNo(async () => await _rez.OlusturAsync(k, Yon(u, await Yolcular(u, 1), yari + 1), "4242", 1)));
        int id = await _rez.OlusturAsync(k, Yon(u, await Yolcular(u, 1), yari), "4242", 1);
        var r = (await _rez.GetirAsync(id))!;
        Assert.Equal((yari, u.GuncelEkonomi - yari), (r.KullanilanPuan, r.ToplamTutar));
        Assert.Equal(5000 - yari, await _rez.KullanilabilirPuanAsync(k));
        // Seviye puanı harcamayla düşmez; iade yalnızca karttan çekilen tutar üzerindendir
        Assert.True((await new KullaniciDeposu().OzetAsync(k)).Puan >= 5000);
        Assert.Equal(Math.Round(r.ToplamTutar * 0.9m, 2, MidpointRounding.AwayFromZero), await _rez.IptalAsync(id, k, false));
        Assert.Equal(5000, await _rez.KullanilabilirPuanAsync(k));
        Assert.Equal(50053, await HataNo(async () => await _rez.OlusturAsync(await YeniUye(), Yon(u, await Yolcular(u, 1), 10), "4242", 1)));
    }

    [Fact]
    public async Task Ayni_puan_es_zamanli_iki_satista_harcanamaz()
    {
        int k = await YeniUye(500), basarili = 0, yetersiz = 0;
        var ucuslar = new List<(Ucus U, List<Yolcu> Y)>();
        for (int i = 0; i < 6; i++) { var u = await YeniUcus(TimeSpan.FromDays(3)); ucuslar.Add((u, await Yolcular(u, 1))); }
        await Task.WhenAll(ucuslar.Select(x => Task.Run(async () =>
        {
            try { await _rez.OlusturAsync(k, Yon(x.U, x.Y, 500), "4242", 1); Interlocked.Increment(ref basarili); }
            catch (SqlException ex) when (ex.Errors[0].Number == 50053) { Interlocked.Increment(ref yetersiz); }
        })));
        Assert.Equal((1, 5, 0), (basarili, yetersiz, await _rez.KullanilabilirPuanAsync(k)));
    }

    [Fact]
    public async Task Bagaj_ve_yemek_tutara_bilete_ve_rapora_yansir()
    {
        int k = await YeniUye();
        var u = await YeniUcus(TimeSpan.FromDays(3));
        var y = await Yolcular(u, 2);
        var h = await _rez.EkHizmetlerAsync();
        EkHizmet bagaj = h.First(x => x.Tur == EkHizmet.Bagaj), baska = h.Last(x => x.Tur == EkHizmet.Bagaj), yemek = h.First(x => x.Tur == EkHizmet.Yemek);
        var rapor = new RaporDeposu();
        async Task<int> Satilan() => (await rapor.EkSatislarAsync(DateTime.Today, DateTime.Today)).Where(e => e.Ad == bagaj.Ad).Sum(e => e.Adet);
        int once = await Satilan(), koltuk = y[0].Koltuk.Id;
        // Yanlış tutar, aynı türden iki seçim ve listede olmayan koltuk reddedilir
        Assert.Equal(50007, await HataNo(() => _rez.OlusturAsync(k, Yon(u, y, 0, 0, (koltuk, bagaj.Id)), "4242", 1)));
        Assert.Equal(50050, await HataNo(() => _rez.OlusturAsync(k, Yon(u, y, 0, bagaj.Fiyat + baska.Fiyat, (koltuk, bagaj.Id), (koltuk, baska.Id)), "4242", 1)));
        Assert.Equal(50050, await HataNo(() => _rez.OlusturAsync(k, Yon(u, y, 0, bagaj.Fiyat, (-1, bagaj.Id)), "4242", 1)));
        int id = await _rez.OlusturAsync(k, Yon(u, y, 0, bagaj.Fiyat + yemek.Fiyat, (koltuk, bagaj.Id), (koltuk, yemek.Id)), "4242", 1);
        var r = (await _rez.GetirAsync(id))!;
        Assert.Equal((bagaj.Fiyat + yemek.Fiyat, u.GuncelEkonomi * 2 + bagaj.Fiyat + yemek.Fiyat), (r.EkTutar, r.ToplamTutar));
        var biletler = await _rez.BiletlerAsync(id);
        Assert.Equal($"{bagaj.Ad}, {yemek.Ad}", biletler.Single(b => b.KoltukNo == y[0].Koltuk.No).Ekler);
        Assert.Equal("", biletler.Single(b => b.KoltukNo == y[1].Koltuk.No).Ekler);
        Assert.Equal(once + 1, await Satilan());
        await _rez.IptalAsync(id, k, false);
        Assert.Equal(once, await Satilan());
    }

    [Fact]
    public async Task Yalnizca_tamamlanan_ucus_degerlendirilir_ve_puan_guncellenir()
    {
        int k = await YeniUye(100);
        var d = new DegerlendirmeDeposu();
        var s = Assert.Single(await _rez.SeyahatlerAsync(k));
        await d.KaydetAsync(s.RezervasyonId, k, 5, "Güzeldi");
        await d.KaydetAsync(s.RezervasyonId, k, 2, " ");
        s = Assert.Single(await _rez.SeyahatlerAsync(k));
        Assert.Equal((2, ""), (s.Puan!.Value, s.Yorum));
        Assert.Contains(await d.UcakPuanlariAsync(), p => p is { Model: "Test Uçağı", Adet: 1, Ortalama: 2 });
        Assert.Equal(50061, await HataNo(async () => await d.KaydetAsync(s.RezervasyonId, await YolcuId(), 5, "")));   // başkasının uçuşu
        var u = await YeniUcus(TimeSpan.FromDays(3));
        int gelecek = await _rez.OlusturAsync(k, Yon(u, await Yolcular(u, 1)), "4242", 1);
        Assert.Equal(50061, await HataNo(() => d.KaydetAsync(gelecek, k, 5, "")));
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.KaydetAsync(s.RezervasyonId, k, 0, ""));
    }

    [Fact]
    public async Task Kurulum_ucuslari_ve_koltuklari_uretir()
    {
        Assert.Equal(40, await Sql.DegerAsync<int>("SELECT COUNT(*) FROM dbo.Tarifeler"));
        Assert.True(await Sql.DegerAsync<int>("SELECT COUNT(*) FROM dbo.Ucuslar") >= 1800);
        // Yeniden üretmek mükerrer uçuş oluşturmaz
        await Sql.CalistirAsync("EXEC dbo.sp_UcusUret 45");
        Assert.Equal(0, await Sql.DegerAsync<int>("SELECT COUNT(*) FROM (SELECT UcusNo, KalkisZamani FROM dbo.Ucuslar GROUP BY UcusNo, KalkisZamani HAVING COUNT(*) > 1) x"));
    }

    [Fact]
    public async Task Rezervasyon_bilet_ve_odeme_birlikte_yazilir()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3));
        var id = await Al(u, await Yolcular(u, 2));
        var r = (await _rez.GetirAsync(id))!;
        Assert.Matches("^[A-HJ-NP-Z2-9]{6}$", r.Pnr);
        decimal tutar = u.GuncelEkonomi * 2;
        Assert.Equal((2, tutar, "Onaylandi", 1), (r.YolcuSayisi, r.ToplamTutar, r.Durum, r.TaksitSayisi));
        Assert.Equal(2, (await _ucuslar.GetirAsync(u.Id))!.EkonomiDolu);
        Assert.Equal(tutar, await Sql.DegerAsync<decimal>("SELECT SUM(Tutar) FROM dbo.Odemeler WHERE RezervasyonId = @id", ("@id", id)));
        Assert.Equal(1, await Sql.DegerAsync<int>("SELECT COUNT(*) FROM dbo.IslemLoglari WHERE RezervasyonId = @id", ("@id", id)));
    }

    [Fact]
    public async Task Ayni_koltuga_es_zamanli_20_istekten_yalnizca_biri_basarili_olur()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3));
        var koltuk = (await Yolcular(u, 1))[0].Koltuk;
        int kullanici = await YolcuId(), basarili = 0, reddedilen = 0;
        await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            var y = new Yolcu { Ad = "Es", Soyad = "Zaman", TcKimlikNo = VeritabaniKurucu.OrnekTc(new Random(9000 + i)), DogumTarihi = new(1990, 1, 1), Koltuk = koltuk };
            try { await _rez.OlusturAsync(kullanici, u.Id, [y], u.GuncelEkonomi, "4242"); Interlocked.Increment(ref basarili); }
            catch (SqlException ex) when (ex.Errors[0].Number == 50005) { Interlocked.Increment(ref reddedilen); }
        })));
        Assert.Equal((1, 19), (basarili, reddedilen));
        Assert.Equal(1, (await _ucuslar.GetirAsync(u.Id))!.Dolu);
    }

    [Fact]
    public async Task Ayni_yolcu_ayni_ucusa_iki_kez_binemez()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3));
        var y = await Yolcular(u, 2);
        await Al(u, [y[0]]);
        y[1].TcKimlikNo = y[0].TcKimlikNo;
        Assert.Equal(50006, await HataNo(() => Al(u, [y[1]])));
    }

    [Fact]
    public async Task Baska_ucagin_koltugu_ve_yanlis_tutar_reddedilir()
    {
        Ucus a = await YeniUcus(TimeSpan.FromDays(3)), b = await YeniUcus(TimeSpan.FromDays(3));
        var y = await Yolcular(b, 1);
        Assert.Equal(50004, await HataNo(() => Al(a, y)));
        int k = await YolcuId();
        Assert.Equal(50007, await HataNo(() => _rez.OlusturAsync(k, b.Id, y, 1, "4242")));
        Assert.Equal(0, (await _ucuslar.GetirAsync(b.Id))!.Dolu);
    }

    [Fact]
    public async Task Doluluk_artinca_fiyat_artar()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3), 1);     // 6 ekonomi koltuğu
        decimal eko = u.GuncelEkonomi, bus = u.GuncelBusiness;
        await Al(u, await Yolcular(u, 3));                    // %50
        u = (await _ucuslar.GetirAsync(u.Id))!;
        Assert.Equal((Math.Round(eko * 1.15m), bus), (u.GuncelEkonomi, u.GuncelBusiness));
        await Al(u, await Yolcular(u, 2));                    // %83
        Assert.Equal(Math.Round(eko * 1.30m), (await _ucuslar.GetirAsync(u.Id))!.GuncelEkonomi);
    }

    [Theory]
    [InlineData(72, 0.9)]
    [InlineData(10, 0.5)]
    [InlineData(1, 0)]
    public async Task Iptal_iadesi_kalan_sureye_baglidir(int saat, double oran)
    {
        var u = await YeniUcus(TimeSpan.FromHours(saat) + TimeSpan.FromMinutes(5));
        var y = await Yolcular(u, 1);
        var id = await Al(u, y);
        int k = await YolcuId();
        Assert.Equal(Math.Round(u.GuncelEkonomi * (decimal)oran, 2), await _rez.IptalAsync(id, k, false));
        Assert.Equal(50011, await HataNo(() => _rez.IptalAsync(id, k, false)));
        await Al(u, y);     // koltuk yeniden satılabilir
    }

    [Fact]
    public async Task Baskasinin_rezervasyonuna_islem_yapilamaz()
    {
        var u = await YeniUcus(TimeSpan.FromHours(5));
        var id = await Al(u, await Yolcular(u, 1));
        Assert.Equal(50010, await HataNo(() => _rez.IptalAsync(id, 999999, false)));
        Assert.Equal(50030, await HataNo(() => _rez.CheckInAsync(id, 999999, false)));
    }

    [Fact]
    public async Task Check_in_penceresi_ve_sonrasinda_iptal_yasagi()
    {
        int k = await YolcuId();
        var uzak = await YeniUcus(TimeSpan.FromHours(30));
        var id1 = await Al(uzak, await Yolcular(uzak, 1));
        Assert.Equal(50031, await HataNo(() => _rez.CheckInAsync(id1, k, false)));
        var yakin = await YeniUcus(TimeSpan.FromHours(5));
        var id2 = await Al(yakin, await Yolcular(yakin, 1));
        await _rez.CheckInAsync(id2, k, false);
        Assert.True((await _rez.GetirAsync(id2))!.CheckInYapildi);
        Assert.Equal(50013, await HataNo(() => _rez.IptalAsync(id2, k, false)));
    }

    [Fact]
    public async Task Ucus_iptalinde_tam_iade_yapilir()
    {
        var u = await YeniUcus(TimeSpan.FromHours(3));
        var id = await Al(u, await Yolcular(u, 2));
        await _ucuslar.IptalAsync(u.Id);
        Assert.Equal("Iptal", (await _rez.GetirAsync(id))!.Durum);
        Assert.Equal(u.GuncelEkonomi * 2, await Sql.DegerAsync<decimal>("SELECT SUM(Tutar) FROM dbo.Odemeler WHERE RezervasyonId = @id AND Tur = 'Iade'", ("@id", id)));
    }

    [Fact]
    public async Task Ucak_ayni_anda_iki_seferde_olamaz_ve_satilmis_ucus_tasinamaz()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3));
        var ex = await Assert.ThrowsAsync<SqlException>(() => _ucuslar.KaydetAsync(0, "CAKISMA", u.UcakId, u.KalkisId, u.VarisId, u.KalkisZamani.AddMinutes(30), u.KalkisZamani.AddHours(2), 1000, 3000));
        Assert.Contains("başka bir seferi", Hata.Mesaj(ex));
        await Al(u, await Yolcular(u, 1));
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => _ucuslar.KaydetAsync(u.Id, u.UcusNo, u.UcakId, u.KalkisId, u.VarisId, u.KalkisZamani.AddHours(5), u.VarisZamani.AddHours(5), 1000, 3000));
    }

    [Fact]
    public async Task Kayit_giris_ve_pasif_hesap()
    {
        var d = new KullaniciDeposu();
        await d.EkleAsync("Irmak Işık", "IRMAK@Test.com", null, "Sifre1234");
        var k = await d.GirisAsync("irmak@test.com", "Sifre1234");
        Assert.IsType<Musteri>(k);
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.EkleAsync("Irmak Işık", "irmak@test.com", null, "Sifre1234"));
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.GirisAsync("irmak@test.com", "yanlis"));
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.GirisAsync("' OR 1=1 --", "x"));
        await d.AktiflikAsync(k.Id, false);
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.GirisAsync("irmak@test.com", "Sifre1234"));
    }

    [Fact]
    public async Task Fiyat_kalkisa_yaklastikca_artar()
    {
        decimal Carpan(string kalkis) => Sql.DegerAsync<decimal>("SELECT dbo.fn_TarihCarpani(CAST(@k AS datetime2(0)), CAST('2026-03-01 12:00' AS datetime2(0)))", ("@k", kalkis)).Result;
        Assert.Equal([2.2m, 1.7m, 1.4m, 1.2m, 1.0m, 0.9m, 0.8m],
            await Task.Run(() => new[] { "2026-03-01 18:00", "2026-03-02 06:00", "2026-03-04 06:00", "2026-03-08 06:00", "2026-03-15 06:00", "2026-03-31 06:00", "2026-04-10 06:00" }.Select(Carpan).ToArray()));
        // Yılbaşı döneminde %25 ek artış
        Assert.Equal(2.75m, await Sql.DegerAsync<decimal>("SELECT dbo.fn_TarihCarpani('2026-12-31 18:00', '2026-12-31 08:00')"));
    }

    [Fact]
    public async Task Fiyat_takvimi_arama_sonucuyla_aynidir()
    {
        var h = (await new HavalimaniDeposu().ListeleAsync()).ToDictionary(x => x.Kod, x => x.Id);
        var gunler = await _ucuslar.FiyatTakvimiAsync(h["IST"], h["AYT"], DateTime.Today.AddDays(1), 7, 1, KoltukSinifi.Ekonomi);
        Assert.Equal(7, gunler.Count);
        foreach (var g in gunler)
            Assert.Equal((await _ucuslar.AraAsync(h["IST"], h["AYT"], g.Gun, 1, KoltukSinifi.Ekonomi)).Min(u => (decimal?)u.GuncelEkonomi), g.Fiyat);
        Assert.All(await _ucuslar.FiyatTakvimiAsync(h["VAN"], h["LHR"], DateTime.Today, 7, 1, KoltukSinifi.Ekonomi), g => Assert.Null(g.Fiyat));
    }

    [Fact]
    public async Task Taksit_vade_farki_ayri_tutulur_ve_iadeye_katilmaz()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3));
        int k = await YolcuId();
        var secenek = (await _rez.TaksitlerAsync(u.GuncelEkonomi)).Single(t => t.Sayi == 6);
        var id = await _rez.OlusturAsync(k, u.Id, await Yolcular(u, 1), u.GuncelEkonomi, "4242", 6);
        var r = (await _rez.GetirAsync(id))!;
        Assert.Equal((6, secenek.VadeFarki, u.GuncelEkonomi), (r.TaksitSayisi, r.VadeFarki, r.ToplamTutar));
        Assert.Equal(Math.Round(u.GuncelEkonomi * 0.06m, 2), r.VadeFarki);
        Assert.Equal(Math.Round(u.GuncelEkonomi * 0.9m, 2), await _rez.IptalAsync(id, k, false));
        var y = await Yolcular(u, 1);
        Assert.Equal(50008, await HataNo(() => _rez.OlusturAsync(k, u.Id, y, u.GuncelEkonomi, "4242", 5)));
    }

    [Fact]
    public async Task Her_havalimaninin_konumu_ve_servisi_var()
    {
        foreach (var h in await new HavalimaniDeposu().ListeleAsync())
        {
            Assert.NotNull(h.Enlem);
            Assert.NotEmpty(await new ServisDeposu().ListeleAsync(h.Id));
        }
    }

    [Fact]
    public async Task Profil_kaydedilir_denetlenir_ve_ozeti_hesaplanir()
    {
        var d = new KullaniciDeposu();
        await d.EkleAsync("Profil Deneme", "profil@test.com", null, "Sifre1234");
        var k = (await d.ListeleAsync("profil@test.com")).Single();
        Assert.Equal((null, 7), (k.Yas, k.EksikAlanlar.Count));
        (k.Telefon, k.DogumTarihi, k.Cinsiyet, k.TcKimlikNo, k.Sehir, k.KoltukTercihi, k.AcilKisi, k.AcilTelefon) =
            ("0532 123 45 67", DateTime.Today.AddYears(-30), 'E', VeritabaniKurucu.OrnekTc(new Random(77)), "Elazığ", "Cam", "Yakın Kişi", "0533 123 45 67");
        await d.ProfilGuncelleAsync(k);
        k = (await d.GetirAsync(k.Id))!;
        Assert.Equal((30, "Erkek", "Elazığ", 100), (k.Yas, k.CinsiyetMetni, k.Sehir, k.DolulukYuzde));

        async Task Reddedilir(Action<Kullanici> boz) { var x = (await d.GetirAsync(k.Id))!; boz(x); await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.ProfilGuncelleAsync(x)); }
        await Reddedilir(x => x.DogumTarihi = DateTime.Today.AddDays(1));
        await Reddedilir(x => x.TcKimlikNo = "12345678901");
        await Reddedilir(x => x.Telefon = "abc");
        await Reddedilir(x => x.AcilTelefon = "");
        await Reddedilir(x => x.Telefon = "");      // kayıtta zorunlu alanlar sonradan silinemez
        await Reddedilir(x => x.TcKimlikNo = null);
        await Reddedilir(x => x.Cinsiyet = null);
        var baska = (await d.GetirAsync(await YolcuId()))!;
        baska.TcKimlikNo = k.TcKimlikNo;
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.ProfilGuncelleAsync(baska));   // aynı T.C. iki hesapta olamaz

        Assert.Equal((0, 0, "Klasik"), ((await d.OzetAsync(k.Id)).Yaklasan, (await d.OzetAsync(k.Id)).Puan, (await d.OzetAsync(k.Id)).Seviye.Ad));
        var u = await YeniUcus(TimeSpan.FromDays(3));
        var id = await _rez.OlusturAsync(k.Id, u.Id, await Yolcular(u, 1), u.GuncelEkonomi, "4242");
        var o = await d.OzetAsync(k.Id);
        Assert.Equal((1, u.GuncelEkonomi, u.VarisSehir), (o.Yaklasan, o.Harcama, o.FavoriSehir));
        var h = (await new HavalimaniDeposu().ListeleAsync()).ToDictionary(x => x.Id);
        Assert.InRange(o.ToplamKm, UcusTakip.MesafeKm(h[u.KalkisId], h[u.VarisId]) * 0.99 - 1, UcusTakip.MesafeKm(h[u.KalkisId], h[u.VarisId]) * 1.01 + 1);
        await _rez.IptalAsync(id, k.Id, false);
        Assert.Equal(0m, (await d.OzetAsync(k.Id)).Harcama);
    }

    [Fact]
    public async Task Kayitta_butun_alanlar_zorunludur()
    {
        var d = new KullaniciDeposu();
        string tc = VeritabaniKurucu.OrnekTc(new Random(601));
        Task Kayit(string ad = "Kayıt Deneme", string? t = null, char? c = 'E', string tel = "0532 123 45 67", string eposta = "kayit@test.com", bool kvkk = true) =>
            d.KayitOlAsync(ad, t ?? tc, c, tel, eposta, "Sifre1234", kvkk);
        foreach (var f in new Func<Task>[] { () => Kayit(ad: ""), () => Kayit(t: ""), () => Kayit(t: "12345678901"), () => Kayit(c: null), () => Kayit(tel: ""), () => Kayit(tel: "123"), () => Kayit(eposta: ""), () => Kayit(kvkk: false) })
            await Assert.ThrowsAsync<IsKuraliHatasi>(f);
        await Kayit();
        var k = (await d.ListeleAsync("kayit@test.com")).Single();
        Assert.Equal((tc, 'E', "0532 123 45 67"), (k.TcKimlikNo, k.Cinsiyet, k.Telefon));
        Assert.Contains("T.C.", (await Assert.ThrowsAsync<IsKuraliHatasi>(() => Kayit(eposta: "baska@test.com"))).Message);
        Assert.Contains("e-posta", (await Assert.ThrowsAsync<IsKuraliHatasi>(() => Kayit(t: VeritabaniKurucu.OrnekTc(new Random(602))))).Message);
    }

    [Fact]
    public async Task Seyahatler_yalnizca_inen_ve_iptal_edilmeyen_ucuslardir()
    {
        var d = new KullaniciDeposu();
        await d.EkleAsync("Gezgin Deneme", "gezgin@test.com", null, "Sifre1234");
        int k = (await d.ListeleAsync("gezgin@test.com")).Single().Id;
        async Task<int> Bilet(int kalkisSaatOnce, bool iptal = false)
        {
            var u = await YeniUcus(TimeSpan.FromDays(3));
            var id = await _rez.OlusturAsync(k, u.Id, await Yolcular(u, 2), u.GuncelEkonomi * 2, "4242");
            if (iptal) await _rez.IptalAsync(id, k, false);
            if (kalkisSaatOnce > 0) await Sql.CalistirAsync("UPDATE dbo.Ucuslar SET KalkisZamani = DATEADD(MINUTE, -@d, SYSDATETIME()), VarisZamani = DATEADD(MINUTE, 60 - @d, SYSDATETIME()) WHERE UcusId = @u", ("@d", kalkisSaatOnce * 60 - 30), ("@u", u.Id));
            return id;
        }
        int inen = await Bilet(5);
        int havada = await Bilet(1), gelecek = await Bilet(0), iptal = await Bilet(5, true);
        var s = Assert.Single(await _rez.SeyahatlerAsync(k));
        Assert.Equal((inen, 2, 2), (s.RezervasyonId, s.YolcuSayisi, s.Koltuklar.Split(", ").Length));
        Assert.True(s.Km > 0);
        Assert.Equal(("Tamamlandı", "Uçuşta", "Onaylandı", "İptal edildi"), ((await _rez.GetirAsync(inen))!.DurumMetni, (await _rez.GetirAsync(havada))!.DurumMetni, (await _rez.GetirAsync(gelecek))!.DurumMetni, (await _rez.GetirAsync(iptal))!.DurumMetni));
        // Üç rezervasyon üç ayrı ekranda kaybolmadan paylaşılır
        Assert.Equal(new[] { havada, gelecek, iptal }.Order(), (await _rez.KullanicininAsync(k)).Where(r => !r.TamamlandiMi).Select(r => r.Id).Order());
    }

    [Fact]
    public async Task Konumu_olmayan_havalimani_profili_ve_seyahatleri_bozmaz()
    {
        var hd = new HavalimaniDeposu();
        await hd.KaydetAsync(new Havalimani { Kod = "QQX", Ad = "Konumsuz Meydan", Sehir = "Konumsuz", Ulke = "Deneme" });
        int h = (await hd.ListeleAsync()).Single(x => x.Kod == "QQX").Id, k = await YolcuId();
        var u = await YeniUcus(TimeSpan.FromDays(3));
        int once = (await new KullaniciDeposu().OzetAsync(k)).Tamamlanan;
        var id = await Al(u, await Yolcular(u, 1));
        await Sql.CalistirAsync("UPDATE dbo.Ucuslar SET VarisId = @h, KalkisZamani = DATEADD(HOUR, -5, SYSDATETIME()), VarisZamani = DATEADD(HOUR, -4, SYSDATETIME()) WHERE UcusId = @u", ("@h", h), ("@u", u.Id));
        Assert.Equal(once + 1, (await new KullaniciDeposu().OzetAsync(k)).Tamamlanan);
        Assert.Equal((0, ""), (await _rez.SeyahatlerAsync(k)).Where(s => s.RezervasyonId == id).Select(s => (s.Km, s.MesafeMetni)).Single());
        // Diğer testler her havalimanında konum bekler
        await Sql.CalistirAsync("UPDATE dbo.Ucuslar SET VarisId = @v WHERE UcusId = @u; DELETE dbo.Havalimanlari WHERE HavalimaniId = @h", ("@v", u.VarisId), ("@u", u.Id), ("@h", h));
    }

    [Fact]
    public async Task Ornek_gecmis_seyahatler_eklenir_ve_panoyu_etkilemez()
    {
        var d = new KullaniciDeposu();
        await d.EkleAsync("Eski Yolcu", "eskiyolcu@test.com", null, "Sifre1234");
        int k = (await d.ListeleAsync("eskiyolcu@test.com")).Single().Id;
        await Sql.CalistirAsync("EXEC dbo.sp_OrnekSeyahatEkle @k", ("@k", k));
        var liste = await _rez.SeyahatlerAsync(k);
        Assert.Equal(10, liste.Count);
        Assert.All(liste, s => Assert.True(s.KalkisZamani < DateTime.Now.AddDays(-45) && s.ToplamTutar > 0 && s.Km > 0));
        Assert.Equal(0, await Sql.DegerAsync<int>("SELECT COUNT(*) FROM dbo.Odemeler o JOIN dbo.Rezervasyonlar r ON r.RezervasyonId = o.RezervasyonId WHERE r.KullaniciId = @k AND o.Tarih > DATEADD(DAY, -30, SYSDATETIME())", ("@k", k)));
        Assert.True((await d.GetirAsync(k))!.KayitTarihi < liste[^1].KalkisZamani);
        Assert.Equal(10, (await d.OzetAsync(k)).Tamamlanan);
    }

    [Fact]
    public async Task Sifremi_unuttum_yalnizca_uc_bilgi_eslesince_calisir()
    {
        var d = new KullaniciDeposu();
        string tc = VeritabaniKurucu.OrnekTc(new Random(701)), baskaTc = VeritabaniKurucu.OrnekTc(new Random(702)), tel = "0532 765 43 21", e = "unutkan@test.com";
        await d.KayitOlAsync("Unutkan Üye", tc, 'E', tel, e, "Sifre1234", true);
        Task Red(string ep, string t, string te, string y = "YeniSifre1") => Assert.ThrowsAsync<IsKuraliHatasi>(() => d.SifreYenileAsync(ep, t, te, y));
        await Red(e, baskaTc, tel);
        await Red(e, tc, "0532 000 00 00");
        await Red("yok@test.com", tc, tel);
        await Red(e, tc, tel, "kisa");
        Assert.NotNull(await d.GirisAsync(e, "Sifre1234"));                  // reddedilen denemeler şifreyi değiştirmez

        await d.SifreYenileAsync(" UNUTKAN@test.com ", tc, "+90 (532) 765 43 21", "YeniSifre1");
        Assert.NotNull(await d.GirisAsync(e, "YeniSifre1"));
        await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.GirisAsync(e, "Sifre1234"));

        for (int i = 0; i < 5; i++) await Red(e, baskaTc, tel);
        Assert.Contains("10 dakika", (await Assert.ThrowsAsync<IsKuraliHatasi>(() => d.SifreYenileAsync(e, tc, tel, "BaskaSifre1"))).Message);

        // T.C. kaydı olmayan hesap boş bilgiyle veya tahminle açılamaz
        await d.EkleAsync("Eksik Bilgi", "eksik@test.com", tel, "Sifre1234");
        await Red("eksik@test.com", "", tel);
        await Red("eksik@test.com", tc, tel);
    }

    [Fact]
    public async Task Kvkk_onay_zamani_kaydedilir()
    {
        await new KullaniciDeposu().KayitOlAsync("Kvkk Deneme", VeritabaniKurucu.OrnekTc(new Random(501)), 'K', "0532 123 45 67", "kvkk@test.com", "Sifre1234", true);
        Assert.Equal(1, await Sql.DegerAsync<int>("SELECT COUNT(*) FROM dbo.Kullanicilar WHERE Eposta = 'kvkk@test.com' AND KvkkOnayTarihi IS NOT NULL"));
    }

    [Fact]
    public async Task Ozet_ve_raporlar_calisir()
    {
        var u = await YeniUcus(TimeSpan.FromDays(3));
        await Al(u, await Yolcular(u, 1));
        var r = new RaporDeposu();
        Assert.True((await r.OzetAsync()).AktifRezervasyon > 0);
        Assert.Equal(14, (await r.GunlukGelirAsync(DateTime.Today.AddDays(-13), DateTime.Today)).Count);
        Assert.NotEmpty(await r.HatlarAsync(DateTime.Today, DateTime.Today, 5));
    }
}

/// <summary>İlk sürümle kurulmuş bir veritabanı yeni sürüme geçerken kayıtlarını korumalıdır.</summary>
[Trait("Tur", "Veritabani"), Collection("Veritabani")]
public class GuncellemeTestleri
{
    [Fact]
    public async Task Eski_veritabani_kayit_kaybetmeden_guncellenir()
    {
        var onceki = Sql.BaglantiDizesi;
        var ad = $"UcakTest_{Guid.NewGuid():N}";
        var b = new SqlConnectionStringBuilder { DataSource = @".\SQLEXPRESS", InitialCatalog = "master", IntegratedSecurity = true, TrustServerCertificate = true };
        await using var c = new SqlConnection(b.ConnectionString);
        await c.OpenAsync();
        async Task Calistir(string sql) { await using var k = new SqlCommand(sql, c) { CommandTimeout = 60 }; await k.ExecuteNonQueryAsync(); }
        try
        {
            await Calistir($"CREATE DATABASE [{ad}] COLLATE Turkish_100_CI_AS");
            await Calistir($"USE [{ad}]");
            var a = typeof(VeritabaniKurucu).Assembly;
            foreach (var betik in new[] { "01_Sema.sql", "02_Programlama.sql", "03_BaslangicVerisi.sql" })
            {
                using var oku = new StreamReader(a.GetManifestResourceStream(betik)!);
                foreach (var parca in System.Text.RegularExpressions.Regex.Split(await oku.ReadToEndAsync(), @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline))
                    if (!string.IsNullOrWhiteSpace(parca)) await Calistir(parca);
            }
            await Calistir(@"INSERT dbo.Kullanicilar (AdSoyad, Eposta, SifreHash, SifreTuz) VALUES (N'Eski Üye', 'eski@test.com', 0x00, 0x00);
                DECLARE @u int = (SELECT TOP 1 UcusId FROM dbo.Ucuslar ORDER BY KalkisZamani DESC), @y dbo.YolcuListesi, @id int, @t decimal(12,2);
                INSERT @y SELECT TOP 1 k.KoltukId, N'Eski', N'Yolcu', '10000000146', '1990-01-01', 'E' FROM dbo.Koltuklar k JOIN dbo.Ucuslar u ON u.UcakId = k.UcakId WHERE u.UcusId = @u AND k.Sinif = 'Ekonomi';
                SELECT @t = GuncelEkonomi FROM dbo.vw_UcusListesi WHERE UcusId = @u;
                EXEC dbo.sp_RezervasyonOlustur 1, @u, @y, @t, '4242', @id OUTPUT;");

            await VeritabaniKurucu.HazirlaAsync(new Ayarlar { Veritabani = ad });
            var r = Assert.Single(await new RezervasyonDeposu().AraAsync(""));
            Assert.Equal(("Eski Üye", 1, 0m), (r.KullaniciAd, r.TaksitSayisi, r.VadeFarki));
            Assert.Equal((0m, 0, (int?)null), (r.EkTutar, r.KullanilanPuan, r.BagliId));
            Assert.Equal(7, await Sql.DegerAsync<int>("SELECT MAX(Surum) FROM dbo.SemaSurumu"));
            // Yönetici hesabı eklenir; sonradan değiştirilen şifresi sonraki açılışta korunur
            var d = new KullaniciDeposu();
            var y = await d.GirisAsync(VeritabaniKurucu.YoneticiEposta, VeritabaniKurucu.YoneticiSifre);
            Assert.True(y.YoneticiMi);
            await d.SifreDegistirAsync(y, VeritabaniKurucu.YoneticiSifre, "YeniSifre77");
            await VeritabaniKurucu.HazirlaAsync(new Ayarlar { Veritabani = ad });   // ikinci açılış sorunsuz
            Assert.Equal(y.Id, (await d.GirisAsync(VeritabaniKurucu.YoneticiEposta, "YeniSifre77")).Id);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await Calistir($"USE master; IF DB_ID('{ad}') IS NOT NULL BEGIN ALTER DATABASE [{ad}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{ad}] END");
            Sql.BaglantiDizesi = onceki;
        }
    }
}
