using System.Windows;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class RezervasyonlarimSayfasi : Sayfa
{
    private readonly RezervasyonDeposu _depo = new();

    public RezervasyonlarimSayfasi() => InitializeComponent();

    public override async Task YenileAsync()
    {
        var liste = (await _depo.KullanicininAsync(Oturum.Aktif.Id)).Where(r => !r.TamamlandiMi).ToList();
        Liste.ItemsSource = liste;
        BosDurum.Visibility = liste.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Ara_Click(object sender, RoutedEventArgs e) => Ana.Ac(Ekran.UcusAra);
    private void Bilet_Click(object sender, RoutedEventArgs e) => Ana.Git(new BiletSayfasi(Veri<Rezervasyon>(sender).Id));

    private async void CheckIn_Click(object sender, RoutedEventArgs e)
    {
        var r = Veri<Rezervasyon>(sender);
        if (await DeneAsync(() => _depo.CheckInAsync(r.Id, Oturum.Aktif.Id, false), "Check-in tamamlandı, biniş kartın hazır.")) Ana.Git(new BiletSayfasi(r.Id));
    }

    private async void Iptal_Click(object sender, RoutedEventArgs e)
    {
        var r = Veri<Rezervasyon>(sender);
        if (!await Ana.OnayAsync($"{r.Pnr} iptal edilsin mi?", IptalMetni(r), "Rezervasyonu iptal et")) return;
        await DeneAsync(async () =>
        {
            var iade = await _depo.IptalAsync(r.Id, Oturum.Aktif.Id, false);
            Ana.Bildir($"Rezervasyon iptal edildi. İade: {iade:N2} TL");
            await YenileAsync();
        });
    }

    public static string IptalMetni(Rezervasyon r) =>
        $"{r.KalkisSehir} → {r.VarisSehir} uçuşundaki {r.YolcuSayisi} yolcunun bileti iptal edilecek. Kalan süreye göre %{r.IadeOrani * 100:F0} iade yapılır: {r.IadeTutari:N2} TL."
        + (r.KullanilanPuan > 0 ? $" Kullanılan {r.KullanilanPuan:N0} puan hesaba geri döner." : "")
        + (r.BagliId is null ? "" : $" Yalnızca {(r.DonusMu ? "dönüş" : "gidiş")} bileti iptal edilir, diğer yön ({r.BagliPnr}) etkilenmez.")
        + " Bu işlem geri alınamaz.";
}
