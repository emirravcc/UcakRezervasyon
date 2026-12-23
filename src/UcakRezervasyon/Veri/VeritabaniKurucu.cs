using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;

namespace UcakRezervasyon.Veri;

/// <summary>SQL Server'ı bulur, veritabanı yoksa gömülü betiklerle kurar ve uçuş takvimini ileri taşır.</summary>
public static class VeritabaniKurucu
{
    private static readonly string[] AdaySunucular = [@".\SQLEXPRESS", ".", @"(localdb)\MSSQLLocalDB"];

    // Kurulumla gelen hesaplar; README.md dosyasında da yazılıdır. Şifre, ilk girişten sonra Profilim sayfasından değiştirilebilir.
    public const string YoneticiEposta = "emir@gokyuzu.com", YoneticiSifre = "Gokyuzu2026!";
    public const string YolcuEposta = "yolcu@gokyuzu.com", YolcuSifre = "Yolcu123";

    private static string Dize(string sunucu, string db, int zamanAsimi = 15) => new SqlConnectionStringBuilder
    {
        DataSource = sunucu, InitialCatalog = db, IntegratedSecurity = true,
        TrustServerCertificate = true, ConnectTimeout = zamanAsimi, ApplicationName = "UcakRezervasyon"
    }.ConnectionString;

    /// <summary>Ayarlardaki sunucuya, boşsa sırayla bilinen yerel sunuculara bağlanmayı dener.</summary>
    public static async Task HazirlaAsync(Ayarlar ayar, bool demoVeri = true)
    {
        Exception? son = null;
        foreach (var sunucu in string.IsNullOrWhiteSpace(ayar.Sunucu) ? AdaySunucular : [ayar.Sunucu.Trim()])
        {
            try
            {
                await using var c = new SqlConnection(Dize(sunucu, "master", 4));
                await c.OpenAsync();
            }
            catch (SqlException ex) { son = ex; continue; }
            await KurAsync(sunucu, ayar.Veritabani, demoVeri);
            return;
        }
        throw son!;
    }

