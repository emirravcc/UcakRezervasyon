using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public record SeferKutusu(string Saat, Brush Zemin, Brush Yazi);

public class HatKarti(ServisHatti hat, DateTime cikis)
{
    private readonly List<DateTime> _seferler = hat.SonrakiSeferler(cikis, 5);
    public ServisHatti Hat => hat;
    public string Bilgi => $"{hat.IlkSefer:hh\\:mm} – {hat.SonSefer:hh\\:mm} arası, {hat.SiklikDk} dakikada bir · yaklaşık {hat.SureDk} dk";
    public IEnumerable<SeferKutusu> Seferler => _seferler.Select((s, i) => new SeferKutusu($"{s:HH:mm}", Sayfa.Firca(i == 0 ? "Mavi" : "Zemin"), i == 0 ? Brushes.White : Sayfa.Firca("Lacivert")));
    public string Sehirde => $"~{_seferler[0].AddMinutes(hat.SureDk):HH:mm}";
}

public partial class UlasimSayfasi : Sayfa
{
    private readonly string _kod;

    /// <param name="kod">Bilet ekranından gelindiyse varış havalimanı</param>
    /// <param name="inis">Bilet ekranından gelindiyse iniş zamanı</param>
    public UlasimSayfasi(string kod = "IST", DateTime? inis = null)
    {
        InitializeComponent();
        _kod = kod;
        var z = inis ?? DateTime.Now;
        Tarih.SelectedDate = z.Date;
        Saat.Text = $"{z:HH:mm}";
    }

    public override async Task YenileAsync()
    {
        var liste = await new HavalimaniDeposu().ListeleAsync();
        Meydan.ItemsSource = liste;
        Meydan.SelectedItem = liste.FirstOrDefault(h => h.Kod == _kod) ?? liste.FirstOrDefault();   // seçim listeyi de yükler
    }

    private async Task GosterAsync()
    {
        if (Meydan.SelectedItem is not Havalimani h || Tarih.SelectedDate is not { } t) throw new IsKuraliHatasi("Havalimanı ve tarih seçin.");
        if (!TimeSpan.TryParseExact(Saat.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var saat)) throw new IsKuraliHatasi("İniş saatini SS:DD biçiminde girin (örnek: 09:30).");
        var hatlar = await new ServisDeposu().ListeleAsync(h.Id);
        Hatlar.ItemsSource = hatlar.Select(x => new HatKarti(x, t.Date + saat + TimeSpan.FromMinutes(30))).ToList();
        BosMetin.Visibility = hatlar.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Degisti(object sender, SelectionChangedEventArgs e) => await DeneAsync(GosterAsync);
    private async void Goster_Click(object sender, RoutedEventArgs e) => await DeneAsync(GosterAsync);
}
