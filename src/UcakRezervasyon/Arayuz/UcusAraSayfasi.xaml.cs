using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

/// <summary>Arama sonucundaki bir uçuşun, seçilen sınıfa göre ekrandaki görünümü.</summary>
public record UcusKarti(Ucus Ucus, KoltukSinifi Sinif, string PuanMetni = "")
{
    public decimal Fiyat => Ucus.FiyatGetir(Sinif);
    public string FiyatMetni => $"{Fiyat:N0} TL";
    private int Bos => Ucus.BosKoltuk(Sinif);
    public string KoltukMetni => Bos <= 10 ? $"Son {Bos} koltuk" : "kişi başı";
    public Brush KoltukRengi => Sayfa.Firca(Bos <= 10 ? "Turuncu" : "Soluk");
}

/// <summary>Tarih şeridindeki bir gün: en ucuz fiyatıyla birlikte.</summary>
public record GunKutusu(GunFiyati Veri, bool Secili, bool EnUcuz)
{
    public bool Var => Veri.Fiyat != null;
    public string Ad => $"{Veri.Gun:d MMM ddd}";
    public string FiyatMetni => Veri.Fiyat is { } f ? $"{f:N0} TL" : "Uçuş yok";
    public Brush Zemin => Secili ? Sayfa.Firca("Mavi") : Brushes.White;
    public Brush AdRengi => Secili ? Brushes.White : Sayfa.Firca("Soluk");
    public Brush FiyatRengi => Secili ? Brushes.White : Sayfa.Firca(EnUcuz ? "Yesil" : "Lacivert");
}

public partial class UcusAraSayfasi : Sayfa
{
    private readonly UcusDeposu _ucuslar = new();
    private const int SeritGunu = 7;
    private List<UcusKarti> _kartlar = [];
    private DateTime _seritBasi;
    private Dictionary<string, string> _puanlar = [];
    /// <summary>Gidiş-dönüşte seçilen gidiş; doluysa ekran dönüş uçuşlarını gösterir.</summary>
    private Ucus? _gidis;
    private DateTime EnErken => _gidis?.VarisZamani.Date ?? DateTime.Today;
    private DatePicker AktifTarih => _gidis is null ? Tarih : Donus;

    private readonly string _kalkisKod, _varisKod;

    public UcusAraSayfasi(string kalkis = "IST", string varis = "AYT")
    {
        (_kalkisKod, _varisKod) = (kalkis, varis);
        InitializeComponent();
        YolcuSayisi.ItemsSource = Enumerable.Range(1, 6);
        YolcuSayisi.SelectedIndex = 0;
        Sinif.ItemsSource = Enum.GetValues<KoltukSinifi>();
        Sinif.SelectedIndex = 0;
        Siralama.ItemsSource = new[] { "Kalkış saatine göre", "En ucuz önce", "En kısa süre önce" };
        Siralama.SelectedIndex = 0;
        Tarih.DisplayDateStart = DateTime.Today;
        Tarih.DisplayDateEnd = DateTime.Today.AddDays(44);
        Donus.DisplayDateEnd = Tarih.DisplayDateEnd;
        Tarih.SelectedDate = DateTime.Today.AddDays(1);
        Donus.SelectedDate = DateTime.Today.AddDays(4);
    }

    public override async Task YenileAsync()
    {
        var liste = await new HavalimaniDeposu().ListeleAsync();
        Kalkis.ItemsSource = Varis.ItemsSource = liste;
        Kalkis.SelectedItem = liste.FirstOrDefault(h => h.Kod == _kalkisKod) ?? liste.FirstOrDefault();
        Varis.SelectedItem = liste.FirstOrDefault(h => h.Kod == _varisKod) ?? liste.LastOrDefault();
        _puanlar = (await new DegerlendirmeDeposu().UcakPuanlariAsync()).ToDictionary(p => p.Model, p => p.Metin);
        await AraAsync();
    }

    /// <summary>Şerit satış aralığında kalır; dönüş ararken gidişten önceki günler gösterilmez.</summary>
    private DateTime Sinirla(DateTime g)
    {
        var son = DateTime.Today.AddDays(45 - SeritGunu);
        g = g > son ? son : g;
        return g < EnErken ? EnErken : g;
    }

    /// <summary>Aranan yönün kalkış ve varış noktası; dönüşte ters çevrilir.</summary>
    private (Havalimani? Kalkis, Havalimani? Varis) Rota() =>
        _gidis is null ? (Kalkis.SelectedItem as Havalimani, Varis.SelectedItem as Havalimani) : (Varis.SelectedItem as Havalimani, Kalkis.SelectedItem as Havalimani);

    /// <summary>Tarih şeridini en ucuz fiyatlarla doldurur.</summary>
    private async Task SeridiYukleAsync(DateTime bas)
    {
        if (Rota() is not ({ } k, { } v) || AktifTarih.SelectedDate is not { } t) return;
        _seritBasi = Sinirla(bas);
        var gunler = await _ucuslar.FiyatTakvimiAsync(k.Id, v.Id, _seritBasi, SeritGunu, (int)YolcuSayisi.SelectedItem, (KoltukSinifi)Sinif.SelectedItem);
        var enUcuz = gunler.Min(g => g.Fiyat);
        Gunler.ItemsSource = gunler.Select(g => new GunKutusu(g, g.Gun == t.Date, g.Fiyat != null && g.Fiyat == enUcuz)).ToList();
        OncekiGunler.IsEnabled = _seritBasi > EnErken;
        SonrakiGunler.IsEnabled = _seritBasi < DateTime.Today.AddDays(45 - SeritGunu);
    }

