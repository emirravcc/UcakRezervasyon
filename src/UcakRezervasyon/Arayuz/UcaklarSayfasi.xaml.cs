using System.Windows;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class UcaklarSayfasi : Sayfa
{
    private readonly UcakDeposu _depo = new();

    public UcaklarSayfasi() => InitializeComponent();

    public override async Task YenileAsync() => Liste.ItemsSource = await _depo.ListeleAsync();

    private async void Ekle_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        if (!int.TryParse(Business.Text, out var b) || !int.TryParse(Ekonomi.Text, out var k)) throw new IsKuraliHatasi("Sıra sayılarını rakamla girin.");
        await _depo.EkleAsync(Kuyruk.Text.Trim(), Model.Text.Trim(), b, k);
        Kuyruk.Clear(); Model.Clear();
        await YenileAsync();
    }, "Uçak ve koltuk planı eklendi.");

    private async void Sil_Click(object sender, RoutedEventArgs e)
    {
        if (Liste.SelectedItem is not Ucak u) { Ana.Bildir("Önce listeden bir uçak seçin.", true); return; }
        if (!await Ana.OnayAsync($"{u.KuyrukNo} silinsin mi?", $"{u.Model} ve {u.Kapasite} koltukluk planı kalıcı olarak silinir.", "Uçağı sil")) return;
        await DeneAsync(async () => { await _depo.SilAsync(u.Id); await YenileAsync(); }, "Uçak silindi.");
    }
}
