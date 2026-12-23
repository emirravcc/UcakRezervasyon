using System.Windows;
using UcakRezervasyon.Belgeler;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class RaporlarSayfasi : Sayfa
{
    private readonly RaporDeposu _depo = new();
    private GelirRaporuPdf? _belge;

    public RaporlarSayfasi()
    {
        InitializeComponent();
        Bas.SelectedDate = DateTime.Today.AddDays(-13);
        Son.SelectedDate = DateTime.Today;
    }

    public override async Task YenileAsync()
    {
        if (Bas.SelectedDate is not { } b || Son.SelectedDate is not { } s || s < b || (s - b).TotalDays > 366) throw new IsKuraliHatasi("En fazla bir yıllık geçerli bir tarih aralığı seçin.");
        List<GunlukGelir> gunler = await _depo.GunlukGelirAsync(b, s);
        List<HatSatisi> hatlar = await _depo.HatlarAsync(b, s, 10);
        List<EkSatisi> ekler = await _depo.EkSatislarAsync(b, s);
        (Gunler.ItemsSource, Hatlar.ItemsSource, Ekler.ItemsSource) = (gunler, hatlar, ekler);
        Ozet.Text = $"Net {gunler.Sum(g => g.Net):N2} TL  ·  {gunler.Sum(g => g.RezervasyonSayisi)} rezervasyon";
        _belge = new GelirRaporuPdf(b, s, gunler, hatlar, ekler);
    }

    private async void Hazirla_Click(object sender, RoutedEventArgs e) => await DeneAsync(YenileAsync);
    private async void Pdf_Click(object sender, RoutedEventArgs e) { if (await DeneAsync(YenileAsync) && _belge != null) await PdfKaydetAsync(_belge); }
}
