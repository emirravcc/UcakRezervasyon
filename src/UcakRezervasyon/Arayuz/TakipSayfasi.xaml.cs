using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;
using Path = System.Windows.Shapes.Path;

namespace UcakRezervasyon.Arayuz;

/// <summary>Listedeki bir uçuşun saniyede bir güncellenen durumu.</summary>
public class TakipSatiri(Ucus ucus) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public Ucus Ucus => ucus;
    public string Durum { get; private set; } = "";
    public double Ilerleme { get; private set; }
    public string Saatler => $"{ucus.KalkisZamani:HH:mm} – {ucus.VarisZamani:HH:mm}  ·  {ucus.UcakModel}";
    public Brush Renk => Sayfa.Firca(Durum switch { "Havada" => "Mavi", "Biniş" => "Turuncu", "İndi" => "Yesil", _ => "Soluk" });

    public void Guncelle(DateTime an)
    {
        Ilerleme = UcusTakip.Ilerleme(ucus, an);
        Durum = UcusTakip.Durum(ucus, an);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));   // null: bütün özellikler
    }
}

public partial class TakipSayfasi : Sayfa
{
    private readonly DispatcherTimer _saniye = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly UcusDeposu _depo = new();
    private readonly Dictionary<int, Path> _ucakSekilleri = [];
    private Dictionary<int, Havalimani> _meydan = [];
    private List<TakipSatiri> _satirlar = [];
    private DateTime _sonYukleme;
    private bool _yukleniyor;

    public TakipSayfasi()
    {
        InitializeComponent();
        UlkeleriCiz();
        _saniye.Tick += async (_, _) =>
        {
            Tazele();
            if (DateTime.Now - _sonYukleme < TimeSpan.FromMinutes(1) || _yukleniyor) return;
            _yukleniyor = true;
            await DeneAsync(YenileAsync);
            _yukleniyor = false;
        };
        Loaded += (_, _) => _saniye.Start();
        Unloaded += (_, _) => _saniye.Stop();
    }

    public override async Task YenileAsync()
    {
        _sonYukleme = DateTime.Now;
        var an = DateTime.Now;
        var seciliId = (Liste.SelectedItem as TakipSatiri)?.Ucus.Id;
        _meydan = (await new HavalimaniDeposu().ListeleAsync()).ToDictionary(h => h.Id);
        var hepsi = (await _depo.ListeleAsync(an.Date.AddDays(-1), an.Date.AddDays(1), "")).Where(u => u.Durum == "Planlandi").ToList();
        // Önce havadakiler, sonra kalkacak ilk 12 sefer, en sonda son iki saatte inenler
        _satirlar = hepsi.Where(u => u.KalkisZamani <= an && u.VarisZamani > an)
            .Concat(hepsi.Where(u => u.KalkisZamani > an).Take(12))
            .Concat(hepsi.Where(u => u.VarisZamani <= an && u.VarisZamani > an.AddHours(-2)).OrderByDescending(u => u.VarisZamani))
            .Select(u => new TakipSatiri(u)).ToList();
        MeydanlariCiz();
        Rotalar.Children.Clear(); Ucaklar.Children.Clear(); _ucakSekilleri.Clear();
        Tazele();
        Liste.ItemsSource = _satirlar;
        Liste.SelectedItem = _satirlar.FirstOrDefault(s => s.Ucus.Id == seciliId) ?? _satirlar.FirstOrDefault();
    }

    /// <summary>Saniyede bir: saat, durumlar ve uçakların haritadaki yeri.</summary>
    private void Tazele()
    {
        var an = DateTime.Now;
        SaatMetni.Text = $"{an:HH:mm:ss}";
        foreach (var s in _satirlar)
        {
            s.Guncelle(an);
            UcagiYerlestir(s);
        }
        int havada = _satirlar.Count(s => s.Durum == "Havada");
        AltMetin.Text = havada > 0 ? $"Şu anda {havada} uçak havada. Bilgilerini görmek için uçağa tıkla."
            : "Şu anda havada uçak yok. Sıradaki kalkışları listeden görebilirsin.";
        DetayYaz();
    }

