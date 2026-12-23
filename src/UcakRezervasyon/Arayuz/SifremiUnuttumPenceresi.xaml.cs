using System.Windows;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

/// <summary>Kayıtlı bilgiler eşleşirse yeni şifre belirler; başarılıysa DialogResult true döner.</summary>
public partial class SifremiUnuttumPenceresi : Window
{
    public SifremiUnuttumPenceresi(string eposta = "")
    {
        InitializeComponent();
        Eposta.Text = eposta;
        Loaded += (_, _) => { if (Eposta.Text.Length == 0) Eposta.Focus(); else Tc.Focus(); };
    }

    public string GirilenEposta => Eposta.Text.Trim();

    private async void Yenile_Click(object sender, RoutedEventArgs e)
    {
        HataKutusu.Visibility = Visibility.Collapsed;
        YenileDugmesi.IsEnabled = false;
        try
        {
            if (Yeni.Password != Tekrar.Password) throw new IsKuraliHatasi("Yeni şifreler birbiriyle aynı değil.");
            await new KullaniciDeposu().SifreYenileAsync(Eposta.Text, Tc.Text, Telefon.Text, Yeni.Password);
            DialogResult = true;
        }
        catch (Exception ex) { HataMetni.Text = Hata.Mesaj(ex); HataKutusu.Visibility = Visibility.Visible; }
        finally { YenileDugmesi.IsEnabled = true; }
    }
}
