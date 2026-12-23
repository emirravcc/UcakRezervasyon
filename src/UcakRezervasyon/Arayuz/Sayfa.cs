using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using UcakRezervasyon.Belgeler;
using UcakRezervasyon.Servisler;

namespace UcakRezervasyon.Arayuz;

/// <summary>
/// Bütün ekranların atası. Yükleme, hata yakalama, onay ve bildirim davranışı burada ortaktır;
/// her ekran yalnızca YenileAsync metodunu kendine göre doldurur.
/// </summary>
public abstract class Sayfa : UserControl
{
    private bool _yuklendi;

    protected Sayfa()
    {
        Loaded += async (_, _) =>
        {
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            if (_yuklendi) return;
            _yuklendi = true;
            await DeneAsync(YenileAsync);
        };
    }

    protected AnaPencere Ana => (AnaPencere)Window.GetWindow(this)!;

    /// <summary>Ekranın verisini veritabanından yükler.</summary>
    public virtual Task YenileAsync() => Task.CompletedTask;

    /// <summary>İşlemi çalıştırır; hata olursa kullanıcıya anlaşılır biçimde bildirir.</summary>
    protected async Task<bool> DeneAsync(Func<Task> islem, string? basari = null)
    {
        var pencere = Window.GetWindow(this) as AnaPencere;
        Cursor = Cursors.Wait;
        try
        {
            await islem();
            if (basari != null) pencere?.Bildir(basari);
            return true;
        }
        catch (Exception ex)
        {
            pencere?.Bildir(Hata.Mesaj(ex), true);
            return false;
        }
        finally { Cursor = null; }
    }

    protected async Task PdfKaydetAsync(PdfBelge belge)
    {
        var d = new SaveFileDialog { FileName = belge.DosyaAdi, Filter = "PDF belgesi (*.pdf)|*.pdf", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
        if (d.ShowDialog() != true) return;
        if (await DeneAsync(() => Task.Run(() => belge.Kaydet(d.FileName)), "PDF kaydedildi."))
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d.FileName) { UseShellExecute = true });
    }

    public static Brush Firca(string anahtar) => (Brush)Application.Current.FindResource(anahtar);
    public static T Veri<T>(object sender) => (T)((FrameworkElement)sender).DataContext;
}
