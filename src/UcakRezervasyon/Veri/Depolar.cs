using System.Collections.Concurrent;
using System.Data;
using Microsoft.Data.SqlClient;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;

namespace UcakRezervasyon.Veri;

public class KullaniciDeposu : Depo<Kullanici>
{
    protected override Kullanici Esle(SqlDataReader r)
    {
        var k = Kullanici.Olustur(
            r.Metin("Rol"), r.Sayi("KullaniciId"), r.Metin("AdSoyad"), r.Metin("Eposta"), r["Telefon"] as string, r.Bit("AktifMi"), r.Tarih("KayitTarihi"));
        k.DogumTarihi = r["DogumTarihi"] as DateTime?;
        k.Cinsiyet = r["Cinsiyet"] is string { Length: > 0 } c ? c[0] : null;
        k.TcKimlikNo = r["TcKimlikNo"] as string;
        k.Sehir = r["Sehir"] as string;
        k.KoltukTercihi = r["KoltukTercihi"] as string;
        k.AcilKisi = r["AcilKisi"] as string;
        k.AcilTelefon = r["AcilTelefon"] as string;
        return k;
    }

    private static string Duzelt(string eposta) => eposta.Trim().ToLowerInvariant();

    public Task<List<Kullanici>> ListeleAsync(string arama) => ListeleAsync(
        "SELECT * FROM dbo.Kullanicilar WHERE @a = N'' OR AdSoyad LIKE N'%' + @a + N'%' OR Eposta LIKE N'%' + @a + N'%' ORDER BY Rol, AdSoyad", ("@a", arama.Trim()));

    /// <summary>Kayıt formu: üyelikte istenen bütün alanlar zorunludur.</summary>
    public Task KayitOlAsync(string adSoyad, string tc, char? cinsiyet, string telefon, string eposta, string sifre, bool kvkkOkundu)
    {
        if (adSoyad.Trim().Length < 3) throw new IsKuraliHatasi("Ad soyad en az 3 karakter olmalıdır.");
        if (!Dogrulama.TcGecerliMi(tc.Trim())) throw new IsKuraliHatasi("Geçerli bir T.C. kimlik numarası girin (11 hane).");
        if (cinsiyet is not ('K' or 'E')) throw new IsKuraliHatasi("Cinsiyet seçin.");
        if (!Dogrulama.TelefonGecerliMi(telefon)) throw new IsKuraliHatasi("Geçerli bir telefon numarası girin (örnek: 0532 123 45 67).");
        if (!kvkkOkundu) throw new IsKuraliHatasi("Kayıt olmak için KVKK Aydınlatma Metni'ni okuduğunu işaretle.");
        return EkleAsync(adSoyad, eposta, telefon, sifre, kvkkOkundu: true, tc: tc.Trim(), cinsiyet: cinsiyet);
    }

    public async Task EkleAsync(string adSoyad, string eposta, string? telefon, string sifre, string rol = "Musteri", bool kvkkOkundu = false, string? tc = null, char? cinsiyet = null)
    {
        if (adSoyad.Trim().Length < 3) throw new IsKuraliHatasi("Ad soyad en az 3 karakter olmalıdır.");
        if (!Dogrulama.EpostaGecerliMi(Duzelt(eposta))) throw new IsKuraliHatasi("Geçerli bir e-posta adresi girin.");
        if (!Dogrulama.SifreGucluMu(sifre)) throw new IsKuraliHatasi("Şifre en az 8 karakter olmalı, harf ve rakam içermelidir.");
        var (hash, tuz) = SifreServisi.Olustur(sifre);
        try
        {
            await Sql.CalistirAsync("INSERT dbo.Kullanicilar (AdSoyad, Eposta, Telefon, SifreHash, SifreTuz, Rol, KvkkOnayTarihi, TcKimlikNo, Cinsiyet) VALUES (@a, @e, @t, @h, @z, @r, CASE WHEN @o = 1 THEN SYSDATETIME() END, @tc, @c)",
                ("@a", adSoyad.Trim()), ("@e", Duzelt(eposta)), ("@t", string.IsNullOrWhiteSpace(telefon) ? null : telefon.Trim()), ("@h", hash), ("@z", tuz), ("@r", rol), ("@o", kvkkOkundu), ("@tc", tc), ("@c", cinsiyet?.ToString()));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627) { throw new IsKuraliHatasi(ex.Message.Contains("UX_Kullanicilar_Tc") ? "Bu T.C. kimlik numarasıyla kayıtlı bir hesap var." : "Bu e-posta adresiyle kayıtlı bir hesap var."); }
    }

    public async Task<Kullanici> GirisAsync(string eposta, string sifre)
    {
        var satir = (await Sql.SorguAsync("SELECT * FROM dbo.Kullanicilar WHERE Eposta = @e",
            r => (Kullanici: Esle(r), Hash: (byte[])r["SifreHash"], Tuz: (byte[])r["SifreTuz"]), ("@e", Duzelt(eposta)))).FirstOrDefault();
        // Hangisinin yanlış olduğu bilerek söylenmez
        if (satir.Kullanici is null || !await Task.Run(() => SifreServisi.DogruMu(sifre, satir.Hash, satir.Tuz)))
            throw new IsKuraliHatasi("E-posta veya şifre hatalı.");
        if (!satir.Kullanici.AktifMi) throw new IsKuraliHatasi("Hesabınız pasif durumda. Yöneticiyle iletişime geçin.");
        return satir.Kullanici;
    }

