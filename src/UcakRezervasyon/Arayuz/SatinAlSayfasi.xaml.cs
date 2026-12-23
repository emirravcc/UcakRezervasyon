using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

/// <summary>Bir yolcunun ekrandaki form alanları.</summary>
public class YolcuFormu
{
    /// <summary>Her uçuş için bir koltuk (gidiş, varsa dönüş).</summary>
    public required IReadOnlyList<Koltuk> Koltuklar { get; init; }
    public int Sira { get; init; }
    public string Baslik => $"{Sira}. yolcu  ·  Koltuk {string.Join(" / ", Koltuklar.Select(k => k.No))}";
    /// <summary>Profilden doldurma düğmesi yalnızca ilk yolcuda görünür.</summary>
    public Visibility BenimIcin => Sira == 1 ? Visibility.Visible : Visibility.Collapsed;
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";
    public string Tc { get; set; } = "";
    public DateTime? Dogum { get; set; }
    public string[] Cinsiyetler { get; } = ["Kadın", "Erkek"];
    public string? Cinsiyet { get; set; }

    /// <summary>Alanları denetler ve her uçuş için veritabanına gidecek yolcu nesnesini üretir.</summary>
    public List<Yolcu> Dogrula()
    {
        string on = $"{Sira}. yolcu: ";
        if (Ad.Trim().Length < 2 || Soyad.Trim().Length < 2) throw new IsKuraliHatasi(on + "ad ve soyadı girin.");
        if (!Dogrulama.TcGecerliMi(Tc.Trim())) throw new IsKuraliHatasi(on + "T.C. kimlik numarası geçersiz.");
        if (Dogum is not { } d || d >= DateTime.Today || d < DateTime.Today.AddYears(-120)) throw new IsKuraliHatasi(on + "geçerli bir doğum tarihi seçin.");
        if (Cinsiyet is null) throw new IsKuraliHatasi(on + "cinsiyet seçin.");
        return Koltuklar.Select(k => new Yolcu { Ad = Ad, Soyad = Soyad, TcKimlikNo = Tc.Trim(), DogumTarihi = d, Cinsiyet = Cinsiyet == "Kadın" ? 'K' : 'E', Koltuk = k }).ToList();
    }
}

/// <summary>Bir yolcunun bir uçuştaki bagaj ve yemek seçimi. Seçim değişince özet güncellenir.</summary>
public class EkFormu(Action degisti, EkHizmet bagaj, EkHizmet yemek)
{
    private EkHizmet _bagaj = bagaj, _yemek = yemek;
    public required int YonSirasi { get; init; }
    public required int KoltukId { get; init; }
    public required string Yolcu { get; init; }
    public required string KoltukMetni { get; init; }
    public string YonBasligi { get; init; } = "";
    public Visibility BaslikGorunur => YonBasligi == "" ? Visibility.Collapsed : Visibility.Visible;
    public required IReadOnlyList<EkHizmet> Bagajlar { get; init; }
    public required IReadOnlyList<EkHizmet> Yemekler { get; init; }
    public EkHizmet Bagaj { get => _bagaj; set { _bagaj = value; degisti(); } }
    public EkHizmet Yemek { get => _yemek; set { _yemek = value; degisti(); } }
    public decimal Tutar => Bagaj.Fiyat + Yemek.Fiyat;
    public IEnumerable<(int KoltukId, int EkHizmetId)> Secilenler => new[] { Bagaj, Yemek }.Where(e => e.Id > 0).Select(e => (KoltukId, e.Id));
}

/// <summary>Satın alınan uçuşlardan biri ve o uçuşta seçilen koltuklar.</summary>
public class YonSecimi(Ucus ucus, KoltukSinifi sinif, int adet, string etiket)
{
    public Ucus Ucus => ucus;
    public string Etiket => etiket;
    public Visibility EtiketGorunur => etiket == "" ? Visibility.Collapsed : Visibility.Visible;
    public List<Koltuk> Koltuklar { get; } = [];
    public decimal BiletTutari => ucus.FiyatGetir(sinif) * adet;
    public string Zaman => $"{ucus.KalkisZamani:d MMMM dddd, HH:mm} – {ucus.VarisZamani:HH:mm}";
    public string Ucak => $"{ucus.UcusNo} · {ucus.UcakModel} · {sinif}";
    public string KoltukMetni => Koltuklar.Count == 0 ? $"{adet} koltuk seç" : string.Join(", ", Koltuklar.Select(k => k.No));
}

