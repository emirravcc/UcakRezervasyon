using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace UcakRezervasyon.Arayuz;

/// <summary>Giriş ekranındaki İstanbul gün batımı çizimi. Tamamı vektördür; yavaşça hareket eder.</summary>
public partial class GirisGorseli : UserControl
{
    public GirisGorseli()
    {
        InitializeComponent();
        var r = new Random(7);
        for (int i = 0; i < 60; i++)
        {
            double b = 1 + r.NextDouble() * 1.8;
            var y = new Ellipse { Width = b, Height = b, Fill = Brushes.White, Opacity = 0.25 + r.NextDouble() * 0.6 };
            Canvas.SetLeft(y, r.Next(600)); Canvas.SetTop(y, r.Next(270));
            Yildizlar.Children.Add(y);
        }
        Loaded += (_, _) =>
        {
            if (!SystemParameters.ClientAreaAnimation) return;   // Windows'ta animasyonu kapatanlara saygı
            Salla(Ucak, Canvas.TopProperty, 196, 184, 3.5);
            Salla(Ucak, Canvas.LeftProperty, 215, 232, 6);
            Salla(Bulut1, Canvas.LeftProperty, 30, 85, 20);
            Salla(Bulut2, Canvas.LeftProperty, 400, 345, 26);
            Salla(Yansima, OpacityProperty, 1, 0.6, 2.4);
        };
    }

    private static void Salla(UIElement e, DependencyProperty ozellik, double bas, double son, double saniye) =>
        e.BeginAnimation(ozellik, new DoubleAnimation(bas, son, TimeSpan.FromSeconds(saniye)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
}