    public Task<Kullanici?> GetirAsync(int id) => TekAsync("SELECT * FROM dbo.Kullanicilar WHERE KullaniciId = @id", ("@id", id));

    /// <summary>Verilen kullanıcının profil alanlarını denetleyip kaydeder. Boş bırakılan alanlar silinir; kayıtta zorunlu olanlar bir kez girildikten sonra silinemez.</summary>
    public async Task ProfilGuncelleAsync(Kullanici k)
    {
        static string? Bos(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        if (k.AdSoyad.Trim().Length < 3) throw new IsKuraliHatasi("Ad soyad en az 3 karakter olmalıdır.");
        if (Bos(k.Telefon) is { } t && !Dogrulama.TelefonGecerliMi(t)) throw new IsKuraliHatasi("Telefon numarası geçersiz (örnek: 0532 123 45 67).");
        if (k.DogumTarihi is { } d && (d >= DateTime.Today || d < DateTime.Today.AddYears(-120))) throw new IsKuraliHatasi("Geçerli bir doğum tarihi seçin.");
        if (Bos(k.TcKimlikNo) is { } tc && !Dogrulama.TcGecerliMi(tc)) throw new IsKuraliHatasi("T.C. kimlik numarası geçersiz.");
        var eski = await GetirAsync(k.Id) ?? throw new IsKuraliHatasi("Hesap bulunamadı.");
        if (Bos(eski.Telefon) != null && Bos(k.Telefon) is null) throw new IsKuraliHatasi("Telefon numarası boş bırakılamaz.");
        if (eski.TcKimlikNo != null && Bos(k.TcKimlikNo) is null) throw new IsKuraliHatasi("T.C. kimlik numarası boş bırakılamaz.");
        if (eski.Cinsiyet != null && k.Cinsiyet is null) throw new IsKuraliHatasi("Cinsiyet boş bırakılamaz.");
        if (Bos(k.AcilKisi) is null != Bos(k.AcilTelefon) is null) throw new IsKuraliHatasi("Acil durum kişisinin adını ve telefonunu birlikte girin.");
        if (Bos(k.AcilTelefon) is { } at && !Dogrulama.TelefonGecerliMi(at)) throw new IsKuraliHatasi("Acil durum telefonu geçersiz.");
        try
        {
            await Sql.CalistirAsync(@"UPDATE dbo.Kullanicilar SET AdSoyad = @a, Telefon = @t, DogumTarihi = @d, Cinsiyet = @c, TcKimlikNo = @tc, Sehir = @s,
                KoltukTercihi = @k, AcilKisi = @ak, AcilTelefon = @at WHERE KullaniciId = @id",
                ("@a", k.AdSoyad.Trim()), ("@t", Bos(k.Telefon)), ("@d", k.DogumTarihi?.Date), ("@c", k.Cinsiyet?.ToString()), ("@tc", Bos(k.TcKimlikNo)), ("@s", Bos(k.Sehir)),
                ("@k", k.KoltukTercihi), ("@ak", Bos(k.AcilKisi)), ("@at", Bos(k.AcilTelefon)), ("@id", k.Id));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627) { throw new IsKuraliHatasi("Bu T.C. kimlik numarası başka bir hesapta kayıtlı."); }
    }

    public async Task<ProfilOzeti> OzetAsync(int id) => (await Sql.SorguAsync("EXEC dbo.sp_ProfilOzeti @id",
        r => new ProfilOzeti(r.Sayi("Tamamlanan"), r.Sayi("Yaklasan"), r.Sayi("ToplamKm"), r.Para("Harcama"), r.Sayi("SehirSayisi"), r.Metin("FavoriSehir")), ("@id", id)))[0];

    public async Task SifreDegistirAsync(Kullanici k, string eski, string yeni)
    {
        try { await GirisAsync(k.Eposta, eski); }
        catch (IsKuraliHatasi) { throw new IsKuraliHatasi("Mevcut şifreniz hatalı."); }
        if (!Dogrulama.SifreGucluMu(yeni)) throw new IsKuraliHatasi("Yeni şifre en az 8 karakter olmalı, harf ve rakam içermelidir.");
        var (hash, tuz) = SifreServisi.Olustur(yeni);
        await Sql.CalistirAsync("UPDATE dbo.Kullanicilar SET SifreHash = @h, SifreTuz = @t WHERE KullaniciId = @id", ("@h", hash), ("@t", tuz), ("@id", k.Id));
    }

    private const int EnFazlaDeneme = 5;
    private static readonly TimeSpan DenemeBekleme = TimeSpan.FromMinutes(10);
    private static readonly ConcurrentDictionary<string, (int Sayi, DateTime Son)> HataliDenemeler = new();

    /// <summary>
    /// Şifremi unuttum: e-posta, T.C. kimlik no ve telefonun üçü de kayıtla eşleşirse şifreyi değiştirir.
    /// Hangisinin yanlış olduğu bilerek söylenmez; art arda hatalı denemede hesap için kısa süre beklenir.
    /// </summary>
    public async Task SifreYenileAsync(string eposta, string tc, string telefon, string yeni)
    {
        var e = Duzelt(eposta);
        if (e == "" || tc.Trim() == "" || telefon.Trim() == "") throw new IsKuraliHatasi("E-posta, T.C. kimlik numarası ve telefonun üçünü de girin.");
        if (!Dogrulama.SifreGucluMu(yeni)) throw new IsKuraliHatasi("Yeni şifre en az 8 karakter olmalı, harf ve rakam içermelidir.");
        var onceki = HataliDenemeler.TryGetValue(e, out var d) && DateTime.Now - d.Son < DenemeBekleme ? d.Sayi : 0;
        if (onceki >= EnFazlaDeneme) throw new IsKuraliHatasi("Çok fazla hatalı deneme yapıldı. 10 dakika sonra tekrar deneyin.");

        var k = await TekAsync("SELECT * FROM dbo.Kullanicilar WHERE Eposta = @e", ("@e", e));
        if (k is not { AktifMi: true, TcKimlikNo: not null, Telefon: not null } || k.TcKimlikNo != tc.Trim() || !Dogrulama.TelefonAyniMi(k.Telefon, telefon))
        {
            HataliDenemeler[e] = (onceki + 1, DateTime.Now);
            throw new IsKuraliHatasi("Bilgiler kayıtlarımızla eşleşmedi. Hesabında T.C. veya telefon kayıtlı değilse yöneticiyle iletişime geç.");
        }
        var (hash, tuz) = SifreServisi.Olustur(yeni);
        await Sql.CalistirAsync("UPDATE dbo.Kullanicilar SET SifreHash = @h, SifreTuz = @t WHERE KullaniciId = @id", ("@h", hash), ("@t", tuz), ("@id", k.Id));
        HataliDenemeler.TryRemove(e, out _);
    }

    public Task AktiflikAsync(int id, bool aktif) =>
        Sql.CalistirAsync("UPDATE dbo.Kullanicilar SET AktifMi = @a WHERE KullaniciId = @id", ("@a", aktif), ("@id", id));
}

public class HavalimaniDeposu : Depo<Havalimani>
{
    protected override Havalimani Esle(SqlDataReader r) => new()
    { Id = r.Sayi("HavalimaniId"), Kod = r.Metin("Kod"), Ad = r.Metin("Ad"), Sehir = r.Metin("Sehir"), Ulke = r.Metin("Ulke"), Enlem = (double?)(r["Enlem"] as decimal?), Boylam = (double?)(r["Boylam"] as decimal?) };

