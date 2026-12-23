using System.Windows.Controls;
using UcakRezervasyon.Modeller;
using UcakRezervasyon.Veri;

namespace UcakRezervasyon.Arayuz;

/// <summary>Yönetici: uçak modellerinin ortalama puanı ve yolcu yorumları.</summary>
public partial class DegerlendirmelerSayfasi : Sayfa
{
    private readonly DegerlendirmeDeposu _depo = new();
    private List<Degerlendirme> _hepsi = [];

    public DegerlendirmelerSayfasi()
    {
        InitializeComponent();
        Suzgec.ItemsSource = new[] { "Bütün puanlar", "5 yıldız", "4 yıldız", "3 yıldız", "2 yıldız", "1 yıldız" };
        Suzgec.SelectedIndex = 0;
    }

    public override async Task YenileAsync()
    {
        _hepsi = await _depo.ListeleAsync();
        var ucaklar = await _depo.UcakPuanlariAsync();
        Ucaklar.ItemsSource = ucaklar;
        int adet = ucaklar.Sum(u => u.Adet);
        Ozet.Text = adet == 0 ? "Henüz değerlendirme yok." : $"{adet} değerlendirme, genel ortalama {ucaklar.Sum(u => u.Ortalama * u.Adet) / adet:0.0}";
        Suz();
    }

    private void Suz() => Liste.ItemsSource = Suzgec.SelectedIndex <= 0 ? _hepsi : _hepsi.Where(d => d.Puan == 6 - Suzgec.SelectedIndex).ToList();
    private void Suzgec_Changed(object sender, SelectionChangedEventArgs e) => Suz();
}
