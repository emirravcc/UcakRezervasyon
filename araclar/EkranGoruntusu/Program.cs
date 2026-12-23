// Uygulamayı deneme veritabanıyla açar, düğmelere basarak gezer ve her ekranın görüntüsünü kaydeder.
// Kullanım: EkranGoruntusu <çıktı klasörü>
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Data.SqlClient;
using UcakRezervasyon;
using UcakRezervasyon.Arayuz;
using UcakRezervasyon.Belgeler;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

static class Program
{
    static string _klasor = "";
    static int _kod;

    [STAThread]
    static int Main(string[] a)
    {
        _klasor = Path.GetFullPath(a[0]);
        Directory.CreateDirectory(_klasor);
        App.OtomatikAc = false;
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.InitializeComponent();
        App.KulturAyarla();
        app.Dispatcher.InvokeAsync(async () =>
        {
            try { await Gez(); } catch (Exception ex) { Console.Error.WriteLine(ex); _kod = 1; }
            Environment.Exit(_kod);
        });
        System.Windows.Threading.Dispatcher.Run();
        return _kod;
    }

    static async Task Gez()
    {
        var db = "UcakEkran_" + Guid.NewGuid().ToString("N");
        var sure = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await Task.Run(() => VeritabaniKurucu.HazirlaAsync(new Ayarlar { Veritabani = db }));
            Console.WriteLine($"kurulum {sure.Elapsed.TotalSeconds:F1} sn");
            await Ekranlar();
        }
        finally
        {
            SqlConnection.ClearAllPools();
            var b = new SqlConnectionStringBuilder(Sql.BaglantiDizesi) { InitialCatalog = "master" };
            await using var c = new SqlConnection(b.ConnectionString);
            await c.OpenAsync();
            await new SqlCommand($"IF DB_ID('{db}') IS NOT NULL BEGIN ALTER DATABASE [{db}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{db}] END", c).ExecuteNonQueryAsync();
        }
    }

    static async Task Ekranlar()
    {
        typeof(GirisPenceresi).GetField("_hazir", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.SetValue(null, true);
        var g = Goster(new GirisPenceresi());
        await Bekle(500); Cek(g, "01_giris");
        await Tikla(g, "Hesabın yok mu? Kayıt ol"); await Bekle(200); Cek(g, "02_kayit");
        Bul<TextBox>(g, "AdSoyad").Text = "Deneme Üye"; Bul<TextBox>(g, "Eposta").Text = "deneme@ornek.com"; Bul<PasswordBox>(g, "Sifre").Password = "Deneme123";
        await Tikla(g, "Kayıt ol ve giriş yap"); await Bekle(300);
        if (!Bul<TextBlock>(g, "HataMetni").Text.Contains("T.C.")) throw new Exception("T.C. olmadan kayıt engellenmedi");
        Bul<TextBox>(g, "Tc").Text = "10000000146"; Bul<ComboBox>(g, "Cinsiyet").SelectedIndex = 1; await Tikla(g, "Kayıt ol ve giriş yap"); await Bekle(300);
        if (!Bul<TextBlock>(g, "HataMetni").Text.Contains("telefon")) throw new Exception("Telefonsuz kayıt engellenmedi");
        Bul<TextBox>(g, "Telefon").Text = "0532 123 45 67"; await Tikla(g, "Kayıt ol ve giriş yap"); await Bekle(300); Cek(g, "25_kayit_dolu");
        if (!Bul<TextBlock>(g, "HataMetni").Text.Contains("KVKK")) throw new Exception("KVKK işaretlenmeden kayıt engellenmedi");
        var kv = Goster(new KvkkPenceresi()); await Bekle(300); Cek(kv, "19_kvkk"); kv.Close();
        await Tikla(g, "Zaten hesabın var mı? Giriş yap"); await Bekle(200);
        var su = Goster(new SifremiUnuttumPenceresi(VeritabaniKurucu.YolcuEposta)); await Bekle(300);
        Bul<TextBox>(su, "Tc").Text = "10000000146"; Bul<TextBox>(su, "Telefon").Text = "0533 000 00 00"; Bul<PasswordBox>(su, "Yeni").Password = Bul<PasswordBox>(su, "Tekrar").Password = "Deneme123";
        await Tikla(su, "Şifremi yenile"); await Bekle(700); Cek(su, "28_sifremi_unuttum");
        if (!Bul<TextBlock>(su, "HataMetni").Text.Contains("eşleşmedi")) throw new Exception("Yanlış bilgi reddedilmedi");
        su.Close();
        Bul<TextBox>(g, "Eposta").Text = VeritabaniKurucu.YolcuEposta; Bul<PasswordBox>(g, "Sifre").Password = VeritabaniKurucu.YolcuSifre;
        Bul<Button>(g, "GozDugmesi").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Bekle(200); Cek(g, "20_sifre_goster");
        if (Bul<TextBox>(g, "SifreAcik").Text != VeritabaniKurucu.YolcuSifre) throw new Exception("Şifre gösterilmedi");
        await Tikla(g, "Giriş yap");
        await Bekle(1800);
        var w = Application.Current.Windows.OfType<AnaPencere>().Single(); w.Left = -6000;
        await Bekle(900); Cek(w, "03_ucus_ara");

        Bul<ComboBox>(w, "YolcuSayisi").SelectedItem = 2; await Tikla(w, "Uçuş ara"); await Bekle(700);
        await Tikla(w, "Seç"); await Bekle(900);
        await Tikla(w, "Yolcu bilgilerine geç"); await Bekle(300);
        await Bekleniyor(w, "2 koltuk seçmelisin");
        var bos = Hepsi<ToggleButton>(w).Where(t => t.Tag is Koltuk && t.IsEnabled).ToList();
        foreach (var t in bos.Skip(20).Take(2)) { t.IsChecked = true; t.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
        await Bekle(200); Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; Cek(w, "04_koltuk");
        await Tikla(w, "Yolcu bilgilerine geç"); await Bekle(300);
        await Tikla(w, "Bagaj ve yemeğe geç"); await Bekle(300); await Bekleniyor(w, "ad ve soyadı girin");
        Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed;
        var formlar = (List<YolcuFormu>)Bul<ItemsControl>(w, "YolcuFormlari").ItemsSource;
        await Tikla(w, "Bilgilerimi kullan"); await Bekle(300);
        formlar = (List<YolcuFormu>)Bul<ItemsControl>(w, "YolcuFormlari").ItemsSource;
        if ((formlar[0].Ad, formlar[0].Soyad, formlar[0].Cinsiyet) != ("Deniz", "Yılmaz", "Kadın")) throw new Exception("Profil forma aktarılmadı");
        Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed;
        (formlar[0].Ad, formlar[0].Soyad, formlar[0].Tc, formlar[0].Dogum, formlar[0].Cinsiyet) = ("Deniz", "Yılmaz", "10000000146", new(1998, 4, 12), "Kadın");
        (formlar[1].Ad, formlar[1].Soyad, formlar[1].Tc, formlar[1].Dogum, formlar[1].Cinsiyet) = ("Efe", "Yılmaz", VeritabaniKurucu.OrnekTc(new Random(5)), new(2015, 9, 3), "Erkek");
        Bul<ItemsControl>(w, "YolcuFormlari").Items.Refresh(); await Bekle(400); Cek(w, "05_yolcu");
        await Tikla(w, "Bagaj ve yemeğe geç"); await Bekle(600);
        await Tikla(w, "Ödemeye geç"); await Bekle(600);
        Cek(w, "21_odeme_bos");
        Bul<Button>(w, "DenemeKarti").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Bekle(300);
        var taksitler = Hepsi<RadioButton>(w).Where(x => x.GroupName == "taksit").ToList();
        if (taksitler.Count != 5 || taksitler[0].IsChecked != true) throw new Exception("Taksitler açılmadı");
        taksitler[2].IsChecked = true; await Bekle(200); Cek(w, "06_odeme");
        Bul<Button>(w, "IleriDugmesi").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Bekle(1500); Cek(w, "07_bilet");
        if (!Bul<TextBlock>(w, "AltMetin").Text.Contains("6 taksit")) throw new Exception("Taksit bilgisi bilette yok");
        await Tikla(w, "Şehre ulaşım"); await Bekle(900); Cek(w, "22_ulasim");
        w.Ac(Ekran.Takip); await Bekle(1800); Cek(w, "23_takip");
        w.Ac(Ekran.Rezervasyonlarim); await Bekle(900); Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; Cek(w, "08_rezervasyonlarim");
        await Tikla(w, "İptal et");
        await Bekle(200); Cek(w, "09_iptal_onay"); await Tikla(w, "Rezervasyonu iptal et"); await Bekle(900); await Bekleniyor(w, "Rezervasyon iptal edildi");
        w.Ac(Ekran.Seyahatlerim); await Bekle(900); Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; Cek(w, "26_seyahatlerim");
        await Tikla(w, "Bileti gör"); await Bekle(700); Cek(w, "27_gecmis_bilet");
        await Tikla(w, "Seyahatlerime dön"); await Bekle(700);
        await Tikla(w, "Tekrar uç"); await Bekle(1000);
        if (((Havalimani)Bul<ComboBox>(w, "Kalkis").SelectedItem).Kod != "AYT" || ((Havalimani)Bul<ComboBox>(w, "Varis").SelectedItem).Kod != "IST") throw new Exception("Tekrar uç rotayı doldurmadı");
        w.Ac(Ekran.Profil); await Bekle(900); Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; Cek(w, "10_profil");
        Bul<TextBox>(w, "AcilKisi").Text = "Ece Yılmaz"; Bul<TextBox>(w, "AcilTelefon").Text = "0533 111 11 11"; Bul<ComboBox>(w, "Koltuk").SelectedIndex = 1;
        await Tikla(w, "Bilgileri kaydet"); await Bekle(1000); await Bekleniyor(w, "kaydedildi");
        Hepsi<ScrollViewer>(w).First(x => x.IsVisible && x.ScrollableHeight > 0).ScrollToEnd(); Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; await Bekle(300); Cek(w, "24_profil_tam");
        w.Ac(Ekran.UcusAra); await Bekle(900);
        // Gidiş-dönüş, bagaj/yemek ve puanla ödeme
        Bul<RadioButton>(w, "GidisDonus").IsChecked = true; await Bekle(700); Cek(w, "29_gidis_donus_ara");
        double en = w.Width; w.Width = w.MinWidth; await Bekle(400); Cek(w, "dar_arama"); w.Width = en; await Bekle(200);
        await Tikla(w, "Seç"); await Bekle(900);
        if (!Bul<TextBlock>(w, "SonucMetni").Text.StartsWith("Dönüş: Antalya")) throw new Exception("Dönüş uçuşları gelmedi: " + Bul<TextBlock>(w, "SonucMetni").Text);
        Cek(w, "30_donus_sec");
        await Tikla(w, "Seç"); await Bekle(900);
        if (!System.Text.RegularExpressions.Regex.IsMatch(Bul<TextBlock>(w, "OzetKoltuk").Text, "^[0-9]+[AF]$")) throw new Exception("Koltuk tercihi uygulanmadı");
        await Tikla(w, "Dönüş koltuğuna geç"); await Bekle(800);
        await Tikla(w, "Yolcu bilgilerine geç"); await Bekle(400);
        await Tikla(w, "Bilgilerimi kullan"); await Bekle(300);
        await Tikla(w, "Bagaj ve yemeğe geç"); await Bekle(700);
        var ekler = (List<EkFormu>)Bul<ItemsControl>(w, "EkFormlari").ItemsSource;
        var kutular = Hepsi<ComboBox>(Bul<ItemsControl>(w, "EkFormlari")).ToList();
        kutular[0].SelectedIndex = 2; kutular[1].SelectedIndex = 1; kutular[3].SelectedIndex = 3; await Bekle(300);
        Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; Cek(w, "31_bagaj_yemek");
        if (ekler.Count != 2 || ekler.Sum(x => x.Tutar) != 930) throw new Exception($"Ek hizmet toplamı yanlış: {ekler.Sum(x => x.Tutar)}");
        await Tikla(w, "Ödemeye geç"); await Bekle(700);
        Bul<Button>(w, "DenemeKarti").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Bekle(300);
        string once = Bul<TextBlock>(w, "OzetTutar").Text;
        await Tikla(w, "Hepsini kullan"); await Bekle(500); Cek(w, "32_puanla_odeme");
        double boy = w.Height; w.Height = w.MinHeight; await Bekle(400); Cek(w, "kucuk_pencere"); w.Height = boy; await Bekle(200);
        if (once == Bul<TextBlock>(w, "OzetTutar").Text) throw new Exception("Puan indirimi uygulanmadı");
        Bul<Button>(w, "IleriDugmesi").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); await Bekleniyor(w, "gidiş ve dönüş biletin hazır"); await Bekle(700);
        Bul<Border>(w, "Bildirim").Visibility = Visibility.Collapsed; Cek(w, "33_gidis_bileti");
        await Tikla(w, "Dönüş bileti"); await Bekle(700);
        if (!Bul<TextBlock>(w, "YonMetni").Text.StartsWith("Dönüş")) throw new Exception("Dönüş bileti açılmadı");
        w.Ac(Ekran.Rezervasyonlarim); await Bekle(900); Cek(w, "34_rezervasyonlarim_cift");
        w.Ac(Ekran.Profil); await Bekle(900); Cek(w, "35_profil_puan");
        var seyahat = (await new RezervasyonDeposu().SeyahatlerAsync(Oturum.Aktif.Id)).First(x => x.Puan is null);
        var dp = Goster(new DegerlendirmePenceresi(seyahat)); await Bekle(300);
        await Tikla(dp, "Değerlendirmeyi kaydet"); await Bekle(300);
        if (Bul<TextBlock>(dp, "HataMetni").Visibility != Visibility.Visible) throw new Exception("Yıldızsız değerlendirme kabul edildi");
        Bul<TextBlock>(dp, "HataMetni").Visibility = Visibility.Collapsed;
        ((Button)Bul<StackPanel>(dp, "Yildizlar").Children[3]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Bul<TextBox>(dp, "Yorum").Text = "Kalkış tam saatindeydi, kabin temizdi."; await Bekle(200); Cek(dp, "36_degerlendir");
        await Tikla(dp, "Değerlendirmeyi kaydet"); await Bekle(700);
        if (!dp.Kaydedildi) throw new Exception("Değerlendirme kaydedilmedi");
        w.Close();

        Oturum.Ac(await new KullaniciDeposu().GirisAsync(VeritabaniKurucu.YoneticiEposta, VeritabaniKurucu.YoneticiSifre));
        w = Goster(new AnaPencere()); await Bekle(1500); Cek(w, "11_pano");
        int n = 12;
        foreach (var (e, ad) in new[] { (Ekran.Ucuslar, "ucuslar"), (Ekran.Rezervasyonlar, "rezervasyonlar"), (Ekran.Ucaklar, "ucaklar"), (Ekran.Havalimanlari, "havalimanlari"), (Ekran.Kullanicilar, "kullanicilar"), (Ekran.Raporlar, "raporlar"), (Ekran.Degerlendirmeler, "degerlendirmeler") })
        {
            w.Ac(e); await Bekle(1100);
            if (e == Ekran.Ucuslar) { var l = Bul<DataGrid>(w, "Liste"); l.SelectedIndex = l.Items.Count > 40 ? 40 : 0; await Bekle(300); }
            Cek(w, e == Ekran.Degerlendirmeler ? "37_degerlendirmeler" : $"{n++}_{ad}");
        }
        w.Close();
        var ayar = Goster(new AyarPenceresi()); await Bekle(300); Cek(ayar, "18_ayar"); ayar.Close();

        // PDF örnekleri
        var depo = new RezervasyonDeposu();
        var r = (await depo.AraAsync("")).First(x => !x.IptalMi && x.EkTutar > 0);
        new BiletPdf(r, await depo.BiletlerAsync(r.Id)).Kaydet(Path.Combine(_klasor, "ornek_bilet.pdf"));
        var u = (await new UcusDeposu().GetirAsync(r.UcusId))!;
        new YolcuListesiPdf(u, await depo.UcusunBiletleriAsync(u.Id)).Kaydet(Path.Combine(_klasor, "ornek_yolcu_listesi.pdf"));
        var rp = new RaporDeposu(); DateTime b = DateTime.Today.AddDays(-13), s = DateTime.Today;
        new GelirRaporuPdf(b, s, await rp.GunlukGelirAsync(b, s), await rp.HatlarAsync(b, s, 10), await rp.EkSatislarAsync(b, s)).Kaydet(Path.Combine(_klasor, "ornek_gelir_raporu.pdf"));
        Console.WriteLine("tamam");
    }

    static T Goster<T>(T w) where T : Window { w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -6000; w.Top = 0; w.ShowActivated = false; w.ShowInTaskbar = false; w.Show(); return w; }
    static Task Bekle(int ms) => Task.Delay(ms);

    static IEnumerable<T> Hepsi<T>(DependencyObject k) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(k); i++)
        {
            var c = VisualTreeHelper.GetChild(k, i);
            if (c is T t) yield return t;
            foreach (var x in Hepsi<T>(c)) yield return x;
        }
    }
    static T Bul<T>(DependencyObject k, string ad) where T : FrameworkElement => Hepsi<T>(k).First(x => x.Name == ad);

    /// <summary>Düğme görünene kadar en çok 5 saniye bekler, sonra tıklar.</summary>
    static async Task Tikla(DependencyObject k, string metin)
    {
        for (int i = 0; i < 50 && !Hepsi<Button>(k).Any(b => b.IsVisible && b.IsEnabled && b.Content as string == metin); i++) await Bekle(100);
        var d = Hepsi<Button>(k).FirstOrDefault(b => b.IsVisible && b.IsEnabled && b.Content as string == metin) ?? throw new Exception($"Düğme yok: {metin}");
        ((IInvokeProvider)new ButtonAutomationPeer(d).GetPattern(PatternInterface.Invoke)).Invoke();
    }
    static async Task Bekleniyor(AnaPencere w, string metin)
    {
        for (int i = 0; i < 50 && !Bul<TextBlock>(w, "BildirimMetni").Text.Contains(metin); i++) await Bekle(100);
        var m = Bul<TextBlock>(w, "BildirimMetni").Text;
        if (!m.Contains(metin)) throw new Exception($"Beklenen: {metin} / Görülen: {m}");
    }

    static void Cek(Window w, string ad)
    {
        var e = (FrameworkElement)w.Content;
        e.UpdateLayout();
        var bmp = new RenderTargetBitmap((int)(e.ActualWidth * 1.5), (int)(e.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        var v = new DrawingVisual();
        using (var c = v.RenderOpen()) c.DrawRectangle(new VisualBrush(e) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        bmp.Render(v);
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(Path.Combine(_klasor, ad + ".png")); enc.Save(f);
        Console.WriteLine(ad);
    }
}