public record OzetKalemi(string Ad, string Deger);

/// <summary>Adım adım satın alma: her uçuş için koltuk, yolcu bilgileri, ek hizmetler, ödeme.</summary>
public partial class SatinAlSayfasi : Sayfa
{
    private enum Tur { Koltuk, Yolcu, Ek, Odeme }
    private record Adim(Tur Tur, string Ad, string Baslik, int Yon = 0);

    private readonly UcusDeposu _ucuslar = new();
    private readonly RezervasyonDeposu _rezervasyonlar = new();
    private readonly List<YonSecimi> _yonler;
    private readonly List<Adim> _adimlar;
    private readonly KoltukSinifi _sinif;
    private readonly int _adet;
    private readonly HashSet<int> _tercihUygulandi = [];
    private List<YolcuFormu> _formlar = [];
    private List<List<Yolcu>> _yolcular = [];   // yolcu → her uçuş için bir kayıt
    private List<EkFormu> _ekler = [];
    private List<EkHizmet>? _hizmetler;
    private List<(int Sayi, decimal Oran)> _oranlar = [];
    private int _sira;
    private List<TaksitSecenegi> _taksitler = [];
    private TaksitSecenegi? _taksit;

    private Adim Simdiki => _adimlar[_sira];
    private int KullanilanPuan => Simdiki.Tur == Tur.Odeme ? (int)Puan.Value : 0;
    /// <summary>Her uçuşun puan düşülmeden önceki tutarı.</summary>
    private decimal[] AraTutarlar => _yonler.Select((y, i) => y.BiletTutari + _ekler.Where(e => e.YonSirasi == i).Sum(e => e.Tutar)).ToArray();

    /// <param name="ucuslar">Tek yönde bir, gidiş-dönüşte iki uçuş</param>
    public SatinAlSayfasi(IReadOnlyList<Ucus> ucuslar, KoltukSinifi sinif, int adet)
    {
        InitializeComponent();
        (_sinif, _adet) = (sinif, adet);
        bool cift = ucuslar.Count > 1;
        _yonler = ucuslar.Select((u, i) => new YonSecimi(u, sinif, adet, !cift ? "" : i == 0 ? "Gidiş" : "Dönüş")).ToList();
        _adimlar = _yonler.Select((y, i) => new Adim(Tur.Koltuk, cift ? $"{y.Etiket} koltuğu" : "Koltuk", cift ? $"{y.Etiket} koltuğunu seç" : "Koltuğunu seç", i)).ToList();
        _adimlar.AddRange([new(Tur.Yolcu, "Yolcular", "Yolcu bilgileri"), new(Tur.Ek, "Ek hizmetler", "Bagaj ve yemek"), new(Tur.Odeme, "Ödeme", "Ödeme")]);
        for (int i = 0; i < _adimlar.Count; i++)
            Adimlar.Children.Add(new Border { Style = (Style)FindResource("Rozet"), Margin = new Thickness(4, 0, 4, 0), Child = new TextBlock { Text = $"{i + 1}  {_adimlar[i].Ad}", FontWeight = FontWeights.SemiBold } });
        AdimGoster(0);
    }

    /// <summary>İçinde bulunulan uçuşun koltuk planını çizer. Hâlâ boş olan seçimler korunur, bu arada satılanlar düşer.</summary>
    public override async Task YenileAsync()
    {
        int yonSirasi = Simdiki.Yon;
        var yon = _yonler[yonSirasi];
        var koltuklar = await _ucuslar.KoltuklarAsync(yon.Ucus.Id);
        KoltukPlani.Children.Clear();
        KoltukPlani.Tag = null;
        yon.Koltuklar.RemoveAll(s => koltuklar.Any(k => k.Id == s.Id && k.DoluMu));
        if (_tercihUygulandi.Add(yonSirasi)) TercihiUygula(yon, koltuklar);
        foreach (var sira in koltuklar.GroupBy(k => k.SiraNo))
        {
            var ilk = sira.First();
            // Kabinler arasında boşluk
            if (sira.Key > 1 && ilk.Sinif == KoltukSinifi.Ekonomi && KoltukPlani.Tag is KoltukSinifi.Business)
                KoltukPlani.Children.Add(new Border { Height = 2, Background = Firca("Kenar"), Margin = new Thickness(0, 12, 0, 12) });
            KoltukPlani.Tag = ilk.Sinif;
            var satir = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            foreach (var k in sira)
            {
                if (k.Harf == 'D')
                    satir.Children.Add(new TextBlock { Text = $"{sira.Key}", Width = 34, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Firca("Soluk"), FontSize = 12 });
                var d = new ToggleButton
                {
                    Style = (Style)FindResource("KoltukDugme"), Content = k.Harf.ToString(), Tag = k,
                    IsEnabled = !k.DoluMu && k.Sinif == _sinif, IsChecked = yon.Koltuklar.Any(s => s.Id == k.Id), ToolTip = $"{k.No} · {k.Sinif}"
                };
                System.Windows.Automation.AutomationProperties.SetName(d, $"Koltuk {k.No}");
                if (k.Sinif == KoltukSinifi.Business) { d.Width = 44; d.Margin = new Thickness(6, 3, 6, 3); }
                d.Click += Koltuk_Click;
                satir.Children.Add(d);
            }
            KoltukPlani.Children.Add(satir);
        }
        KoltukKaydirma.ScrollToTop();
        OzetiYaz();
    }