    public Task<List<Havalimani>> ListeleAsync() => ListeleAsync("SELECT * FROM dbo.Havalimanlari ORDER BY Sehir");

    public Task KaydetAsync(Havalimani h)
    {
        if (h.Kod.Length != 3 || !h.Kod.All(char.IsAsciiLetterUpper)) throw new IsKuraliHatasi("IATA kodu 3 büyük harf olmalıdır (örnek: IST).");
        if (h.Enlem is < -90 or > 90 || h.Boylam is < -180 or > 180 || h.Enlem is null != h.Boylam is null) throw new IsKuraliHatasi("Enlem ve boylamı birlikte ve geçerli aralıkta girin.");
        if (h.Ad.Length < 3 || h.Sehir.Length < 2 || h.Ulke.Length < 2) throw new IsKuraliHatasi("Ad, şehir ve ülke alanlarını doldurun.");
        return Sql.CalistirAsync(h.Id == 0
                ? "INSERT dbo.Havalimanlari (Kod, Ad, Sehir, Ulke, Enlem, Boylam) VALUES (@k, @a, @s, @u, @en, @bo)"
                : "UPDATE dbo.Havalimanlari SET Kod = @k, Ad = @a, Sehir = @s, Ulke = @u, Enlem = @en, Boylam = @bo WHERE HavalimaniId = @id",
            ("@k", h.Kod), ("@a", h.Ad), ("@s", h.Sehir), ("@u", h.Ulke), ("@en", h.Enlem), ("@bo", h.Boylam), ("@id", h.Id));
    }

    public async Task SilAsync(int id)
    {
        try { await Sql.CalistirAsync("DELETE dbo.Havalimanlari WHERE HavalimaniId = @id", ("@id", id)); }
        catch (SqlException ex) when (ex.Number == 547) { throw new IsKuraliHatasi("Bu havalimanına bağlı uçuşlar olduğu için silinemez."); }
    }
}

public class ServisDeposu : Depo<ServisHatti>
{
    protected override ServisHatti Esle(SqlDataReader r) => new()
    {
        Firma = r.Metin("Firma"), Varis = r.Metin("Varis"), Duraklar = r.Metin("Duraklar"), IlkSefer = (TimeSpan)r["IlkSefer"], SonSefer = (TimeSpan)r["SonSefer"],
        SiklikDk = r.Sayi("SiklikDk"), SureDk = r.Sayi("SureDk")
    };

    public Task<List<ServisHatti>> ListeleAsync(int havalimaniId) => ListeleAsync("SELECT * FROM dbo.ServisHatlari WHERE HavalimaniId = @h ORDER BY ServisId", ("@h", havalimaniId));
}

public class UcakDeposu : Depo<Ucak>
{
    protected override Ucak Esle(SqlDataReader r) => new()
    { Id = r.Sayi("UcakId"), KuyrukNo = r.Metin("KuyrukNo"), Model = r.Metin("Model"), BusinessSira = r.Sayi("BusinessSira"), EkonomiSira = r.Sayi("EkonomiSira") };

