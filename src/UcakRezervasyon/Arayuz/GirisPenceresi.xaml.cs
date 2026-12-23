using System.Windows;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class GirisPenceresi : Window
{
    private static bool _hazir;
    private readonly KullaniciDeposu _depo = new();
    private bool _kayitModu;

    public GirisPenceresi()
    {
        InitializeComponent();
        Loaded += async (_, _) => { Eposta.Focus(); if (!_hazir) await HazirlaAsync(); };
    }

    private async Task HazirlaAsync()
    {
        Yukleniyor.Visibility = Visibility.Visible;
        HataGoster(null);
        try
        {
            await Task.Run(() => VeritabaniKurucu.HazirlaAsync(Ayarlar.Oku()));
            _hazir = true;
        }
        catch (Exception ex) { HataGoster(Hata.Mesaj(ex) + " Sunucu adını \"Veritabanı ayarları\" bölümünden değiştirebilirsiniz."); }
        finally { Yukleniyor.Visibility = Visibility.Collapsed; }
    }

    private void HataGoster(string? mesaj, bool basari = false)
    {
        HataMetni.Text = mesaj ?? "";
        HataKutusu.Background = Sayfa.Firca(basari ? "YesilAcik" : "KirmiziAcik");
        HataMetni.Foreground = Sayfa.Firca(basari ? "Yesil" : "Kirmizi");
        HataKutusu.Visibility = mesaj is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void Giris_Click(object sender, RoutedEventArgs e)
    {
        HataGoster(null);
        if (!_hazir) { await HazirlaAsync(); if (!_hazir) return; }
        GirisDugmesi.IsEnabled = false;
        try
        {
            if (_kayitModu)
                await _depo.KayitOlAsync(AdSoyad.Text, Tc.Text, Cinsiyet.SelectedIndex switch { 0 => 'K', 1 => 'E', _ => null }, Telefon.Text, Eposta.Text, GirilenSifre, Kvkk.IsChecked == true);
            Kullanici k = await _depo.GirisAsync(Eposta.Text, GirilenSifre);
            Oturum.Ac(k);
            new AnaPencere().Show();
            Close();
        }
        catch (Exception ex) { HataGoster(Hata.Mesaj(ex)); }
        finally { GirisDugmesi.IsEnabled = true; }
    }

    private void Gecis_Click(object sender, RoutedEventArgs e)
    {
        _kayitModu = !_kayitModu;
        KayitAlani.Visibility = _kayitModu ? Visibility.Visible : Visibility.Collapsed;
        Kvkk.Visibility = _kayitModu ? Visibility.Visible : Visibility.Collapsed;
        GirisSecenekleri.Visibility = _kayitModu ? Visibility.Collapsed : Visibility.Visible;
        Baslik.Text = _kayitModu ? "Kayıt ol" : "Giriş yap";
        AltMetin.Text = _kayitModu ? "Bütün alanlar zorunlu. Şifre en az 8 karakter, harf ve rakam." : "Hesabınla devam et.";
        GirisDugmesi.Content = _kayitModu ? "Kayıt ol ve giriş yap" : "Giriş yap";
        GecisDugmesi.Content = _kayitModu ? "Zaten hesabın var mı? Giriş yap" : "Hesabın yok mu? Kayıt ol";
        HataGoster(null);
    }


    private bool SifreGorunur => SifreAcik.Visibility == Visibility.Visible;
    private string GirilenSifre => SifreGorunur ? SifreAcik.Text : Sifre.Password;

    private void Goz_Click(object sender, RoutedEventArgs e)
    {
        bool goster = !SifreGorunur;
        if (goster) SifreAcik.Text = Sifre.Password; else Sifre.Password = SifreAcik.Text;
        SifreAcik.Visibility = goster ? Visibility.Visible : Visibility.Collapsed;
        Sifre.Visibility = goster ? Visibility.Collapsed : Visibility.Visible;
        GozSimge.Text = goster ? "\uED1A" : "\uE7B3";
        GozDugmesi.ToolTip = goster ? "Şifreyi gizle" : "Şifreyi göster";
        System.Windows.Automation.AutomationProperties.SetName(GozDugmesi, (string)GozDugmesi.ToolTip);
        if (goster) { SifreAcik.Focus(); SifreAcik.CaretIndex = SifreAcik.Text.Length; } else Sifre.Focus();
    }

    private async void Unuttum_Click(object sender, RoutedEventArgs e)
    {
        HataGoster(null);
        if (!_hazir) { await HazirlaAsync(); if (!_hazir) return; }
        var p = new SifremiUnuttumPenceresi(Eposta.Text.Trim()) { Owner = this };
        if (p.ShowDialog() != true) return;
        Eposta.Text = p.GirilenEposta;
        Sifre.Password = SifreAcik.Text = "";
        HataGoster("Şifren yenilendi. Yeni şifrenle giriş yapabilirsin.", basari: true);
        if (SifreGorunur) SifreAcik.Focus(); else Sifre.Focus();
    }

    private void Kvkk_Click(object sender, RoutedEventArgs e) { if (new KvkkPenceresi { Owner = this }.ShowDialog() == true) Kvkk.IsChecked = true; }

    private async void Ayar_Click(object sender, RoutedEventArgs e)
    {
        if (new AyarPenceresi { Owner = this }.ShowDialog() == true) { _hazir = false; await HazirlaAsync(); }
    }
}
