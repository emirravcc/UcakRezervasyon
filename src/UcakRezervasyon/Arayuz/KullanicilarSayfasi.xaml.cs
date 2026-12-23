using System.Windows;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class KullanicilarSayfasi : Sayfa
{
    private readonly KullaniciDeposu _depo = new();

    public KullanicilarSayfasi() => InitializeComponent();

    public override async Task YenileAsync() => Liste.ItemsSource = await _depo.ListeleAsync(Arama.Text);

    private async void Ara_Click(object sender, RoutedEventArgs e) => await DeneAsync(YenileAsync);

    private async void Durum_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        var k = Liste.SelectedItem as Kullanici ?? throw new IsKuraliHatasi("Önce listeden bir kullanıcı seçin.");
        if (k.Id == Oturum.Aktif.Id) throw new IsKuraliHatasi("Kendi hesabınızı pasif yapamazsınız.");
        await _depo.AktiflikAsync(k.Id, !k.AktifMi);
        await YenileAsync();
        Ana.Bildir($"{k.AdSoyad} {(k.AktifMi ? "pasif" : "aktif")} yapıldı.");
    });
}