    private void Koltuk_Click(object sender, RoutedEventArgs e)
    {
        var d = (ToggleButton)sender;
        var k = (Koltuk)d.Tag;
        var secim = _yonler[Simdiki.Yon].Koltuklar;
        if (d.IsChecked == true)
        {
            if (secim.Count == _adet)   // en eski seçim yerini bırakır
            {
                if (KoltukPlani.Children.OfType<StackPanel>().SelectMany(s => s.Children.OfType<ToggleButton>()).FirstOrDefault(x => ((Koltuk)x.Tag).Id == secim[0].Id) is { } eski) eski.IsChecked = false;
                secim.RemoveAt(0);
            }
            secim.Add(k);
        }
        else secim.RemoveAll(x => x.Id == k.Id);
        OzetiYaz();
    }

    /// <summary>Tek kişilik alımda, profildeki cam/koridor tercihine uyan ilk boş koltuğu seçer.</summary>
    private void TercihiUygula(YonSecimi yon, IEnumerable<Koltuk> koltuklar)
    {
        if (_adet != 1 || yon.Koltuklar.Count > 0 || Oturum.Aktif.KoltukTercihi is not { } tercih) return;
        string harfler = tercih == "Cam" ? "AF" : "CD";
        if (koltuklar.FirstOrDefault(k => !k.DoluMu && k.Sinif == _sinif && harfler.Contains(k.Harf)) is { } uygun) yon.Koltuklar.Add(uygun);
    }

    /// <summary>Sağdaki özet: uçuşlar, tutar kalemleri ve toplam.</summary>
    private void OzetiYaz()
    {
        OzetYonler.ItemsSource = _yonler.ToList();
        var kalemler = new List<OzetKalemi>();
        foreach (var y in _yonler) kalemler.Add(new($"{(y.Etiket == "" ? "Bilet" : y.Etiket)}  ·  {_adet} yolcu", $"{y.BiletTutari:N2} TL"));
        if (_ekler.Sum(e => e.Tutar) is > 0 and var ek) kalemler.Add(new("Bagaj ve yemek", $"{ek:N2} TL"));
        if (KullanilanPuan > 0) kalemler.Add(new("Puan indirimi", $"-{KullanilanPuan:N2} TL"));
        if (_taksit is { VadeFarki: > 0 } t) kalemler.Add(new("Vade farkı", $"{t.VadeFarki:N2} TL"));
        OzetKalemler.ItemsSource = kalemler;
        decimal toplam = _taksit?.Toplam ?? AraTutarlar.Sum();
        OzetTutar.Text = $"{toplam:N2} TL";
        OzetTaksit.Text = _taksit is { Sayi: > 1 } ? _taksit.Aylik : "";
        IleriDugmesi.Content = Simdiki.Tur == Tur.Odeme ? $"{toplam:N2} TL öde" : _adimlar[_sira + 1].Tur switch
        {
            Tur.Koltuk => "Dönüş koltuğuna geç", Tur.Yolcu => "Yolcu bilgilerine geç", Tur.Ek => "Bagaj ve yemeğe geç", _ => "Ödemeye geç"
        };
    }

