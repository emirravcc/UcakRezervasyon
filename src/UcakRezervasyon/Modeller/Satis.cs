namespace UcakRezervasyon.Modeller;

/// <summary>Biletle birlikte satılan bagaj veya yemek. Id 0 ise "ek istemiyorum" seçeneğidir.</summary>
public record EkHizmet(int Id, string Tur, string Ad, decimal Fiyat)
{
    public const string Bagaj = "Bagaj", Yemek = "Yemek";
    public override string ToString() => Id == 0 ? Ad : $"{Ad}  ·  {Fiyat:N0} TL";

    /// <summary>Listenin başındaki ücretsiz seçenek, sınıfa göre dahil olanı söyler.</summary>
    public static EkHizmet Dahil(string tur, KoltukSinifi sinif) => new(0, tur, (tur, sinif) switch
    {
        (Bagaj, KoltukSinifi.Business) => "30 kg bagaj dahil",
        (Bagaj, _) => "15 kg bagaj dahil",
        (_, KoltukSinifi.Business) => "Business ikramı dahil",
        _ => "Yemek istemiyorum"
    }, 0);
}

/// <summary>Satışın tek yönü. Tek yön bilette bir, gidiş-dönüşte iki tane olur.</summary>
/// <param name="Ekler">Koltuk ve ek hizmet eşleşmeleri</param>
/// <param name="Tutar">Karttan çekilecek tutar: bilet + ek hizmet - puan</param>
public record SatisYonu(int UcusId, IReadOnlyList<Yolcu> Yolcular, IReadOnlyList<(int KoltukId, int EkHizmetId)> Ekler, decimal Tutar, int Puan);

public static class PuanKurali
{
    /// <summary>1 puan = 1 TL. Bir yöndeki tutarın en fazla yarısı puanla ödenir.</summary>
    public static int EnFazla(decimal tutar) => (int)Math.Floor(tutar * 0.5m);

    /// <summary>Puanı yönlere sırayla dağıtır; hiçbir yön kendi sınırını aşmaz.</summary>
    public static int[] Dagit(int puan, IReadOnlyList<decimal> tutarlar)
    {
        var sonuc = new int[tutarlar.Count];
        for (int i = 0; i < sonuc.Length; i++) { sonuc[i] = Math.Min(puan, EnFazla(tutarlar[i])); puan -= sonuc[i]; }
        return sonuc;
    }
}

/// <summary>Yolcunun tamamladığı uçuşa verdiği puan.</summary>
public class Degerlendirme
{
    public int Puan { get; init; }
    public string Yorum { get; init; } = "";
    public DateTime Tarih { get; init; }
    public string KullaniciAd { get; init; } = "";
    public string UcusNo { get; init; } = "";
    public string Rota { get; init; } = "";
    public string UcakModel { get; init; } = "";
    public string KuyrukNo { get; init; } = "";
    public DateTime KalkisZamani { get; init; }
    public string Yildizlar => YildizMetni(Puan);
    public static string YildizMetni(int puan) => new string('★', puan) + new string('☆', 5 - puan);
}

public record UcakPuani(string Model, double Ortalama, int Adet)
{
    public string Metin => $"★ {Ortalama:0.0}  ({Adet})";
}
