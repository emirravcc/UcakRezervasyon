using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using UcakRezervasyon.Belgeler;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public class BiletKarti(Rezervasyon rez, Bilet bilet)
{
    public Rezervasyon Rez => rez;
    public Bilet Bilet => bilet;
    public string Saat => $"{rez.KalkisZamani:HH:mm} – {rez.VarisZamani:HH:mm}";
    public BitmapImage KareKod { get; } = Resim(PdfBelge.KareKod($"{rez.Pnr}|{rez.UcusNo}|{bilet.KoltukNo}|{bilet.Id}"));

    private static BitmapImage Resim(byte[] png)
    {
        var b = new BitmapImage();
        b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = new MemoryStream(png); b.EndInit(); b.Freeze();
        return b;
    }
}

public partial class BiletSayfasi : Sayfa
{
    private readonly RezervasyonDeposu _depo = new();
    private readonly int _id;
    private Rezervasyon? _rez;
    private List<Bilet> _biletler = [];

    public BiletSayfasi(int rezervasyonId) { InitializeComponent(); _id = rezervasyonId; }

    public override async Task YenileAsync()
    {
        _rez = await _depo.GetirAsync(_id) ?? throw new IsKuraliHatasi("Rezervasyon bulunamadı.");
        _biletler = await _depo.BiletlerAsync(_id);
        UlasimDugmesi.Visibility = _rez.TamamlandiMi || _rez.IptalMi ? Visibility.Collapsed : Visibility.Visible;
        if (_rez.TamamlandiMi && !Oturum.Aktif.YoneticiMi) GeriDugmesi.Content = "Seyahatlerime dön";
        Baslik.Text = $"PNR {_rez.Pnr}";
        AltMetin.Text = $"{_rez.DurumMetni}  ·  {_biletler.Count} yolcu  ·  {_rez.ToplamTutar:N2} TL  ·  {_rez.OdemeMetni}";
        YonMetni.Text = _rez.YonMetni;
        YonMetni.Visibility = DigerYon.Visibility = _rez.BagliId is null ? Visibility.Collapsed : Visibility.Visible;
        DigerYon.Content = _rez.DonusMu ? "Gidiş bileti" : "Dönüş bileti";
        Biletler.ItemsSource = _biletler.Select(b => new BiletKarti(_rez, b)).ToList();
    }

    private async void Pdf_Click(object sender, RoutedEventArgs e) { if (_rez != null) await PdfKaydetAsync(new BiletPdf(_rez, _biletler)); }
    private void DigerYon_Click(object sender, RoutedEventArgs e) { if (_rez?.BagliId is { } id) Ana.Git(new BiletSayfasi(id)); }
    private void Ulasim_Click(object sender, RoutedEventArgs e) { if (_rez != null) Ana.Git(new UlasimSayfasi(_rez.VarisKod, _rez.VarisZamani)); }
    private void Geri_Click(object sender, RoutedEventArgs e) => Ana.Ac(Oturum.Aktif.YoneticiMi ? Ekran.Rezervasyonlar : _rez?.TamamlandiMi == true ? Ekran.Seyahatlerim : Ekran.Rezervasyonlarim);
}
