using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

/// <summary>Tamamlanan uçuşa yıldız ve yorum verme penceresi. Önceki puan varsa dolu açılır.</summary>
public partial class DegerlendirmePenceresi : Window
{
    private static readonly string[] Adlar = ["Yıldız seç", "Çok kötü", "Kötü", "İdare eder", "İyi", "Çok iyi"];
    private readonly Seyahat _seyahat;
    private int _puan;

    public bool Kaydedildi { get; private set; }

    public DegerlendirmePenceresi(Seyahat seyahat)
    {
        InitializeComponent();
        _seyahat = seyahat;
        UcusMetni.Text = $"{seyahat.KalkisSehir} → {seyahat.VarisSehir}  ·  {seyahat.UcusNo}  ·  {seyahat.KalkisZamani:d MMMM yyyy}";
        Yorum.Text = seyahat.Yorum;
        for (int i = 1; i <= 5; i++)
        {
            int puan = i;
            var d = new Button { Style = (Style)FindResource("BaglantiDugme"), FontSize = 34, Padding = new Thickness(7, 0, 7, 4) };
            AutomationProperties.SetName(d, $"{i} yıldız");
            d.Click += (_, _) => PuanVer(puan);
            Yildizlar.Children.Add(d);
        }
        PuanVer(seyahat.Puan ?? 0);
    }

    private void PuanVer(int puan)
    {
        _puan = puan;
        PuanAdi.Text = Adlar[puan];
        for (int i = 0; i < 5; i++)
        {
            var d = (Button)Yildizlar.Children[i];
            d.Content = i < puan ? "★" : "☆";
            d.Foreground = Sayfa.Firca(i < puan ? "Turuncu" : "Soluk");
        }
    }

    private async void Kaydet_Click(object sender, RoutedEventArgs e)
    {
        KaydetDugmesi.IsEnabled = false;
        try
        {
            await new DegerlendirmeDeposu().KaydetAsync(_seyahat.RezervasyonId, Oturum.Aktif.Id, _puan, Yorum.Text);
            Kaydedildi = true;
            Close();
        }
        catch (Exception ex) { HataMetni.Text = Hata.Mesaj(ex); HataMetni.Visibility = Visibility.Visible; }
        finally { KaydetDugmesi.IsEnabled = true; }
    }

    private void Vazgec_Click(object sender, RoutedEventArgs e) => Close();
}
