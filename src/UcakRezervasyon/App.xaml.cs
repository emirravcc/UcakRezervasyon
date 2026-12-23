using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using UcakRezervasyon.Arayuz;
using UcakRezervasyon.Servisler;

namespace UcakRezervasyon;

public partial class App : Application
{
    /// <summary>Ekran görüntüsü aracı pencereleri kendisi açtığı için bunu kapatır.</summary>
    public static bool OtomatikAc { get; set; } = true;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (!OtomatikAc) return;
        KulturAyarla();
        DispatcherUnhandledException += (_, a) =>
        {
            MessageBox.Show(Hata.Mesaj(a.Exception), "Gökyüzü", MessageBoxButton.OK, MessageBoxImage.Error);
            a.Handled = true;
        };
        new GirisPenceresi().Show();
    }

    /// <summary>Tarih ve para biçimleri bilgisayarın dilinden bağımsız olarak Türkçe olur.</summary>
    public static void KulturAyarla()
    {
        var tr = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = tr;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("tr-TR")));
        // Run öğeleri FrameworkElement değildir; tarih biçimleri için ayrıca ayarlanır
        FrameworkContentElement.LanguageProperty.OverrideMetadata(typeof(System.Windows.Documents.Run), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("tr-TR")));
    }
}