    private (Point A, Point K, Point B)? Rota(Ucus u)
    {
        if (!_meydan.TryGetValue(u.KalkisId, out var k) || !_meydan.TryGetValue(u.VarisId, out var v) || k.Enlem is null || v.Enlem is null) return null;
        var (ax, ay) = UcusTakip.HaritaNoktasi(k.Enlem.Value, k.Boylam!.Value);
        var (bx, by) = UcusTakip.HaritaNoktasi(v.Enlem.Value, v.Boylam!.Value);
        // Gidiş ve dönüş üst üste binmesin diye rota hafif kavislidir
        double dx = bx - ax, dy = by - ay;
        return (new Point(ax, ay), new Point((ax + bx) / 2 + dy * 0.18, (ay + by) / 2 - dx * 0.18), new Point(bx, by));
    }

    private void UcagiYerlestir(TakipSatiri s)
    {
        bool havada = s.Durum == "Havada";
        if (!_ucakSekilleri.TryGetValue(s.Ucus.Id, out var sekil))
        {
            if (!havada || Rota(s.Ucus) is not { } r0) return;
            var yol = new Path { Data = new PathGeometry([new PathFigure(r0.A, [new QuadraticBezierSegment(r0.K, r0.B, true)], false)]), Stroke = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), StrokeThickness = 1.2, StrokeDashArray = [4, 3], Tag = s.Ucus.Id };
            Rotalar.Children.Add(yol);
            sekil = new Path { Data = (Geometry)FindResource("UcakSekli"), Width = 26, Height = 26, Stretch = Stretch.Uniform, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(0.5, 0.5), ToolTip = $"{s.Ucus.UcusNo}  {s.Ucus.Rota}" };
            sekil.MouseLeftButtonDown += (_, _) => { Liste.SelectedItem = _satirlar.FirstOrDefault(x => x.Ucus.Id == s.Ucus.Id); Liste.ScrollIntoView(Liste.SelectedItem); };
            Ucaklar.Children.Add(sekil);
            _ucakSekilleri[s.Ucus.Id] = sekil;
        }
        var cizgi = Rotalar.Children.OfType<Path>().First(p => (int)p.Tag == s.Ucus.Id);
        sekil.Visibility = cizgi.Visibility = havada ? Visibility.Visible : Visibility.Collapsed;
        if (!havada || Rota(s.Ucus) is not { } r) return;
        double t = s.Ilerleme, q = 1 - t;
        double x = q * q * r.A.X + 2 * q * t * r.K.X + t * t * r.B.X, y = q * q * r.A.Y + 2 * q * t * r.K.Y + t * t * r.B.Y;
        double yonX = q * (r.K.X - r.A.X) + t * (r.B.X - r.K.X), yonY = q * (r.K.Y - r.A.Y) + t * (r.B.Y - r.K.Y);
        bool secili = Liste.SelectedItem is TakipSatiri l && l.Ucus.Id == s.Ucus.Id;
        Canvas.SetLeft(sekil, x - 13); Canvas.SetTop(sekil, y - 13);
        sekil.RenderTransform = new RotateTransform(Math.Atan2(yonY, yonX) * 180 / Math.PI + 90);
        sekil.Fill = secili ? new SolidColorBrush(Color.FromRgb(255, 176, 32)) : Brushes.White;
        cizgi.Stroke = secili ? new SolidColorBrush(Color.FromRgb(255, 176, 32)) : new SolidColorBrush(Color.FromArgb(110, 255, 255, 255));
        Panel.SetZIndex(sekil, secili ? 1 : 0);
    }

    private void DetayYaz()
    {
        if (Liste.SelectedItem is not TakipSatiri s) { Detay.Visibility = Visibility.Collapsed; return; }
        Detay.Visibility = Visibility.Visible;
        var u = s.Ucus;
        var an = DateTime.Now;
        double km = _meydan.TryGetValue(u.KalkisId, out var a) && _meydan.TryGetValue(u.VarisId, out var b) ? UcusTakip.MesafeKm(a, b) : 0;
        DetayBaslik.Text = $"{u.UcusNo}  ·  {u.Rota}";
        DetayDurum.Text = s.Durum;
        DetayRota.Text = $"{u.KalkisSehir} {u.KalkisZamani:HH:mm} → {u.VarisSehir} {u.VarisZamani:HH:mm}  ·  {u.KuyrukNo}";
        DetayCubuk.Value = s.Ilerleme;
        var kalan = u.VarisZamani - (an < u.KalkisZamani ? u.KalkisZamani : an);
        DetaySure.Text = kalan <= TimeSpan.Zero ? "İndi" : $"{(int)kalan.TotalHours} sa {kalan.Minutes} dk";
        DetayMesafe.Text = km == 0 ? "–" : $"{km * (1 - s.Ilerleme):N0} km";
        DetayHiz.Text = km == 0 ? "–" : $"{km / (u.VarisZamani - u.KalkisZamani).TotalHours:N0} km/sa";
    }

    private void Liste_Changed(object sender, SelectionChangedEventArgs e) { if (IsLoaded) Tazele(); }

    private void UlkeleriCiz()
    {
        using var oku = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("harita.txt")!);
        while (oku.ReadLine() is { } satir)
        {
            int i = satir.IndexOf('|');
            var g = Geometry.Parse("F1 " + satir[(i + 1)..]); g.Freeze();
            bool turkiye = satir[..i] == "Turkey";
            Ulkeler.Children.Add(new Path { Data = g, Fill = new SolidColorBrush(turkiye ? Color.FromRgb(48, 86, 166) : Color.FromRgb(30, 54, 104)), Stroke = new SolidColorBrush(Color.FromRgb(70, 98, 156)), StrokeThickness = 0.6 });
        }
    }

    private void MeydanlariCiz()
    {
        Meydanlar.Children.Clear();
        foreach (var h in _meydan.Values.Where(h => h.Enlem != null))
        {
            var (x, y) = UcusTakip.HaritaNoktasi(h.Enlem!.Value, h.Boylam!.Value);
            var nokta = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(120, 200, 255)), ToolTip = h.Ad };
            Canvas.SetLeft(nokta, x - 3); Canvas.SetTop(nokta, y - 3);
            Meydanlar.Children.Add(nokta);
            var ad = new TextBlock { Text = h.Kod, FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Color.FromRgb(205, 222, 255)) };
            // İstanbul'un iki havalimanı çok yakın: birinin etiketi üstte, ötekininki altta
            Canvas.SetLeft(ad, x + (h.Kod == "IST" ? -24 : 5)); Canvas.SetTop(ad, y + (h.Kod == "IST" ? -16 : 1));
            Meydanlar.Children.Add(ad);
        }
    }

    /// <summary>Haritayı, Londra'dan Van'a bütün uçuş ağı görünecek biçimde pencereye sığdırır.</summary>
    private void Harita_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        double en = e.NewSize.Width, boy = e.NewSize.Height;
        HaritaCercevesi.Clip = new RectangleGeometry(new Rect(0, 0, en, boy), 14, 14);
        var (sol, ust) = UcusTakip.HaritaNoktasi(55, -3);
        var (sag, alt) = UcusTakip.HaritaNoktasi(33, 46);
        double olcek = Math.Min(en / (sag - sol), boy / (alt - ust));
        Harita.RenderTransform = new MatrixTransform(olcek, 0, 0, olcek, en / 2 - olcek * (sol + sag) / 2, boy / 2 - olcek * (ust + alt) / 2);
    }
}