    public Task<List<Ucak>> ListeleAsync() => ListeleAsync("SELECT * FROM dbo.Ucaklar ORDER BY KuyrukNo");

    public Task EkleAsync(string kuyruk, string model, int business, int ekonomi)
    {
        if (kuyruk.Length < 4 || model.Length < 3) throw new IsKuraliHatasi("Kuyruk numarası ve model alanlarını doldurun.");
        if (business is < 0 or > 10 || ekonomi is < 1 or > 50) throw new IsKuraliHatasi("Business 0-10, ekonomi 1-50 sıra olabilir.");
        return Sql.CalistirAsync("EXEC dbo.sp_UcakEkle @k, @m, @b, @e", ("@k", kuyruk), ("@m", model), ("@b", business), ("@e", ekonomi));
    }

    public async Task SilAsync(int id)
    {
        try { await Sql.CalistirAsync("DELETE dbo.Ucaklar WHERE UcakId = @id", ("@id", id)); }
        catch (SqlException ex) when (ex.Number == 547) { throw new IsKuraliHatasi("Bu uçağa bağlı uçuşlar olduğu için silinemez."); }
    }
}

public class UcusDeposu : Depo<Ucus>
{
    protected override Ucus Esle(SqlDataReader r) => new()
    {
        Id = r.Sayi("UcusId"), UcusNo = r.Metin("UcusNo"), UcakId = r.Sayi("UcakId"), UcakModel = r.Metin("UcakModel"), KuyrukNo = r.Metin("KuyrukNo"),
        KalkisId = r.Sayi("KalkisId"), KalkisKod = r.Metin("KalkisKod"), KalkisSehir = r.Metin("KalkisSehir"),
        VarisId = r.Sayi("VarisId"), VarisKod = r.Metin("VarisKod"), VarisSehir = r.Metin("VarisSehir"),
        KalkisZamani = r.Tarih("KalkisZamani"), VarisZamani = r.Tarih("VarisZamani"), Durum = r.Metin("Durum"),
        EkonomiFiyat = r.Para("EkonomiFiyat"), BusinessFiyat = r.Para("BusinessFiyat"), GuncelEkonomi = r.Para("GuncelEkonomi"), GuncelBusiness = r.Para("GuncelBusiness"),
        EkonomiKapasite = r.Sayi("EkonomiKapasite"), BusinessKapasite = r.Sayi("BusinessKapasite"), EkonomiDolu = r.Sayi("EkonomiDolu"), BusinessDolu = r.Sayi("BusinessDolu")
    };

    public Task<List<Ucus>> AraAsync(int kalkis, int varis, DateTime tarih, int yolcu, KoltukSinifi sinif) => ListeleAsync(
        "EXEC dbo.sp_UcusAra @k, @v, @t, @y, @s", ("@k", kalkis), ("@v", varis), ("@t", tarih.Date), ("@y", yolcu), ("@s", sinif.ToString()));

    /// <summary>Başlangıçtan itibaren her gün için en ucuz fiyat; uçuş olmayan günler de listede yer alır.</summary>
    public async Task<List<GunFiyati>> FiyatTakvimiAsync(int kalkis, int varis, DateTime bas, int gun, int yolcu, KoltukSinifi sinif)
    {
        var dolu = await Sql.SorguAsync("EXEC dbo.sp_FiyatTakvimi @k, @v, @b, @g, @y, @s", r => new GunFiyati(r.Tarih("Gun"), r.Para("Fiyat")),
            ("@k", kalkis), ("@v", varis), ("@b", bas.Date), ("@g", gun), ("@y", yolcu), ("@s", sinif.ToString()));
        return Enumerable.Range(0, gun).Select(i => bas.Date.AddDays(i)).Select(g => dolu.FirstOrDefault(d => d.Gun == g) ?? new GunFiyati(g, null)).ToList();
    }

