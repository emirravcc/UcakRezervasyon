using UcakRezervasyon.Modeller;

namespace UcakRezervasyon.Servisler;

/// <summary>Uçuşların anlık konumunu tarifedeki kalkış ve varış saatlerinden hesaplar.</summary>
public static class UcusTakip
{
    /// <summary>0 = kalkış, 1 = iniş.</summary>
    public static double Ilerleme(Ucus u, DateTime an) =>
        Math.Clamp((an - u.KalkisZamani).TotalSeconds / (u.VarisZamani - u.KalkisZamani).TotalSeconds, 0, 1);

    public static string Durum(Ucus u, DateTime an) =>
        u.Durum == "Iptal" ? "İptal"
        : an >= u.VarisZamani ? "İndi"
        : an >= u.KalkisZamani ? "Havada"
        : u.KalkisZamani - an <= TimeSpan.FromMinutes(40) ? "Biniş"
        : "Planlandı";

    /// <summary>İki havalimanı arasındaki kuş uçuşu mesafe (haversine).</summary>
    public static double MesafeKm(Havalimani a, Havalimani b)
    {
        if (a.Enlem is not { } e1 || a.Boylam is not { } b1 || b.Enlem is not { } e2 || b.Boylam is not { } b2) return 0;
        double r = Math.PI / 180, de = (e2 - e1) * r, db = (b2 - b1) * r;
        double h = Math.Pow(Math.Sin(de / 2), 2) + Math.Cos(e1 * r) * Math.Cos(e2 * r) * Math.Pow(Math.Sin(db / 2), 2);
        return 2 * 6371 * Math.Asin(Math.Sqrt(h));
    }

    // Harita çizimi (Kaynaklar/harita.txt) bu sınırlarla Mercator izdüşümünde hazırlanmıştır
    private const double Bati = -12, Dogu = 50, Kuzey = 63, En = 1000;
    private static double M(double enlem) => Math.Log(Math.Tan(Math.PI / 4 + enlem * Math.PI / 360));

    public static (double X, double Y) HaritaNoktasi(double enlem, double boylam)
    {
        double olcek = En / ((Dogu - Bati) * Math.PI / 180);
        return ((boylam - Bati) * Math.PI / 180 * olcek, (M(Kuzey) - M(enlem)) * olcek);
    }
}