    private static async Task KurAsync(string sunucu, string db, bool demoVeri)
    {
        if (!Regex.IsMatch(db, "^[A-Za-z0-9_]{1,60}$")) throw new IsKuraliHatasi("Veritabanı adı yalnızca harf, rakam ve alt çizgi içerebilir.");
        await using (var c = new SqlConnection(Dize(sunucu, "master")))
        {
            await c.OpenAsync();
            await using var k = new SqlCommand($"IF DB_ID('{db}') IS NULL CREATE DATABASE [{db}] COLLATE Turkish_100_CI_AS;", c);
            await k.ExecuteNonQueryAsync();
        }
        Sql.BaglantiDizesi = Dize(sunucu, db);

        if (await Sql.DegerAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name = 'Kullanicilar'") == 0)
        {
            await BetikleriCalistirAsync(0);
            await HesaplariEkleAsync();
            if (demoVeri) await OrnekRezervasyonEkleAsync();
        }
        else
        {
            // SemaSurumu tablosu yoksa ilk sürümün (01-03 numaralı betikler) veritabanıdır
            bool kayitVar = await Sql.DegerAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name = 'SemaSurumu'") > 0;
            await BetikleriCalistirAsync(kayitVar ? await Sql.DegerAsync<int>("SELECT MAX(Surum) FROM dbo.SemaSurumu") : 3);
            await YoneticiyiEkleAsync();   // önceki sürümle kurulmuş veritabanlarına
            await Sql.CalistirAsync("EXEC dbo.sp_UcusUret 45");   // takvim her açılışta 45 gün ileriye tamamlanır
        }
    }

    /// <summary>
    /// Mevcut sürümden sonraki numaralı betikleri uygular. Hepsi tek transaction içindedir:
    /// kurulum veya güncelleme yarıda kalırsa veritabanı eski hâlinde kalır.
    /// </summary>
    private static async Task BetikleriCalistirAsync(int mevcutSurum)
    {
        var a = Assembly.GetExecutingAssembly();
        var betikler = a.GetManifestResourceNames().Where(n => n.EndsWith(".sql") && int.Parse(n[..2]) > mevcutSurum).Order(StringComparer.Ordinal).ToList();
        if (betikler.Count == 0) return;
        await using var c = new SqlConnection(Sql.BaglantiDizesi);
        await c.OpenAsync();
        await using var tx = (SqlTransaction)await c.BeginTransactionAsync();
        foreach (var ad in betikler)
        {
            using var oku = new StreamReader(a.GetManifestResourceStream(ad)!);
            foreach (var parca in Regex.Split(await oku.ReadToEndAsync(), @"^\s*GO\s*$", RegexOptions.Multiline))
            {
                if (string.IsNullOrWhiteSpace(parca)) continue;
                await using var k = new SqlCommand(parca, c, tx) { CommandTimeout = 120 };
                await k.ExecuteNonQueryAsync();
            }
        }
        await using (var k = new SqlCommand(@"IF OBJECT_ID('dbo.SemaSurumu') IS NULL CREATE TABLE dbo.SemaSurumu (Surum int NOT NULL PRIMARY KEY, Tarih datetime2(0) NOT NULL DEFAULT SYSDATETIME());
            INSERT dbo.SemaSurumu (Surum) VALUES (@s)", c, tx))
        {
            k.Parameters.AddWithValue("@s", int.Parse(betikler[^1][..2]));
            await k.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
    }

    /// <summary>Yönetici hesabı yoksa ekler; varsa şifresine ve bilgilerine dokunmaz.</summary>
    private static async Task YoneticiyiEkleAsync()
    {
        if (await Sql.DegerAsync<int>("SELECT COUNT(*) FROM dbo.Kullanicilar WHERE Eposta = @e", ("@e", YoneticiEposta)) == 0)
            await new KullaniciDeposu().EkleAsync("Emir Avcı", YoneticiEposta, null, YoneticiSifre, "Admin");
    }

    private static async Task HesaplariEkleAsync()
    {
        var depo = new KullaniciDeposu();
        await YoneticiyiEkleAsync();
        await depo.EkleAsync("Deniz Yılmaz", YolcuEposta, "0533 000 00 00", YolcuSifre, tc: OrnekTc(new Random(1998)), cinsiyet: 'K');
        var yolcu = (await depo.ListeleAsync(YolcuEposta))[0];
        (yolcu.DogumTarihi, yolcu.Sehir) = (new DateTime(1998, 4, 12), "İstanbul");
        await depo.ProfilGuncelleAsync(yolcu);
    }

    /// <summary>Panellerin boş görünmemesi için rastgele üretilmiş örnek satışlar ekler (gerçek kişi içermez).</summary>
    private static async Task OrnekRezervasyonEkleAsync()
    {
        var r = new Random(42);
        string[] kadin = ["Elif", "Zeynep", "Ayşe", "Merve", "Derya", "Selin", "Ece", "Gizem"], erkek = ["Mehmet", "Can", "Burak", "Kerem", "Onur", "Mert", "Emre", "Kaan"];
        string[] soyad = ["Yıldız", "Kaya", "Demir", "Şahin", "Çelik", "Arslan", "Koç", "Aydın", "Öztürk", "Güneş", "Polat", "Aksoy"];
        var (hash, tuz) = SifreServisi.Olustur(Guid.NewGuid().ToString());   // örnek hesaplarla giriş yapılamaz
        var musteriler = new List<int>();
        for (int i = 0; i < 14; i++)
        {
            var ad = i % 2 == 0 ? kadin[i / 2] : erkek[i / 2];
            musteriler.Add(await Sql.DegerAsync<int>(
                "INSERT dbo.Kullanicilar (AdSoyad, Eposta, Telefon, SifreHash, SifreTuz, KayitTarihi) OUTPUT inserted.KullaniciId VALUES (@a, @e, NULL, @h, @t, DATEADD(DAY, -@g, SYSDATETIME()))",
                ("@a", $"{ad} {soyad[i % soyad.Length]}"), ("@e", $"ornek{i + 1}@ornek.com"), ("@h", hash), ("@t", tuz), ("@g", 20 + r.Next(60))));
        }
        var yolcu = (await new KullaniciDeposu().ListeleAsync("")).First(k => k.Eposta == YolcuEposta);
        await Sql.CalistirAsync("EXEC dbo.sp_OrnekSeyahatEkle @k; EXEC dbo.sp_OrnekDegerlendirmeEkle @k", ("@k", yolcu.Id));

        var ucuslar = new UcusDeposu();
        var depo = new RezervasyonDeposu();
        var hepsi = (await ucuslar.ListeleAsync(DateTime.Today, DateTime.Today.AddDays(9), "")).Where(u => u.KalkisZamani > DateTime.Now.AddHours(2)).ToList();
        var gozde = hepsi.Take(110).OrderBy(_ => r.Next()).Take(12).ToList();   // tatil dönemi gibi yoğun seferler
        for (int i = 0; i < 420; i++)
        {
            var secilen = i >= 3 && r.Next(5) < 3 ? gozde[r.Next(gozde.Count)] : hepsi[(int)(hepsi.Count * Math.Pow(r.NextDouble(), 1.8))];   // yakın tarihli uçuşlar daha dolu
            var ucus = (await ucuslar.GetirAsync(secilen.Id))!;
            var sinif = r.Next(6) == 0 ? KoltukSinifi.Business : KoltukSinifi.Ekonomi;
            var bos = (await ucuslar.KoltuklarAsync(ucus.Id)).Where(k => !k.DoluMu && k.Sinif == sinif).ToList();
            int adet = Math.Min(1 + r.Next(4), bos.Count);
            if (adet == 0) continue;
            int bas = r.Next(bos.Count - adet + 1);
            var yolcular = bos.Skip(bas).Take(adet).Select(k =>
            {
                bool k1 = r.Next(2) == 0;
                return new Yolcu
                {
                    Koltuk = k, Ad = (k1 ? kadin : erkek)[r.Next(8)], Soyad = soyad[r.Next(soyad.Length)], Cinsiyet = k1 ? 'K' : 'E',
                    TcKimlikNo = OrnekTc(r), DogumTarihi = DateTime.Today.AddDays(-r.Next(20 * 365, 65 * 365))
                };
            }).ToList();
            var sahip = i < 3 ? yolcu.Id : musteriler[r.Next(musteriler.Count)];
            var id = await depo.OlusturAsync(sahip, ucus.Id, yolcular, ucus.FiyatGetir(sinif) * adet, r.Next(1000, 9999).ToString());
            if (i % 19 == 18) await depo.IptalAsync(id, sahip, true);
            // Satışlar son 14 güne yayılır
            await Sql.CalistirAsync(
                "UPDATE dbo.Rezervasyonlar SET OlusturmaTarihi = DATEADD(MINUTE, -@d, OlusturmaTarihi), IptalTarihi = DATEADD(MINUTE, -@d, IptalTarihi) WHERE RezervasyonId = @id; UPDATE dbo.Odemeler SET Tarih = DATEADD(MINUTE, -@d, Tarih) WHERE RezervasyonId = @id; UPDATE dbo.IslemLoglari SET Tarih = DATEADD(MINUTE, -@d, Tarih) WHERE RezervasyonId = @id;",
                ("@d", r.Next(14 * 1440)), ("@id", id));
        }
    }

    /// <summary>Kontrol basamakları tutan, rastgele üretilmiş örnek kimlik numarası.</summary>
    public static string OrnekTc(Random r)
    {
        var h = new int[11];
        h[0] = r.Next(1, 10);
        for (int i = 1; i < 9; i++) h[i] = r.Next(10);
        h[9] = (((h[0] + h[2] + h[4] + h[6] + h[8]) * 7 - (h[1] + h[3] + h[5] + h[7])) % 10 + 10) % 10;
        h[10] = h.Take(10).Sum() % 10;
        return string.Concat(h);
    }
}