    public Task<List<Ucus>> ListeleAsync(DateTime bas, DateTime bitis, string arama) => ListeleAsync(
        @"SELECT * FROM dbo.vw_UcusListesi WHERE KalkisZamani >= @b AND KalkisZamani < DATEADD(DAY, 1, @s)
          AND (@a = N'' OR UcusNo LIKE N'%' + @a + N'%' OR KalkisKod LIKE @a OR VarisKod LIKE @a OR KalkisSehir LIKE N'%' + @a + N'%' OR VarisSehir LIKE N'%' + @a + N'%')
          ORDER BY KalkisZamani", ("@b", bas.Date), ("@s", bitis.Date), ("@a", arama.Trim()));

    public Task<Ucus?> GetirAsync(int id) => TekAsync("SELECT * FROM dbo.vw_UcusListesi WHERE UcusId = @id", ("@id", id));

    public Task<List<Koltuk>> KoltuklarAsync(int ucusId) => Sql.SorguAsync(
        @"SELECT k.KoltukId, k.SiraNo, k.Harf, k.Sinif, CAST(CASE WHEN b.BiletId IS NULL THEN 0 ELSE 1 END AS bit) AS Dolu
          FROM dbo.Ucuslar u JOIN dbo.Koltuklar k ON k.UcakId = u.UcakId
          LEFT JOIN dbo.Biletler b ON b.UcusId = u.UcusId AND b.KoltukId = k.KoltukId AND b.AktifMi = 1
          WHERE u.UcusId = @id ORDER BY k.SiraNo, k.Harf",
        r => new Koltuk { Id = r.Sayi("KoltukId"), SiraNo = r.Sayi("SiraNo"), Harf = r.Metin("Harf")[0], Sinif = Enum.Parse<KoltukSinifi>(r.Metin("Sinif")), DoluMu = r.Bit("Dolu") },
        ("@id", ucusId));

    public async Task KaydetAsync(int id, string ucusNo, int ucakId, int kalkisId, int varisId, DateTime kalkis, DateTime varis, decimal ekonomi, decimal business)
    {
        if (ucusNo.Length < 3) throw new IsKuraliHatasi("Uçuş numarası girin (örnek: SK101).");
        if (kalkisId == varisId) throw new IsKuraliHatasi("Kalkış ve varış havalimanı aynı olamaz.");
        if (kalkis <= DateTime.Now) throw new IsKuraliHatasi("Kalkış zamanı ileri bir tarih olmalıdır.");
        if (varis <= kalkis) throw new IsKuraliHatasi("Varış zamanı kalkıştan sonra olmalıdır.");
        if (ekonomi <= 0 || business < ekonomi) throw new IsKuraliHatasi("Fiyatlar pozitif olmalı, business fiyatı ekonomiden düşük olmamalıdır.");
        if (id != 0)
        {
            var eski = await GetirAsync(id) ?? throw new IsKuraliHatasi("Uçuş bulunamadı.");
            if (eski.Durum == "Iptal") throw new IsKuraliHatasi("İptal edilmiş uçuş düzenlenemez.");
            // Bilet satılmışsa yolcunun aldığı sefer değiştirilemez, yalnızca fiyat güncellenebilir
            if (eski.Dolu > 0 && (eski.UcakId != ucakId || eski.KalkisId != kalkisId || eski.VarisId != varisId || eski.KalkisZamani != kalkis || eski.VarisZamani != varis || eski.UcusNo != ucusNo))
                throw new IsKuraliHatasi("Bilet satılmış uçuşta yalnızca fiyat değiştirilebilir.");
        }
        await Sql.CalistirAsync(id == 0
                ? "INSERT dbo.Ucuslar (UcusNo, UcakId, KalkisId, VarisId, KalkisZamani, VarisZamani, EkonomiFiyat, BusinessFiyat) VALUES (@n, @u, @k, @v, @kz, @vz, @e, @b)"
                : "UPDATE dbo.Ucuslar SET UcusNo = @n, UcakId = @u, KalkisId = @k, VarisId = @v, KalkisZamani = @kz, VarisZamani = @vz, EkonomiFiyat = @e, BusinessFiyat = @b WHERE UcusId = @id",
            ("@n", ucusNo), ("@u", ucakId), ("@k", kalkisId), ("@v", varisId), ("@kz", kalkis), ("@vz", varis), ("@e", ekonomi), ("@b", business), ("@id", id));
    }

    public Task IptalAsync(int id) => Sql.CalistirAsync("EXEC dbo.sp_UcusIptal @id", ("@id", id));
}

public class RezervasyonDeposu : Depo<Rezervasyon>
{
    protected override Rezervasyon Esle(SqlDataReader r) => new()
    {
        Id = r.Sayi("RezervasyonId"), Pnr = r.Metin("Pnr"), KullaniciAd = r.Metin("KullaniciAd"), UcusId = r.Sayi("UcusId"), UcusNo = r.Metin("UcusNo"),
        KalkisKod = r.Metin("KalkisKod"), KalkisSehir = r.Metin("KalkisSehir"), VarisKod = r.Metin("VarisKod"), VarisSehir = r.Metin("VarisSehir"),
        KalkisZamani = r.Tarih("KalkisZamani"), VarisZamani = r.Tarih("VarisZamani"), ToplamTutar = r.Para("ToplamTutar"), Durum = r.Metin("Durum"),
        OlusturmaTarihi = r.Tarih("OlusturmaTarihi"), YolcuSayisi = r.Sayi("YolcuSayisi"), CheckInSayisi = r.Sayi("CheckInSayisi"), IadeOrani = r.Para("IadeOrani"),
        TaksitSayisi = r.Sayi("TaksitSayisi"), VadeFarki = r.Para("VadeFarki"),
        EkTutar = r.Para("EkTutar"), KullanilanPuan = r.Sayi("KullanilanPuan"), BagliId = r["BagliId"] as int?, BagliPnr = r.Metin("BagliPnr"), DonusMu = r["GidisRezervasyonId"] is int
    };

    public Task<List<Rezervasyon>> KullanicininAsync(int kullaniciId) => ListeleAsync(
        "SELECT * FROM dbo.vw_RezervasyonListesi WHERE KullaniciId = @k ORDER BY OlusturmaTarihi DESC", ("@k", kullaniciId));

    /// <summary>Tamamlanmış uçuşlar, en yeniden eskiye.</summary>
    public Task<List<Seyahat>> SeyahatlerAsync(int kullaniciId) => Sql.SorguAsync("EXEC dbo.sp_Seyahatler @k", r => new Seyahat
    {
        RezervasyonId = r.Sayi("RezervasyonId"), Pnr = r.Metin("Pnr"), UcusNo = r.Metin("UcusNo"), UcakModel = r.Metin("UcakModel"),
        KalkisKod = r.Metin("KalkisKod"), KalkisSehir = r.Metin("KalkisSehir"), VarisKod = r.Metin("VarisKod"), VarisSehir = r.Metin("VarisSehir"),
        KalkisZamani = r.Tarih("KalkisZamani"), VarisZamani = r.Tarih("VarisZamani"), ToplamTutar = r.Para("ToplamTutar"),
        YolcuSayisi = r.Sayi("YolcuSayisi"), Koltuklar = r.Metin("Koltuklar"), Km = r.Sayi("Km"),
        Puan = r["Puan"] is byte p ? p : null, Yorum = r.Metin("Yorum")
    }, ("@k", kullaniciId));

