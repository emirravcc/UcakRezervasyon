using System.Windows;

namespace UcakRezervasyon.Arayuz;

/// <summary>Kişisel verilerin korunması aydınlatma metni. "Okudum" denirse DialogResult true döner.</summary>
public partial class KvkkPenceresi : Window
{
    public KvkkPenceresi() => InitializeComponent();
    private void Okudum_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
