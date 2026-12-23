using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public record PanoKutusu(string Etiket, string Deger, string Not);
public record HatCubugu(string Rota, int Adet, GridLength Dolu, GridLength Kalan);

public partial class PanoSayfasi : Sayfa
{
    private readonly RaporDeposu _rapor = new();
    private List<GunlukGelir> _gunler = [];

    public PanoSayfasi() => InitializeComponent();

    public override async Task YenileAsync()
    {
        TarihMetni.Text = $"{DateTime.Now:d MMMM yyyy dddd}";
        DateTime bas = DateTime.Today.AddDays(-13), son = DateTime.Today;
        var o = await _rapor.OzetAsync();
        Kutular.ItemsSource = new PanoKutusu[]
        {
            new("Bugünkü net gelir", $"{o.BugunNet:N0} TL", "iadeler düşülmüş"),
            new("Son 30 gün net gelir", $"{o.AyNet:N0} TL", "iadeler düşülmüş"),
            new("Aktif rezervasyon", $"{o.AktifRezervasyon:N0}", "henüz uçmamış"),
            new("Bugünkü uçuş", $"{o.BugunkuUcus}", "planlanan sefer"),
            new("Ortalama doluluk", $"%{o.OrtalamaDoluluk:F0}", "önümüzdeki 3 gün"),
        };
        var hatlar = await _rapor.HatlarAsync(bas, son, 6);
        int enCok = hatlar.Count == 0 ? 1 : hatlar.Max(h => h.BiletSayisi);
        Hatlar.ItemsSource = hatlar.Select(h => new HatCubugu(h.Rota, h.BiletSayisi, new(h.BiletSayisi, GridUnitType.Star), new(enCok - h.BiletSayisi, GridUnitType.Star)));
        Ucuslar.ItemsSource = (await new UcusDeposu().ListeleAsync(DateTime.Today, DateTime.Today.AddDays(1), "")).Where(u => u.KalkisZamani > DateTime.Now && u.Durum == "Planlandi").Take(8).ToList();
        _gunler = await _rapor.GunlukGelirAsync(bas, son);
        Ciz();
    }

    private void Grafik_SizeChanged(object sender, SizeChangedEventArgs e) => Ciz();

    /// <summary>Çubuk grafiği elle çizer: ızgara, eksen değerleri ve çubuklar.</summary>
    private void Ciz()
    {
        Grafik.Children.Clear();
        double en = Grafik.ActualWidth, boy = Grafik.ActualHeight, sol = 60, alt = 26;
        if (_gunler.Count == 0 || en < 100) return;
        double adim = Yuvarla(Math.Max(1, (double)_gunler.Max(g => g.Net)) / 4), tepe = adim * 4, alan = boy - alt - 8;
        for (int i = 0; i <= 4; i++)
        {
            double y = 8 + alan * (1 - i / 4.0);
            Grafik.Children.Add(new Line { X1 = sol, X2 = en, Y1 = y, Y2 = y, Stroke = Firca("Kenar"), StrokeThickness = 1 });
            Yaz(adim * i >= 1000 ? $"{adim * i / 1000:0.#} bin" : $"{adim * i:0}", 0, y - 9, sol - 8, TextAlignment.Right);
        }
        double hucre = (en - sol) / _gunler.Count, genislik = Math.Min(26, hucre * 0.6);
        for (int i = 0; i < _gunler.Count; i++)
        {
            var g = _gunler[i];
            double h = Math.Max(0, (double)g.Net / tepe * alan), x = sol + hucre * i;
            if (h > 0)
            {
                var cubuk = new Border { Width = genislik, Height = h, Background = Firca("Mavi"), CornerRadius = new CornerRadius(4, 4, 0, 0), IsHitTestVisible = false };
                Canvas.SetLeft(cubuk, x + (hucre - genislik) / 2); Canvas.SetTop(cubuk, 8 + alan - h);
                Grafik.Children.Add(cubuk);
            }
            if (i % 2 == 1 || _gunler.Count <= 7) Yaz($"{g.Gun:d MMM}", x - 10, boy - 19, hucre + 20, TextAlignment.Center);
            // Görünmez, çubuktan geniş alan: ipucu kolay yakalansın
            var alanKutusu = new Rectangle { Width = hucre, Height = alan, Fill = Brushes.Transparent, ToolTip = $"{g.Gun:d MMMM dddd}\n{g.Net:N2} TL · {g.RezervasyonSayisi} rezervasyon" };
            ToolTipService.SetInitialShowDelay(alanKutusu, 80);
            Canvas.SetLeft(alanKutusu, x); Canvas.SetTop(alanKutusu, 8);
            Grafik.Children.Add(alanKutusu);
        }
    }

    private void Yaz(string metin, double x, double y, double genislik, TextAlignment hiza)
    {
        var t = new TextBlock { Text = metin, FontSize = 11, Foreground = Firca("Soluk"), Width = genislik, TextAlignment = hiza };
        Canvas.SetLeft(t, x); Canvas.SetTop(t, y);
        Grafik.Children.Add(t);
    }

    /// <summary>Eksen aralığını 1, 2, 2,5 veya 5'in katına yuvarlar.</summary>
    private static double Yuvarla(double d)
    {
        double us = Math.Pow(10, Math.Floor(Math.Log10(d)));
        return new[] { 1, 2, 2.5, 5, 10 }.First(k => k * us >= d) * us;
    }
}