    /// <summary>PNR, hesap sahibi, uçuş numarası veya yolcu adına göre arar.</summary>
    public Task<List<Rezervasyon>> AraAsync(string arama) => ListeleAsync(
        @"SELECT TOP (500) * FROM dbo.vw_RezervasyonListesi r
          WHERE @a = N'' OR r.Pnr LIKE @a + N'%' OR r.UcusNo LIKE @a + N'%' OR r.KullaniciAd LIKE N'%' + @a + N'%'
             OR EXISTS (SELECT 1 FROM dbo.Biletler b WHERE b.RezervasyonId = r.RezervasyonId AND b.YolcuAd + N' ' + b.YolcuSoyad LIKE N'%' + @a + N'%')
          ORDER BY r.OlusturmaTarihi DESC", ("@a", arama.Trim()));

    public Task<Rezervasyon?> GetirAsync(int id) => TekAsync("SELECT * FROM dbo.vw_RezervasyonListesi WHERE RezervasyonId = @id", ("@id", id));

    private const string BiletSorgusu = @"SELECT b.*, k.KoltukNo, k.Sinif,
            (SELECT STRING_AGG(h.Ad, N', ') WITHIN GROUP (ORDER BY h.EkHizmetId) FROM dbo.BiletEkleri e JOIN dbo.EkHizmetler h ON h.EkHizmetId = e.EkHizmetId WHERE e.BiletId = b.BiletId) AS Ekler
        FROM dbo.Biletler b JOIN dbo.Koltuklar k ON k.KoltukId = b.KoltukId";

    private static Bilet BiletEsle(SqlDataReader r) => new()
    {
        Id = r.Sayi("BiletId"), YolcuAd = r.Metin("YolcuAd"), YolcuSoyad = r.Metin("YolcuSoyad"), TcKimlikNo = r.Metin("TcKimlikNo"), KoltukNo = r.Metin("KoltukNo"),
        Sinif = Enum.Parse<KoltukSinifi>(r.Metin("Sinif")), Fiyat = r.Para("Fiyat"), AktifMi = r.Bit("AktifMi"), CheckInZamani = r["CheckInZamani"] as DateTime?, Ekler = r.Metin("Ekler")
    };

    public Task<List<Bilet>> BiletlerAsync(int rezervasyonId) => Sql.SorguAsync(
        BiletSorgusu + " WHERE b.RezervasyonId = @id ORDER BY k.SiraNo, k.Harf",
        BiletEsle, ("@id", rezervasyonId));

    public Task<List<Bilet>> UcusunBiletleriAsync(int ucusId) => Sql.SorguAsync(
        BiletSorgusu + " WHERE b.UcusId = @id AND b.AktifMi = 1 ORDER BY k.SiraNo, k.Harf",
        BiletEsle, ("@id", ucusId));

    private static SqlParameter YolcuTablosu(string ad, IEnumerable<Yolcu> yolcular)
    {
        var t = new DataTable();
        t.Columns.Add("KoltukId", typeof(int)); t.Columns.Add("Ad"); t.Columns.Add("Soyad"); t.Columns.Add("TcKimlikNo");
        t.Columns.Add("DogumTarihi", typeof(DateTime)); t.Columns.Add("Cinsiyet");
        foreach (var y in yolcular) t.Rows.Add(y.Koltuk.Id, y.Ad.Trim(), y.Soyad.Trim(), y.TcKimlikNo, y.DogumTarihi.Date, y.Cinsiyet.ToString());
        return new SqlParameter(ad, SqlDbType.Structured) { TypeName = "dbo.YolcuListesi", Value = t };
    }

    private static SqlParameter EkTablosu(string ad, IEnumerable<(int KoltukId, int EkHizmetId)> ekler)
    {
        var t = new DataTable();
        t.Columns.Add("KoltukId", typeof(int)); t.Columns.Add("EkHizmetId", typeof(int));
        foreach (var (k, e) in ekler) t.Rows.Add(k, e);
        return new SqlParameter(ad, SqlDbType.Structured) { TypeName = "dbo.EkHizmetListesi", Value = t };
    }

    public Task<int> OlusturAsync(int kullaniciId, int ucusId, IEnumerable<Yolcu> yolcular, decimal beklenenTutar, string kartSon4, int taksit = 1) =>
        OlusturAsync(kullaniciId, new SatisYonu(ucusId, yolcular.ToList(), [], beklenenTutar, 0), kartSon4, taksit);

    /// <summary>Tüm yolcuları tablo parametresiyle tek seferde gönderir; asıl denetim saklı yordamdadır.</summary>
    public Task<int> OlusturAsync(int kullaniciId, SatisYonu y, string kartSon4, int taksit) => Sql.DegerAsync<int>(
        "DECLARE @yeni int; EXEC dbo.sp_RezervasyonOlustur @k, @u, @y, @t, @s, @yeni OUTPUT, @ts, @e, @p; SELECT @yeni",
        ("@k", kullaniciId), ("@u", y.UcusId), ("@y", YolcuTablosu("@y", y.Yolcular)), ("@t", y.Tutar), ("@s", kartSon4), ("@ts", taksit),
        ("@e", EkTablosu("@e", y.Ekler)), ("@p", y.Puan));

    /// <summary>İki yönü tek işlemde satar; biri satılamazsa hiçbiri satılmaz.</summary>
    public async Task<(int GidisId, int DonusId)> GidisDonusAsync(int kullaniciId, SatisYonu g, SatisYonu d, string kartSon4, int taksit) => (await Sql.SorguAsync(
        "DECLARE @a int, @b int; EXEC dbo.sp_GidisDonusOlustur @k, @s, @ts, @gu, @gy, @ge, @gt, @gp, @du, @dy, @de, @dt, @dp, @a OUTPUT, @b OUTPUT; SELECT @a AS Gidis, @b AS Donus",
        r => (r.Sayi("Gidis"), r.Sayi("Donus")), ("@k", kullaniciId), ("@s", kartSon4), ("@ts", taksit),
        ("@gu", g.UcusId), ("@gy", YolcuTablosu("@gy", g.Yolcular)), ("@ge", EkTablosu("@ge", g.Ekler)), ("@gt", g.Tutar), ("@gp", g.Puan),
        ("@du", d.UcusId), ("@dy", YolcuTablosu("@dy", d.Yolcular)), ("@de", EkTablosu("@de", d.Ekler)), ("@dt", d.Tutar), ("@dp", d.Puan)))[0];

    public Task<List<EkHizmet>> EkHizmetlerAsync() => Sql.SorguAsync("SELECT * FROM dbo.EkHizmetler WHERE AktifMi = 1 ORDER BY EkHizmetId",
        r => new EkHizmet(r.Sayi("EkHizmetId"), r.Metin("Tur"), r.Metin("Ad"), r.Para("Fiyat")));

    public Task<int> KullanilabilirPuanAsync(int kullaniciId) => Sql.DegerAsync<int>("SELECT dbo.fn_KullanilabilirPuan(@k)", ("@k", kullaniciId));

    /// <summary>Vade oranları veritabanındaki fn_VadeOrani fonksiyonundan gelir; ekranla ödeme hep aynı oranı kullanır.</summary>
    public Task<List<(int Sayi, decimal Oran)>> VadeOranlariAsync() => Sql.SorguAsync(
        "SELECT t.Sayi, dbo.fn_VadeOrani(t.Sayi) AS Oran FROM (VALUES (1),(3),(6),(9),(12)) t(Sayi) ORDER BY t.Sayi", r => (r.Sayi("Sayi"), r.Para("Oran")));

    public async Task<List<TaksitSecenegi>> TaksitlerAsync(params decimal[] tutarlar) => TaksitSecenegi.Hesapla(await VadeOranlariAsync(), tutarlar);

    /// <returns>İade edilen tutar</returns>
    public Task<decimal> IptalAsync(int id, int kullaniciId, bool yonetici) => Sql.DegerAsync<decimal>(
        "DECLARE @iade decimal(12,2); EXEC dbo.sp_RezervasyonIptal @id, @k, @a, @iade OUTPUT; SELECT @iade", ("@id", id), ("@k", kullaniciId), ("@a", yonetici));

    public Task CheckInAsync(int id, int kullaniciId, bool yonetici) =>
        Sql.CalistirAsync("EXEC dbo.sp_CheckIn @id, @k, @a", ("@id", id), ("@k", kullaniciId), ("@a", yonetici));
}

/// <summary>Uçuş değerlendirmeleri.</summary>
public class DegerlendirmeDeposu : Depo<Degerlendirme>
{
    protected override Degerlendirme Esle(SqlDataReader r) => new()
    {
        Puan = (byte)r["Puan"], Yorum = r.Metin("Yorum"), Tarih = r.Tarih("Tarih"), KullaniciAd = r.Metin("KullaniciAd"), UcusNo = r.Metin("UcusNo"),
        Rota = $"{r.Metin("KalkisKod")} → {r.Metin("VarisKod")}", UcakModel = r.Metin("UcakModel"), KuyrukNo = r.Metin("KuyrukNo"), KalkisZamani = r.Tarih("KalkisZamani")
    };