    private void AdimGoster(int sira)
    {
        _sira = sira;
        if (Simdiki.Tur != Tur.Odeme) _taksit = null;
        foreach (var (panel, tur) in new (UIElement, Tur)[] { (KoltukAdimi, Tur.Koltuk), (YolcuAdimi, Tur.Yolcu), (EkAdimi, Tur.Ek), (OdemeAdimi, Tur.Odeme) })
            panel.Visibility = Simdiki.Tur == tur ? Visibility.Visible : Visibility.Collapsed;
        Baslik.Text = Simdiki.Baslik;
        for (int i = 0; i < Adimlar.Children.Count; i++)
        {
            var a = (Border)Adimlar.Children[i];
            a.Background = Firca(i == sira ? "Mavi" : "MaviAcik");
            ((TextBlock)a.Child).Foreground = i == sira ? System.Windows.Media.Brushes.White : Firca("Soluk");
        }
        OzetiYaz();
    }

    private async void Ileri_Click(object sender, RoutedEventArgs e)
    {
        IleriDugmesi.IsEnabled = GeriDugmesi.IsEnabled = false;
        await DeneAsync(IlerleAsync);
        IleriDugmesi.IsEnabled = GeriDugmesi.IsEnabled = true;
    }

    private async Task IlerleAsync()
    {
        switch (Simdiki.Tur)
        {
            case Tur.Koltuk:
                int secilen = _yonler[Simdiki.Yon].Koltuklar.Count;
                if (secilen != _adet) throw new IsKuraliHatasi($"{_adet} koltuk seçmelisin ({secilen} seçildi).");
                if (_adimlar[_sira + 1].Tur == Tur.Koltuk) { AdimGoster(_sira + 1); await YenileAsync(); break; }
                // Geri dönüp koltuk değiştirildiyse yazılmış yolcu bilgileri korunur
                _formlar = Enumerable.Range(0, _adet).Select(i => new YolcuFormu
                {
                    Koltuklar = _yonler.Select(y => y.Koltuklar[i]).ToList(), Sira = i + 1, Ad = Eski(i)?.Ad ?? "", Soyad = Eski(i)?.Soyad ?? "", Tc = Eski(i)?.Tc ?? "", Dogum = Eski(i)?.Dogum, Cinsiyet = Eski(i)?.Cinsiyet
                }).ToList();
                YolcuFormlari.ItemsSource = _formlar;
                AdimGoster(_sira + 1);
                break;
            case Tur.Yolcu:
                _yolcular = _formlar.Select(f => f.Dogrula()).ToList();
                if (_yolcular.Select(y => y[0].TcKimlikNo).Distinct().Count() != _yolcular.Count) throw new IsKuraliHatasi("Aynı T.C. kimlik numarası iki yolcu için kullanılamaz.");
                if (!_yolcular.Any(y => Dogrulama.YasHesapla(y[0].DogumTarihi, _yonler[0].Ucus.KalkisZamani) >= 18)) throw new IsKuraliHatasi("Rezervasyonda en az bir yetişkin yolcu olmalıdır.");
                _hizmetler ??= await _rezervasyonlar.EkHizmetlerAsync();
                EkleriHazirla();
                AdimGoster(_sira + 1);
                break;
            case Tur.Ek:
                if (_oranlar.Count == 0) _oranlar = await _rezervasyonlar.VadeOranlariAsync();
                int puan = await _rezervasyonlar.KullanilabilirPuanAsync(Oturum.Aktif.Id), enFazla = Math.Min(puan, AraTutarlar.Sum(PuanKurali.EnFazla));
                Puan.Value = 0;
                Puan.Maximum = Math.Max(enFazla, 0);
                PuanPaneli.Visibility = enFazla > 0 ? Visibility.Visible : Visibility.Collapsed;
                PuanBilgi.Text = $"{puan:N0} puanın var. Bu alışverişte en fazla {enFazla:N0} puan kullanabilirsin. 1 puan = 1 TL.";
                PuanYaz();
                AdimGoster(_sira + 1);
                TaksitleriYenile();
                break;
            default:
                if (KartHatasi() is { } hata) throw new IsKuraliHatasi(hata);
                var satislar = SatisYonleri();
                string son4 = KartNo.Text.Replace(" ", "")[^4..];
                int id = satislar.Count == 1
                    ? await _rezervasyonlar.OlusturAsync(Oturum.Aktif.Id, satislar[0], son4, _taksit!.Sayi)
                    : (await _rezervasyonlar.GidisDonusAsync(Oturum.Aktif.Id, satislar[0], satislar[1], son4, _taksit!.Sayi)).GidisId;
                Ana.Bildir(satislar.Count == 1 ? "Ödeme alındı, biletin hazır." : "Ödeme alındı, gidiş ve dönüş biletin hazır.");
                Ana.Git(new BiletSayfasi(id));
                break;
        }
    }

