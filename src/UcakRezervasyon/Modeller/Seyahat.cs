using System.Globalization;

namespace UcakRezervasyon.Modeller;

/// <summary>Tamamlanmış bir uçuş.</summary>
public class Seyahat
{
    public int RezervasyonId { get; init; }
    public string Pnr { get; init; } = "";
    public string UcusNo { get; init; } = "";
    public string UcakModel { get; init; } = "";
    public string KalkisKod { get; init; } = "";
    public string KalkisSehir { get; init; } = "";
    public string VarisKod { get; init; } = "";
    public string VarisSehir { get; init; } = "";
    public DateTime KalkisZamani { get; init; }
    public DateTime VarisZamani { get; init; }
    public decimal ToplamTutar { get; init; }
    public int YolcuSayisi { get; init; }
    public string Koltuklar { get; init; } = "";
    public int Km { get; init; }
    /// <summary>Yolcunun verdiği yıldız; değerlendirmediyse boş.</summary>
    public int? Puan { get; init; }
    public string Yorum { get; init; } = "";
    public string PuanMetni => Puan is { } p ? Degerlendirme.YildizMetni(p) + (Yorum == "" ? "" : $"  {Yorum}") : "";
    public string DegerlendirMetni => Puan is null ? "Değerlendir" : "Puanı değiştir";

    public TimeSpan Sure => VarisZamani - KalkisZamani;
    public string Gun => $"{KalkisZamani:dd}";
    public string Ay => KalkisZamani.ToString("MMM", CultureInfo.CurrentCulture).ToUpper(CultureInfo.CurrentCulture);
    public string SureMetni => $"{(int)Sure.TotalHours} sa {Sure.Minutes} dk";
    public string MesafeMetni => Km == 0 ? "" : $"{Km:N0} km";
    public string Zaman => $"{KalkisZamani:HH:mm} – {VarisZamani:HH:mm}  ·  {SureMetni}{(Km == 0 ? "" : $"  ·  {MesafeMetni}")}";
    public string Ayrinti => $"{UcusNo}  ·  {UcakModel}  ·  {(YolcuSayisi == 1 ? "Koltuk" : $"{YolcuSayisi} yolcu, koltuklar")} {Koltuklar}  ·  PNR {Pnr}";
}

/// <summary>Seyahatlerin yıla göre gruplanmış hâli.</summary>
public record SeyahatYili(int Yil, IReadOnlyList<Seyahat> Seyahatler)
{
    public string Ozet => $"{Seyahatler.Count} uçuş  ·  {Seyahatler.Sum(s => s.Km):N0} km";

    public static List<SeyahatYili> Grupla(IEnumerable<Seyahat> liste) =>
        liste.GroupBy(s => s.KalkisZamani.Year).OrderByDescending(g => g.Key)
            .Select(g => new SeyahatYili(g.Key, g.OrderByDescending(s => s.KalkisZamani).ToList())).ToList();
}
