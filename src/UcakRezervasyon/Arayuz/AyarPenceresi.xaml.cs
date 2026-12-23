using System.Windows;
using UcakRezervasyon.Servisler;

namespace UcakRezervasyon.Arayuz;

public partial class AyarPenceresi : Window
{
    public AyarPenceresi()
    {
        InitializeComponent();
        var a = Ayarlar.Oku();
        Sunucu.Text = a.Sunucu;
        Veritabani.Text = a.Veritabani;
    }

    private void Kaydet_Click(object sender, RoutedEventArgs e)
    {
        new Ayarlar { Sunucu = Sunucu.Text.Trim(), Veritabani = Veritabani.Text.Trim() }.Yaz();
        DialogResult = true;
    }
}