    /// <summary>Her uçuş ve yolcu için ek hizmet satırı; geri dönülürse eski seçim korunur.</summary>
    private void EkleriHazirla()
    {
        var eski = _ekler;
        List<EkHizmet> Secenekler(string tur) => [EkHizmet.Dahil(tur, _sinif), .. _hizmetler!.Where(h => h.Tur == tur)];
        List<EkHizmet> bagajlar = Secenekler(EkHizmet.Bagaj), yemekler = Secenekler(EkHizmet.Yemek);
        var yeni = new List<EkFormu>();
        for (int y = 0; y < _yonler.Count; y++)
            for (int i = 0; i < _adet; i++)
            {
                var onceki = eski.ElementAtOrDefault(yeni.Count);
                var koltuk = _yonler[y].Koltuklar[i];
                yeni.Add(new EkFormu(OzetiYaz, onceki?.Bagaj ?? bagajlar[0], onceki?.Yemek ?? yemekler[0])
                {
                    YonSirasi = y, KoltukId = koltuk.Id, Yolcu = _yolcular[i][y].AdSoyad, KoltukMetni = $"Koltuk {koltuk.No}",
                    YonBasligi = i == 0 && _yonler.Count > 1 ? $"{_yonler[y].Etiket}  ·  {_yonler[y].Ucus.Rota}" : "", Bagajlar = bagajlar, Yemekler = yemekler
                });
            }
        EkFormlari.ItemsSource = _ekler = yeni;
    }

    private List<SatisYonu> SatisYonleri()
    {
        var tutarlar = AraTutarlar;
        var puanlar = PuanKurali.Dagit(KullanilanPuan, tutarlar);
        return _yonler.Select((y, i) => new SatisYonu(y.Ucus.Id, _yolcular.Select(p => p[i]).ToList(),
            _ekler.Where(e => e.YonSirasi == i).SelectMany(e => e.Secilenler).ToList(), tutarlar[i] - puanlar[i], puanlar[i])).ToList();
    }

    private void PuanYaz() => PuanSecim.Text = Puan.Value > 0 ? $"{Puan.Value:N0} puan kullanılacak, {Puan.Value:N0} TL indirim" : "Puan kullanılmıyor";
    private void PuanHepsi_Click(object sender, RoutedEventArgs e) => Puan.Value = Puan.Maximum;