    public Task<List<Degerlendirme>> ListeleAsync() => ListeleAsync("SELECT TOP (500) * FROM dbo.vw_Degerlendirmeler ORDER BY Tarih DESC");

    public Task<List<UcakPuani>> UcakPuanlariAsync() => Sql.SorguAsync(
        "SELECT UcakModel, AVG(CAST(Puan AS float)) AS Ortalama, COUNT(*) AS Adet FROM dbo.vw_Degerlendirmeler GROUP BY UcakModel ORDER BY Ortalama DESC, Adet DESC",
        r => new UcakPuani(r.Metin("UcakModel"), (double)r["Ortalama"], r.Sayi("Adet")));

    /// <summary>Aynı uçuş yeniden değerlendirilirse eski puan güncellenir.</summary>
    public Task KaydetAsync(int rezervasyonId, int kullaniciId, int puan, string yorum)
    {
        if (puan is < 1 or > 5) throw new IsKuraliHatasi("Önce yıldızlardan birini seç.");
        if (yorum.Trim().Length > 500) throw new IsKuraliHatasi("Yorum en fazla 500 karakter olabilir.");
        return Sql.CalistirAsync("EXEC dbo.sp_Degerlendir @r, @k, @p, @y", ("@r", rezervasyonId), ("@k", kullaniciId), ("@p", puan), ("@y", string.IsNullOrWhiteSpace(yorum) ? null : yorum.Trim()));
    }
}

/// <summary>Gösterge paneli ve raporlar için özet sorgular.</summary>
public class RaporDeposu
{
    private const string Net = "ISNULL(SUM(CASE WHEN Tur = 'Odeme' THEN Tutar ELSE -Tutar END), 0)";

