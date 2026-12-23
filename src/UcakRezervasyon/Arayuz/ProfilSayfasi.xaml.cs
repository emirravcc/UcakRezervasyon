using System.Windows;
using System.Windows.Controls;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class ProfilSayfasi : Sayfa
{
    private const string Secilmedi = "Belirtilmedi";
    private readonly KullaniciDeposu _depo = new();

    public ProfilSayfasi()
    {
        InitializeComponent();
        Cinsiyet.ItemsSource = new[] { Secilmedi, "Kadın", "Erkek" };
        Koltuk.ItemsSource = new[] { Secilmedi, "Cam kenarı", "Koridor" };
        Dogum.DisplayDateEnd = DateTime.Today.AddDays(-1);
    }

    public override async Task YenileAsync()
    {
        var k = await _depo.GetirAsync(Oturum.Aktif.Id) ?? throw new IsKuraliHatasi("Hesap bulunamadı.");
        Oturum.Ac(k);
        Ana.KullaniciyiGoster();
        (AdSoyad.Text, Eposta.Text, Telefon.Text, Sehir.Text) = (k.AdSoyad, k.Eposta, k.Telefon ?? "", k.Sehir ?? "");
        (Tc.Text, AcilKisi.Text, AcilTelefon.Text) = (k.TcKimlikNo ?? "", k.AcilKisi ?? "", k.AcilTelefon ?? "");
        Dogum.SelectedDate = k.DogumTarihi;
        Cinsiyet.SelectedIndex = k.Cinsiyet switch { 'K' => 1, 'E' => 2, _ => 0 };
        Koltuk.SelectedIndex = k.KoltukTercihi switch { "Cam" => 1, "Koridor" => 2, _ => 0 };
        YasYaz();

        BasHarfler.Text = k.BasHarfler;
        AdBaslik.Text = k.AdSoyad;
        KimlikMetni.Text = string.Join("  ·  ", new[] { k.RolAdi, k.Yas is { } y ? $"{y} yaşında" : "", k.CinsiyetMetni, k.Sehir ?? "" }.Where(s => s != ""));
        UyelikTarihi.Text = $"{k.KayitTarihi:MMMM yyyy} tarihinden beri üye";
        EksikKutusu.Visibility = k.EksikAlanlar.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        DolulukMetni.Text = $"Profilin %{k.DolulukYuzde} tamam";
        DolulukCubugu.Value = k.DolulukYuzde;
        EksikMetni.Text = $"Eksik: {string.Join(", ", k.EksikAlanlar)}";

        var o = await _depo.OzetAsync(k.Id);
        (Tamamlanan.Text, Yaklasan.Text, Mesafe.Text, SehirSayisi.Text) = ($"{o.Tamamlanan}", $"{o.Yaklasan}", $"{o.ToplamKm:N0} km", $"{o.SehirSayisi}");
        Favori.Text = o.FavoriSehir == "" ? "–" : o.FavoriSehir;
        Favori.ToolTip = o.FavoriSehir;
        SeviyeMetni.Text = $"{o.Seviye.Ad} üye";
        PuanMetni.Text = $"{o.Puan:N0} puan";
        SeviyeCubugu.Width = 264 * o.Seviye.Ilerleme(o.Puan);
        SeviyeNotu.Text = o.Seviye.Sonraki is { } s ? $"{s.Ad} seviyesine {s.EnAzPuan - o.Puan:N0} puan kaldı." : "En üst seviyedesin.";
        SeviyeNotu.Text += $"\nHarcanabilir: {await new RezervasyonDeposu().KullanilabilirPuanAsync(k.Id):N0} puan. Uçtukça eklenir.";
    }

    private void YasYaz() => Yas.Text = Dogum.SelectedDate is { } d && d < DateTime.Today ? $"{Dogrulama.YasHesapla(d, DateTime.Today)}" : "";
    private void Dogum_Changed(object? sender, SelectionChangedEventArgs e) => YasYaz();

    private async void Kaydet_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        // Hatalı giriş oturumdaki kullanıcıyı bozmasın diye değişiklik yeni bir kopyada yapılır
        var k = await _depo.GetirAsync(Oturum.Aktif.Id) ?? throw new IsKuraliHatasi("Hesap bulunamadı.");
        (k.AdSoyad, k.Telefon, k.Sehir, k.TcKimlikNo) = (AdSoyad.Text, Telefon.Text, Sehir.Text, Tc.Text);
        (k.AcilKisi, k.AcilTelefon, k.DogumTarihi) = (AcilKisi.Text, AcilTelefon.Text, Dogum.SelectedDate);
        k.Cinsiyet = Cinsiyet.SelectedIndex switch { 1 => 'K', 2 => 'E', _ => null };
        k.KoltukTercihi = Koltuk.SelectedIndex switch { 1 => "Cam", 2 => "Koridor", _ => null };
        await _depo.ProfilGuncelleAsync(k);
        await YenileAsync();
    }, "Bilgilerin kaydedildi.");

    private void Yeni_Changed(object sender, RoutedEventArgs e)
    {
        int g = Dogrulama.SifreGucu(Yeni.Password);
        GucCubugu.Visibility = g == 0 ? Visibility.Collapsed : Visibility.Visible;
        GucCubugu.Value = g;
        GucCubugu.Foreground = Firca(g <= 1 ? "Kirmizi" : g == 2 ? "Turuncu" : "Yesil");
        GucMetni.Text = new[] { "", "Zayıf", "Orta", "Güçlü", "Çok güçlü" }[g];
    }

    private async void Sifre_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        if (Yeni.Password != Tekrar.Password) throw new IsKuraliHatasi("Yeni şifreler birbiriyle aynı değil.");
        await _depo.SifreDegistirAsync(Oturum.Aktif, Eski.Password, Yeni.Password);
        Eski.Clear(); Yeni.Clear(); Tekrar.Clear();
    }, "Şifren değiştirildi.");
}