    private void Puan_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_taksit is null) return;   // henüz ödeme adımında değiliz
        PuanYaz();
        TaksitleriYenile();
    }

    private void Bilgilerim_Click(object sender, RoutedEventArgs e)
    {
        var f = Veri<YolcuFormu>(sender);
        var k = Oturum.Aktif;
        int bosluk = k.AdSoyad.LastIndexOf(' ');   // son kelime soyadıdır
        (f.Ad, f.Soyad) = bosluk > 0 ? (k.AdSoyad[..bosluk], k.AdSoyad[(bosluk + 1)..]) : (k.AdSoyad, "");
        f.Tc = k.TcKimlikNo ?? f.Tc;
        f.Dogum = k.DogumTarihi ?? f.Dogum;
        f.Cinsiyet = k.Cinsiyet is null ? f.Cinsiyet : k.CinsiyetMetni;
        YolcuFormlari.Items.Refresh();
        if (k.TcKimlikNo is null || k.DogumTarihi is null || k.Cinsiyet is null) Ana.Bildir("Eksik alanları doldur. Profiline eklersen bir dahaki sefere hazır gelir.");
    }

    private YolcuFormu? Eski(int i) => _formlar.ElementAtOrDefault(i);

    private async void Geri_Click(object sender, RoutedEventArgs e)
    {
        if (_sira == 0) { Ana.Ac(Ekran.UcusAra); return; }
        AdimGoster(_sira - 1);
        if (Simdiki.Tur == Tur.Koltuk) await DeneAsync(YenileAsync);
    }

    /// <summary>Kart hatası varsa mesajını, her şey tamamsa null döner.</summary>
    private string? KartHatasi() =>
        KartAd.Text.Trim().Length < 3 ? "Kart üzerindeki ismi girin."
        : !Dogrulama.KartGecerliMi(KartNo.Text) ? "Kart numarası geçersiz."
        : !Dogrulama.SonKullanmaGecerliMi(KartTarih.Text, DateTime.Today) ? "Kartın son kullanma tarihi geçersiz veya geçmiş."
        : KartCvv.Password.Length != 3 || !KartCvv.Password.All(char.IsAsciiDigit) ? "CVV 3 haneli olmalıdır."
        : null;

    private void Kart_Changed(object sender, TextChangedEventArgs e)
    {
        if (KartOnizleme is null || KartCvv is null) return;
        Bicimle(KartNo, 16, 4, ' ');
        Bicimle(KartTarih, 4, 2, '/');
        KartOnizleme.Text = string.Join(' ', KartNo.Text.Replace(" ", "").PadRight(16, '•').Chunk(4).Select(c => new string(c)));
        KartAdOnizleme.Text = KartAd.Text.Length == 0 ? "KART SAHİBİ" : KartAd.Text.ToUpper();
        KartTarihOnizleme.Text = KartTarih.Text.Length == 0 ? "AA/YY" : KartTarih.Text;
        TaksitleriGoster();
    }

    /// <summary>Rakamları gruplar: 4242424242424242 → 4242 4242 4242 4242, 1230 → 12/30</summary>
    private static void Bicimle(TextBox kutu, int enFazla, int grup, char ayrac)
    {
        var bicimli = string.Join(ayrac, new string(kutu.Text.Where(char.IsAsciiDigit).Take(enFazla).ToArray()).Chunk(grup).Select(c => new string(c)));
        if (kutu.Text != bicimli) { kutu.Text = bicimli; kutu.CaretIndex = bicimli.Length; }
    }

    private void Cvv_Changed(object sender, RoutedEventArgs e) => TaksitleriGoster();

    private void DenemeKarti_Click(object sender, RoutedEventArgs e)
    {
        KartAd.Text = Oturum.Aktif.AdSoyad;
        KartNo.Text = "4242424242424242";
        KartTarih.Text = $"12/{DateTime.Today.AddYears(3):yy}";
        KartCvv.Password = "123";
    }

    /// <summary>Tutar değişince (puan) taksitler yeniden hesaplanır, seçili taksit sayısı korunur.</summary>
    private void TaksitleriYenile()
    {
        int sayi = _taksit?.Sayi ?? 1;
        Taksitler.ItemsSource = _taksitler = TaksitSecenegi.Hesapla(_oranlar, SatisYonleri().Select(s => s.Tutar).ToArray());
        _taksit = _taksitler.First(t => t.Sayi == sayi);
        TaksitleriGoster();
        Taksitler.UpdateLayout();
        TaksitSec(_taksit);
    }

    /// <summary>Taksitler yalnızca kart bilgileri geçerliyken seçilebilir.</summary>
    private void TaksitleriGoster()
    {
        if (_taksit is null) return;   // henüz ödeme adımında değiliz
        bool gecerli = KartHatasi() is null, yeniAcildi = gecerli && Taksitler.Visibility != Visibility.Visible;
        Taksitler.Visibility = gecerli ? Visibility.Visible : Visibility.Collapsed;
        TaksitIpucu.Text = gecerli ? "3 taksite kadar vade farkı yok." : "Kart bilgilerini tamamlayınca taksitler açılır.";
        if (yeniAcildi) { Taksitler.UpdateLayout(); TaksitSec(_taksit); }
        else if (!gecerli && _taksit.Sayi > 1) TaksitSec(_taksitler[0]);
    }

    private void TaksitSec(TaksitSecenegi t)
    {
        _taksit = t;
        for (int i = 0; i < Taksitler.Items.Count; i++)
            if (Taksitler.ItemContainerGenerator.ContainerFromIndex(i) is ContentPresenter c && System.Windows.Media.VisualTreeHelper.GetChildrenCount(c) > 0 && System.Windows.Media.VisualTreeHelper.GetChild(c, 0) is RadioButton r)
                r.IsChecked = ReferenceEquals(Taksitler.Items[i], t);
        OzetiYaz();
    }

    private void Taksit_Checked(object sender, RoutedEventArgs e) { var t = Veri<TaksitSecenegi>(sender); if (!ReferenceEquals(t, _taksit)) TaksitSec(t); }
}
