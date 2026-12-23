using System.Windows;
using System.Windows.Controls;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class SeyahatlerimSayfasi : Sayfa
{
    private const string TumYillar = "Tüm yıllar";
    private List<SeyahatYili> _yillar = [];

    public SeyahatlerimSayfasi() => InitializeComponent();

    public override async Task YenileAsync()
    {
        _yillar = SeyahatYili.Grupla(await new RezervasyonDeposu().SeyahatlerAsync(Oturum.Aktif.Id));
        bool bos = _yillar.Count == 0;
        BosDurum.Visibility = bos ? Visibility.Visible : Visibility.Collapsed;
        Ozet.Visibility = Yil.Visibility = bos ? Visibility.Collapsed : Visibility.Visible;
        Yil.ItemsSource = new[] { TumYillar }.Concat(_yillar.Select(y => $"{y.Yil}")).ToList();
        Yil.SelectedIndex = 0;   // seçim listeyi de gösterir
    }

    private void Yil_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Yil.SelectedIndex < 0) return;
        var secili = Yil.SelectedIndex == 0 ? _yillar : [_yillar[Yil.SelectedIndex - 1]];
        var hepsi = secili.SelectMany(y => y.Seyahatler).ToList();
        var sure = TimeSpan.FromMinutes(hepsi.Sum(s => s.Sure.TotalMinutes));
        UcusSayisi.Text = $"{hepsi.Count}";
        Mesafe.Text = $"{hepsi.Sum(s => s.Km):N0} km";
        Havada.Text = $"{(int)sure.TotalHours} sa {sure.Minutes} dk";
        Sehirler.Text = $"{hepsi.Select(s => s.VarisKod).Distinct().Count()}";
        Liste.ItemsSource = secili;
    }

    private void Ara_Click(object sender, RoutedEventArgs e) => Ana.Ac(Ekran.UcusAra);
    private void Bilet_Click(object sender, RoutedEventArgs e) => Ana.Git(new BiletSayfasi(Veri<Seyahat>(sender).RezervasyonId));
    private async void Degerlendir_Click(object sender, RoutedEventArgs e)
    {
        var p = new DegerlendirmePenceresi(Veri<Seyahat>(sender)) { Owner = Ana };
        p.ShowDialog();
        if (!p.Kaydedildi) return;
        int yil = Yil.SelectedIndex;
        if (await DeneAsync(YenileAsync, "Teşekkürler, değerlendirmen kaydedildi.")) Yil.SelectedIndex = yil;
    }

    private void Tekrar_Click(object sender, RoutedEventArgs e) { var s = Veri<Seyahat>(sender); Ana.Ac(Ekran.UcusAra, new UcusAraSayfasi(s.KalkisKod, s.VarisKod)); }
}