    public async Task<PanoOzeti> OzetAsync() => (await Sql.SorguAsync($@"
        SELECT (SELECT {Net} FROM dbo.Odemeler WHERE Tarih >= CAST(SYSDATETIME() AS date)) AS Bugun,
               (SELECT {Net} FROM dbo.Odemeler WHERE Tarih >= DATEADD(DAY, -29, CAST(SYSDATETIME() AS date))) AS Ay,
               (SELECT COUNT(*) FROM dbo.Rezervasyonlar r JOIN dbo.Ucuslar u ON u.UcusId = r.UcusId WHERE r.Durum = 'Onaylandi' AND u.KalkisZamani > SYSDATETIME()) AS Aktif,
               (SELECT COUNT(*) FROM dbo.Ucuslar WHERE Durum = 'Planlandi' AND CAST(KalkisZamani AS date) = CAST(SYSDATETIME() AS date)) AS Ucus,
               (SELECT ISNULL(100.0 * SUM(EkonomiDolu + BusinessDolu) / NULLIF(SUM(EkonomiKapasite + BusinessKapasite), 0), 0) FROM dbo.vw_UcusListesi
                WHERE Durum = 'Planlandi' AND KalkisZamani BETWEEN SYSDATETIME() AND DATEADD(DAY, 3, SYSDATETIME())) AS Doluluk",
        r => new PanoOzeti(r.Para("Bugun"), r.Para("Ay"), r.Sayi("Aktif"), r.Sayi("Ucus"), (double)r.Para("Doluluk"))))[0];

    /// <summary>Satış olmayan günler de sıfır olarak döner; grafikte boşluk kalmaz.</summary>
    public async Task<List<GunlukGelir>> GunlukGelirAsync(DateTime bas, DateTime bitis)
    {
        var dolu = await Sql.SorguAsync($@"SELECT CAST(Tarih AS date) AS Gun, {Net} AS Net, COUNT(CASE WHEN Tur = 'Odeme' THEN 1 END) AS Adet
            FROM dbo.Odemeler WHERE Tarih >= @b AND Tarih < DATEADD(DAY, 1, @s) GROUP BY CAST(Tarih AS date)",
            r => new GunlukGelir(r.Tarih("Gun"), r.Para("Net"), r.Sayi("Adet")), ("@b", bas.Date), ("@s", bitis.Date));
        return Enumerable.Range(0, (bitis.Date - bas.Date).Days + 1).Select(i => bas.Date.AddDays(i))
            .Select(g => dolu.FirstOrDefault(d => d.Gun == g) ?? new GunlukGelir(g, 0, 0)).ToList();
    }

    /// <summary>Geçerli biletlerle satılan bagaj ve yemekler.</summary>
    public Task<List<EkSatisi>> EkSatislarAsync(DateTime bas, DateTime bitis) => Sql.SorguAsync(
        @"SELECT h.Ad, COUNT(*) AS Adet, SUM(e.Fiyat) AS Ciro
          FROM dbo.BiletEkleri e JOIN dbo.EkHizmetler h ON h.EkHizmetId = e.EkHizmetId JOIN dbo.Biletler b ON b.BiletId = e.BiletId
          JOIN dbo.Rezervasyonlar r ON r.RezervasyonId = b.RezervasyonId
          WHERE b.AktifMi = 1 AND r.OlusturmaTarihi >= @b AND r.OlusturmaTarihi < DATEADD(DAY, 1, @s)
          GROUP BY h.Ad ORDER BY SUM(e.Fiyat) DESC",
        r => new EkSatisi(r.Metin("Ad"), r.Sayi("Adet"), r.Para("Ciro")), ("@b", bas.Date), ("@s", bitis.Date));

    public Task<List<HatSatisi>> HatlarAsync(DateTime bas, DateTime bitis, int adet) => Sql.SorguAsync(
        @"SELECT TOP (@n) k.Kod + N' → ' + v.Kod AS Rota, COUNT(*) AS Bilet, SUM(b.Fiyat) AS Ciro
          FROM dbo.Biletler b JOIN dbo.Rezervasyonlar r ON r.RezervasyonId = b.RezervasyonId JOIN dbo.Ucuslar u ON u.UcusId = b.UcusId
          JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
          WHERE b.AktifMi = 1 AND r.OlusturmaTarihi >= @b AND r.OlusturmaTarihi < DATEADD(DAY, 1, @s)
          GROUP BY k.Kod, v.Kod ORDER BY COUNT(*) DESC, SUM(b.Fiyat) DESC",
        r => new HatSatisi(r.Metin("Rota"), r.Sayi("Bilet"), r.Para("Ciro")), ("@n", adet), ("@b", bas.Date), ("@s", bitis.Date));
}
