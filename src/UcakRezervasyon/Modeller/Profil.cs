namespace UcakRezervasyon.Modeller;

/// <summary>Üyelik seviyesi, harcanan her 10 TL için kazanılan 1 puana göre belirlenir.</summary>
public record UyelikSeviyesi(string Ad, int EnAzPuan)
{
    private static readonly UyelikSeviyesi[] Hepsi = [new("Klasik", 0), new("Gümüş", 1000), new("Altın", 3000), new("Platin", 7500)];

    public static UyelikSeviyesi Bul(int puan) => Hepsi.Last(s => puan >= s.EnAzPuan);

    /// <summary>Bir üst seviye; en üstteyse null.</summary>
    public UyelikSeviyesi? Sonraki => Hepsi.FirstOrDefault(s => s.EnAzPuan > EnAzPuan);

    /// <summary>Bir sonraki seviyeye ilerleme, 0 ile 1 arası.</summary>
    public double Ilerleme(int puan) => Sonraki is { } s ? (double)(puan - EnAzPuan) / (s.EnAzPuan - EnAzPuan) : 1;
}

public record ProfilOzeti(int Tamamlanan, int Yaklasan, int ToplamKm, decimal Harcama, int SehirSayisi, string FavoriSehir)
{
    public int Puan => (int)(Harcama / 10);
    public UyelikSeviyesi Seviye => UyelikSeviyesi.Bul(Puan);
}
