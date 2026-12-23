using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class HavalimanlariSayfasi : Sayfa
{
    private readonly HavalimaniDeposu _depo = new();
    private Havalimani? _secili;

    public HavalimanlariSayfasi() => InitializeComponent();

    public override async Task YenileAsync() { Liste.ItemsSource = await _depo.ListeleAsync(); Doldur(null); }

    private void Doldur(Havalimani? h)
    {
        _secili = h;
        FormBaslik.Text = h is null ? "Yeni havalimanı" : $"{h.Kod} düzenle";
        (Kod.Text, Ad.Text, Sehir.Text, Ulke.Text) = (h?.Kod ?? "", h?.Ad ?? "", h?.Sehir ?? "", h?.Ulke ?? "");
        (Enlem.Text, Boylam.Text) = (h?.Enlem?.ToString("0.#####") ?? "", h?.Boylam?.ToString("0.#####") ?? "");
        SilDugmesi.Visibility = h is null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Boş bırakılabilir; ondalık ayracı nokta veya virgül olabilir.</summary>
    private static double? Konum(string metin) => string.IsNullOrWhiteSpace(metin) ? null
        : double.TryParse(metin.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : throw new IsKuraliHatasi("Enlem ve boylamı sayı olarak girin (örnek: 41,2753).");

    private void Liste_Changed(object sender, SelectionChangedEventArgs e) { if (Liste.SelectedItem is Havalimani h) Doldur(h); }
    private void Yeni_Click(object sender, RoutedEventArgs e) { Liste.SelectedItem = null; Doldur(null); }

    private async void Kaydet_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        // Invariant: Türkçe kültürde "ist" → "İST" olurdu
        await _depo.KaydetAsync(new Havalimani { Id = _secili?.Id ?? 0, Kod = Kod.Text.Trim().ToUpperInvariant(), Ad = Ad.Text.Trim(), Sehir = Sehir.Text.Trim(), Ulke = Ulke.Text.Trim(), Enlem = Konum(Enlem.Text), Boylam = Konum(Boylam.Text) });
        await YenileAsync();
    }, "Havalimanı kaydedildi.");

    private async void Sil_Click(object sender, RoutedEventArgs e)
    {
        if (_secili is not { } h || !await Ana.OnayAsync($"{h.Kod} silinsin mi?", $"{h.Ad} kalıcı olarak silinir.", "Havalimanını sil")) return;
        await DeneAsync(async () => { await _depo.SilAsync(h.Id); await YenileAsync(); }, "Havalimanı silindi.");
    }
}
