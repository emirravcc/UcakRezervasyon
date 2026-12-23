using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;

namespace UcakRezervasyon.Arayuz;

public partial class AnaPencere : Window
{
    private readonly DispatcherTimer _zamanlayici = new() { Interval = TimeSpan.FromSeconds(4) };
    private TaskCompletionSource<bool>? _onay;

    public AnaPencere()
    {
        InitializeComponent();
        _zamanlayici.Tick += (_, _) => { Bildirim.Visibility = Visibility.Collapsed; _zamanlayici.Stop(); };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && _onay != null) { OnayBitir(false); e.Handled = true; } };
        KullaniciyiGoster();
        Menu.ItemsSource = Oturum.Aktif.Menu;                    // menüyü kullanıcının sınıfı belirler
        Loaded += (_, _) => Ac(Oturum.Aktif.Menu[0].Ekran);
    }

    public void KullaniciyiGoster()
    {
        BasHarfler.Text = Oturum.Aktif.BasHarfler;
        KullaniciAdi.Text = Oturum.Aktif.AdSoyad;
        KullaniciRolu.Text = Oturum.Aktif.RolAdi;
    }

    /// <summary>Menüdeki ekranı açar ve menüde işaretler. Hazır doldurulmuş bir sayfa verilirse onu gösterir.</summary>
    public void Ac(Ekran ekran, Sayfa? hazir = null)
    {
        for (int i = 0; i < Menu.Items.Count; i++)
            if (((MenuOgesi)Menu.Items[i]!).Ekran == ekran && Menu.ItemContainerGenerator.ContainerFromIndex(i) is ContentPresenter c && VisualTreeHelper.GetChildrenCount(c) > 0 && VisualTreeHelper.GetChild(c, 0) is RadioButton r)
                r.IsChecked = true;
        Git(hazir ?? ekran switch
        {
            Ekran.Pano => new PanoSayfasi(),
            Ekran.UcusAra => new UcusAraSayfasi(),
            Ekran.Takip => new TakipSayfasi(),
            Ekran.Ulasim => new UlasimSayfasi(),
            Ekran.Rezervasyonlarim => new RezervasyonlarimSayfasi(),
            Ekran.Seyahatlerim => new SeyahatlerimSayfasi(),
            Ekran.Profil => new ProfilSayfasi(),
            Ekran.Ucuslar => new UcuslarSayfasi(),
            Ekran.Ucaklar => new UcaklarSayfasi(),
            Ekran.Havalimanlari => new HavalimanlariSayfasi(),
            Ekran.Rezervasyonlar => new RezervasyonlarSayfasi(),
            Ekran.Kullanicilar => new KullanicilarSayfasi(),
            Ekran.Raporlar => new RaporlarSayfasi(),
            Ekran.Degerlendirmeler => new DegerlendirmelerSayfasi(),
            _ => throw new ArgumentOutOfRangeException(nameof(ekran))
        });
    }

    public void Git(Sayfa sayfa) => Icerik.Content = sayfa;

    public void Bildir(string mesaj, bool hata = false)
    {
        BildirimMetni.Text = mesaj;
        BildirimSimge.Text = hata ? "\uE783" : "\uE73E";
        Bildirim.Background = Sayfa.Firca(hata ? "Kirmizi" : "Yesil");
        Bildirim.Visibility = Visibility.Visible;
        _zamanlayici.Interval = TimeSpan.FromSeconds(hata ? 7 : 4);
        _zamanlayici.Stop();
        _zamanlayici.Start();
    }

    /// <summary>Geri alınamaz işlemlerden önce onay ister.</summary>
    public Task<bool> OnayAsync(string baslik, string metin, string evet)
    {
        _onay?.TrySetResult(false);
        _onay = new TaskCompletionSource<bool>();
        OnayBaslik.Text = baslik; OnayMetni.Text = metin; OnayEvet.Content = evet;
        OnayPerdesi.Visibility = Visibility.Visible;
        OnayHayir.Focus();
        return _onay.Task;
    }

    private void OnayBitir(bool sonuc)
    {
        OnayPerdesi.Visibility = Visibility.Collapsed;
        var o = _onay; _onay = null;
        o?.TrySetResult(sonuc);
    }

    private void OnayEvet_Click(object sender, RoutedEventArgs e) => OnayBitir(true);
    private void OnayHayir_Click(object sender, RoutedEventArgs e) => OnayBitir(false);
    private void Menu_Click(object sender, RoutedEventArgs e) => Ac(Sayfa.Veri<MenuOgesi>(sender).Ekran);

    private void Cikis_Click(object sender, RoutedEventArgs e)
    {
        Oturum.Kapat();
        new GirisPenceresi().Show();
        Close();
    }
}
