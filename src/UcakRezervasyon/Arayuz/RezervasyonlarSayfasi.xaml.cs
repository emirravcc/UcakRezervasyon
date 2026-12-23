using System.Windows;
using System.Windows.Input;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class RezervasyonlarSayfasi : Sayfa
{
    private readonly RezervasyonDeposu _depo = new();

    public RezervasyonlarSayfasi() => InitializeComponent();

    public override async Task YenileAsync() => Liste.ItemsSource = await _depo.AraAsync(Arama.Text);

    private Rezervasyon Secili => Liste.SelectedItem as Rezervasyon ?? throw new IsKuraliHatasi("Önce listeden bir rezervasyon seçin.");

    private async void Ara_Click(object sender, RoutedEventArgs e) => await DeneAsync(YenileAsync);
    private void Liste_DoubleClick(object sender, MouseButtonEventArgs e) { if (Liste.SelectedItem is Rezervasyon r) Ana.Git(new BiletSayfasi(r.Id)); }
    private async void Bilet_Click(object sender, RoutedEventArgs e) => await DeneAsync(() => { Ana.Git(new BiletSayfasi(Secili.Id)); return Task.CompletedTask; });

    private async void CheckIn_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        await _depo.CheckInAsync(Secili.Id, Oturum.Aktif.Id, true);
        await YenileAsync();
    }, "Check-in tamamlandı.");

    private async void Iptal_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        var r = Secili;
        if (!r.IptalEdilebilir) throw new IsKuraliHatasi("İptal edilmiş, kalkmış veya check-in yapılmış rezervasyon iptal edilemez.");
        if (!await Ana.OnayAsync($"{r.Pnr} iptal edilsin mi?", RezervasyonlarimSayfasi.IptalMetni(r), "Rezervasyonu iptal et")) return;
        var iade = await _depo.IptalAsync(r.Id, Oturum.Aktif.Id, true);
        Ana.Bildir($"Rezervasyon iptal edildi. İade: {iade:N2} TL");
        await YenileAsync();
    });
}
