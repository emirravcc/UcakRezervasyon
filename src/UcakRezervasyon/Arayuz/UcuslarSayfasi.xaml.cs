using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using UcakRezervasyon.Belgeler;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Servisler;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

public partial class UcuslarSayfasi : Sayfa
{
    private readonly UcusDeposu _depo = new();
    private Ucus? _duzenlenen;

    public UcuslarSayfasi()
    {
        InitializeComponent();
        Bas.SelectedDate = DateTime.Today;
        Son.SelectedDate = DateTime.Today.AddDays(6);
    }

    public override async Task YenileAsync()
    {
        Ucak.ItemsSource = await new UcakDeposu().ListeleAsync();
        Kalkis.ItemsSource = Varis.ItemsSource = await new HavalimaniDeposu().ListeleAsync();
        FormuDoldur(null);
        await ListeleAsync();
    }

    private async Task ListeleAsync()
    {
        if (Bas.SelectedDate is not { } b || Son.SelectedDate is not { } s || s < b) throw new IsKuraliHatasi("Geçerli bir tarih aralığı seçin.");
        Liste.ItemsSource = await _depo.ListeleAsync(b, s, Arama.Text);
    }

    private void FormuDoldur(Ucus? u)
    {
        _duzenlenen = u;
        FormBaslik.Text = u is null ? "Yeni uçuş" : $"{u.UcusNo} düzenle";
        KaydetDugmesi.Content = u is null ? "Uçuşu ekle" : "Değişiklikleri kaydet";
        IptalDugmesi.Visibility = u is { Durum: "Planlandi" } && u.KalkisZamani > DateTime.Now ? Visibility.Visible : Visibility.Collapsed;
        UcusNo.Text = u?.UcusNo ?? "";
        Ucak.SelectedItem = ((List<Ucak>)Ucak.ItemsSource).FirstOrDefault(x => x.Id == u?.UcakId);
        var h = (List<Havalimani>)Kalkis.ItemsSource;
        Kalkis.SelectedItem = h.FirstOrDefault(x => x.Id == u?.KalkisId);
        Varis.SelectedItem = h.FirstOrDefault(x => x.Id == u?.VarisId);
        Tarih.SelectedDate = u?.KalkisZamani.Date ?? DateTime.Today.AddDays(1);
        Saat.Text = u?.KalkisZamani.ToString("HH:mm") ?? "";
        Sure.Text = u is null ? "" : $"{(int)(u.VarisZamani - u.KalkisZamani).TotalMinutes}";
        Ekonomi.Text = u?.EkonomiFiyat.ToString("0.##") ?? "";
        Business.Text = u?.BusinessFiyat.ToString("0.##") ?? "";
    }

    private void Liste_Changed(object sender, SelectionChangedEventArgs e) { if (Liste.SelectedItem is Ucus u) FormuDoldur(u); }
    private void Yeni_Click(object sender, RoutedEventArgs e) { Liste.SelectedItem = null; FormuDoldur(null); }
    private async void Listele_Click(object sender, RoutedEventArgs e) => await DeneAsync(ListeleAsync);

    private async void Kaydet_Click(object sender, RoutedEventArgs e) => await DeneAsync(async () =>
    {
        if (Ucak.SelectedItem is not Ucak ucak || Kalkis.SelectedItem is not Havalimani k || Varis.SelectedItem is not Havalimani v || Tarih.SelectedDate is not { } t)
            throw new IsKuraliHatasi("Uçak, güzergâh ve tarih seçin.");
        if (!TimeSpan.TryParseExact(Saat.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out var saat)) throw new IsKuraliHatasi("Kalkış saatini SS:DD biçiminde girin (örnek: 09:30).");
        if (!int.TryParse(Sure.Text, out var sure) || sure is < 20 or > 1200) throw new IsKuraliHatasi("Uçuş süresi 20 ile 1200 dakika arasında olmalıdır.");
        if (!decimal.TryParse(Ekonomi.Text, out var eko) || !decimal.TryParse(Business.Text, out var bus) || eko > 1_000_000 || bus > 1_000_000) throw new IsKuraliHatasi("Fiyatları sayı olarak girin.");
        var kalkis = t.Date + saat;
        await _depo.KaydetAsync(_duzenlenen?.Id ?? 0, UcusNo.Text.Trim(), ucak.Id, k.Id, v.Id, kalkis, kalkis.AddMinutes(sure), eko, bus);
        FormuDoldur(null);
        await ListeleAsync();
    }, "Uçuş kaydedildi.");

    private async void Iptal_Click(object sender, RoutedEventArgs e)
    {
        if (_duzenlenen is not { } u) return;
        if (!await Ana.OnayAsync($"{u.UcusNo} uçuşu iptal edilsin mi?", $"{u.KalkisZamani:d MMMM HH:mm} seferindeki {u.Dolu} yolcunun bileti iptal edilir ve ücretin tamamı iade edilir. Bu işlem geri alınamaz.", "Uçuşu iptal et")) return;
        await DeneAsync(async () => { await _depo.IptalAsync(u.Id); FormuDoldur(null); await ListeleAsync(); }, "Uçuş iptal edildi, iadeler oluşturuldu.");
    }

    private async void Pdf_Click(object sender, RoutedEventArgs e)
    {
        if (Liste.SelectedItem is not Ucus u) { Ana.Bildir("Önce listeden bir uçuş seçin.", true); return; }
        List<Bilet> b = [];
        if (await DeneAsync(async () => b = await new RezervasyonDeposu().UcusunBiletleriAsync(u.Id))) await PdfKaydetAsync(new YolcuListesiPdf(u, b));
    }
}