    private async void Onceki_Click(object sender, RoutedEventArgs e) => await DeneAsync(() => SeridiYukleAsync(_seritBasi.AddDays(-SeritGunu)));
    private async void Sonraki_Click(object sender, RoutedEventArgs e) => await DeneAsync(() => SeridiYukleAsync(_seritBasi.AddDays(SeritGunu)));
    private async void Gun_Click(object sender, RoutedEventArgs e) { AktifTarih.SelectedDate = Veri<GunKutusu>(sender).Veri.Gun; await DeneAsync(AraAsync); }

    private async Task AraAsync()
    {
        if (Rota() is not ({ } k, { } v)) throw new IsKuraliHatasi("Kalkış ve varış noktasını seçin.");
        if (k.Id == v.Id) throw new IsKuraliHatasi("Kalkış ve varış noktası aynı olamaz.");
        if (AktifTarih.SelectedDate is not { } t || t < DateTime.Today) throw new IsKuraliHatasi("Bugün veya sonrası için bir tarih seçin.");
        if (GidisDonus.IsChecked == true && (Donus.SelectedDate is not { } d || d < Tarih.SelectedDate)) throw new IsKuraliHatasi("Dönüş tarihi gidişten önce olamaz.");
        var sinif = (KoltukSinifi)Sinif.SelectedItem;
        _kartlar = (await _ucuslar.AraAsync(k.Id, v.Id, t, (int)YolcuSayisi.SelectedItem, sinif))
            .Where(u => _gidis is null || u.KalkisZamani > _gidis.VarisZamani)   // gidiş uçağı inmeden dönülmez
            .Select(u => new UcusKarti(u, sinif, _puanlar.GetValueOrDefault(u.UcakModel, ""))).ToList();
        SonucMetni.Text = (GidisDonus.IsChecked == true ? _gidis is null ? "Gidiş: " : "Dönüş: " : "") + $"{k.Sehir} → {v.Sehir}, {t:d MMMM dddd}  ·  {_kartlar.Count} uçuş";
        BosMetin.Text = "Bu tarihte uygun uçuş bulunamadı.\nBaşka bir tarih veya güzergâh deneyebilirsin.";
        BosDurum.Visibility = _kartlar.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Sirala();
        await SeridiYukleAsync(t.AddDays(-3));
    }

    private void Sirala() => Sonuclar.ItemsSource = Siralama.SelectedIndex switch
    {
        1 => _kartlar.OrderBy(x => x.Fiyat).ToList(),
        2 => _kartlar.OrderBy(x => x.Ucus.VarisZamani - x.Ucus.KalkisZamani).ToList(),
        _ => _kartlar.OrderBy(x => x.Ucus.KalkisZamani).ToList()
    };

    private async void Ara_Click(object sender, RoutedEventArgs e) => await DeneAsync(AraAsync);

    private async void Yon_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        DonusAlani.Visibility = GidisDonus.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        await DeneAsync(AraAsync);
    }

    private void Tarih_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (Tarih.SelectedDate is not { } t) return;
        if (Donus.SelectedDate < t) Donus.SelectedDate = t.AddDays(3) > Tarih.DisplayDateEnd ? Tarih.DisplayDateEnd : t.AddDays(3);
        Donus.DisplayDateStart = t;
    }

    /// <summary>Gidiş seçilince form kilitlenir ve aynı ekran dönüş uçuşlarını listeler.</summary>
    private async Task GidisAyarlaAsync(Ucus? gidis)
    {
        _gidis = gidis;
        Form.IsEnabled = YonSecimi.IsEnabled = gidis is null;
        GidisSecildi.Visibility = gidis is null ? Visibility.Collapsed : Visibility.Visible;
        if (gidis != null) GidisMetni.Text = $"Gidiş seçildi: {gidis.UcusNo}  ·  {gidis.KalkisZamani:d MMMM dddd HH:mm}. Şimdi dönüş uçuşunu seç.";
        await AraAsync();
    }

    private async void GidisiDegistir_Click(object sender, RoutedEventArgs e) => await DeneAsync(() => GidisAyarlaAsync(null));
    private void Siralama_Changed(object sender, SelectionChangedEventArgs e) => Sirala();
    private void Degistir_Click(object sender, RoutedEventArgs e) => (Kalkis.SelectedItem, Varis.SelectedItem) = (Varis.SelectedItem, Kalkis.SelectedItem);

    private async void Sec_Click(object sender, RoutedEventArgs e)
    {
        var kart = Veri<UcusKarti>(sender);
        if (GidisDonus.IsChecked == true && _gidis is null) { await DeneAsync(() => GidisAyarlaAsync(kart.Ucus)); return; }
        Ana.Git(new SatinAlSayfasi(_gidis is null ? [kart.Ucus] : [_gidis, kart.Ucus], kart.Sinif, (int)YolcuSayisi.SelectedItem));
    }
}
