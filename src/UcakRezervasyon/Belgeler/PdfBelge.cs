using System.Globalization;
using System.IO;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using UcakRezervasyon.Modeller;

namespace UcakRezervasyon.Belgeler;

/// <summary>
/// Bütün PDF çıktılarının atası. Sayfa düzeni (üst bilgi, alt bilgi, sayfa numarası) burada sabittir;
/// alt sınıflar yalnızca içeriği yazar (Şablon Metot deseni).
/// </summary>
public abstract class PdfBelge
{
    protected const string Lacivert = "#0B1B3A", Mavi = "#2F6BFF", Gri = "#5B6B8C", Cizgi = "#DCE4F2", Acik = "#F3F6FC";
    protected static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    static PdfBelge() => QuestPDF.Settings.License = LicenseType.Community;

    public abstract string Baslik { get; }
    /// <summary>Kaydederken önerilen dosya adı.</summary>
    public abstract string DosyaAdi { get; }
    protected abstract void Icerik(ColumnDescriptor s);

    public byte[] Olustur() => Document.Create(d => d.Page(p =>
    {
        p.Size(PageSizes.A4);
        p.Margin(36);
        p.DefaultTextStyle(t => t.FontFamily("Segoe UI").FontSize(10).FontColor(Lacivert));
        p.Header().PaddingBottom(14).BorderBottom(1).BorderColor(Cizgi).PaddingBottom(10).Row(r =>
        {
            r.RelativeItem().Column(c =>
            {
                c.Item().Text("GÖKYÜZÜ HAVAYOLLARI").FontSize(9).SemiBold().FontColor(Mavi).LetterSpacing(0.08f);
                c.Item().Text(Baslik).FontSize(19).Bold();
            });
            r.ConstantItem(150).AlignRight().AlignBottom().Text($"{DateTime.Now:dd.MM.yyyy HH:mm}").FontColor(Gri);
        });
        p.Content().Column(c => { c.Spacing(12); Icerik(c); });
        p.Footer().AlignCenter().Text(t => { t.DefaultTextStyle(x => x.FontSize(8).FontColor(Gri)); t.Span("Sayfa "); t.CurrentPageNumber(); t.Span(" / "); t.TotalPages(); });
    })).GeneratePdf();

    public void Kaydet(string yol) => File.WriteAllBytes(yol, Olustur());

    protected static void Tablo(ColumnDescriptor s, (string Ad, float Oran, bool Sag)[] kolonlar, IEnumerable<string[]> satirlar) => s.Item().Table(t =>
    {
        t.ColumnsDefinition(c => { foreach (var k in kolonlar) c.RelativeColumn(k.Oran); });
        t.Header(h =>
        {
            foreach (var k in kolonlar)
            {
                var hucre = h.Cell().Background(Lacivert).PaddingVertical(6).PaddingHorizontal(7);
                (k.Sag ? hucre.AlignRight() : hucre).Text(k.Ad).FontColor(Colors.White).SemiBold().FontSize(9);
            }
        });
        int n = 0;
        foreach (var satir in satirlar)
        {
            var zemin = n++ % 2 == 0 ? "#FFFFFF" : Acik;
            for (int i = 0; i < satir.Length; i++)
            {
                var hucre = t.Cell().Background(zemin).PaddingVertical(5).PaddingHorizontal(7);
                (kolonlar[i].Sag ? hucre.AlignRight() : hucre).Text(satir[i]).FontSize(9);
            }
        }
    });

    protected static void Kutular(ColumnDescriptor s, params (string Etiket, string Deger)[] kutular) => s.Item().Row(r =>
    {
        r.Spacing(10);
        foreach (var (e, d) in kutular)
            r.RelativeItem().Background(Acik).Padding(10).Column(c =>
            {
                c.Item().Text(e).FontSize(8).FontColor(Gri);
                c.Item().Text(d).FontSize(14).Bold();
            });
    });

    public static byte[] KareKod(string icerik)
    {
        using var u = new QRCodeGenerator();
        using var veri = u.CreateQrCode(icerik, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(veri).GetGraphic(8, [11, 27, 58], [255, 255, 255]);
    }
}

/// <summary>Yolcuya verilen elektronik bilet / biniş kartı.</summary>
public sealed class BiletPdf(Rezervasyon rez, IReadOnlyList<Bilet> biletler) : PdfBelge
{
    public override string Baslik => rez.CheckInYapildi ? "Biniş Kartı" : "Elektronik Bilet";
    public override string DosyaAdi => $"Bilet_{rez.Pnr}.pdf";

    protected override void Icerik(ColumnDescriptor s)
    {
        if (rez.IptalMi) s.Item().Background("#FDECEA").Padding(8).Text("Bu rezervasyon iptal edilmiştir; uçuş için geçerli değildir.").FontColor("#B3261E").SemiBold();
        if (rez.YonMetni != "") s.Item().Text($"Gidiş-dönüş bilet  ·  {rez.YonMetni}").FontColor(Mavi).SemiBold();
        foreach (var b in biletler)
            s.Item().ShowEntire().Border(1).BorderColor(Cizgi).Row(r =>
            {
                r.RelativeItem().Padding(16).Column(c =>
                {
                    c.Spacing(8);
                    c.Item().Row(x =>
                    {
                        x.RelativeItem().Column(k => { k.Item().Text(rez.KalkisKod).FontSize(28).Bold(); k.Item().Text(rez.KalkisSehir).FontColor(Gri); });
                        x.RelativeItem().AlignCenter().AlignMiddle().Text(rez.UcusNo).FontSize(12).SemiBold().FontColor(Mavi);
                        x.RelativeItem().AlignRight().Column(k => { k.Item().AlignRight().Text(rez.VarisKod).FontSize(28).Bold(); k.Item().AlignRight().Text(rez.VarisSehir).FontColor(Gri); });
                    });
                    c.Item().LineHorizontal(1).LineColor(Cizgi);
                    void Satir(params (string E, string D)[] a) => c.Item().Row(x =>
                    {
                        foreach (var (e, d) in a) x.RelativeItem().Column(k => { k.Item().Text(e).FontSize(8).FontColor(Gri); k.Item().Text(d).SemiBold(); });
                    });
                    Satir(("YOLCU", b.AdSoyad), ("T.C. KİMLİK", b.MaskeliTc), ("SINIF", b.Sinif.ToString()));
                    Satir(("TARİH", rez.KalkisZamani.ToString("dd MMMM yyyy", Tr)), ("KALKIŞ", rez.KalkisZamani.ToString("HH:mm")), ("VARIŞ", rez.VarisZamani.ToString("HH:mm")));
                    Satir(("BİNİŞ SAATİ", rez.KalkisZamani.AddMinutes(-40).ToString("HH:mm")), ("ÜCRET", $"{b.Fiyat.ToString("N2", Tr)} TL"), ("CHECK-IN", b.CheckInZamani is { } z ? z.ToString("dd.MM HH:mm") : "Yapılmadı"));
                    if (b.Ekler != "") Satir(("EK HİZMETLER", b.Ekler));
                });
                r.ConstantItem(135).Background(Acik).Padding(12).Column(c =>
                {
                    c.Spacing(5);
                    c.Item().AlignCenter().Text(rez.Pnr).FontSize(17).Bold().LetterSpacing(0.08f);
                    c.Item().AlignCenter().Width(92).Image(KareKod($"{rez.Pnr}|{rez.UcusNo}|{b.KoltukNo}|{b.Id}"));
                    c.Item().AlignCenter().Text($"Koltuk {b.KoltukNo}").FontSize(14).Bold().FontColor(Mavi);
                });
            });
        s.Item().Text(t => { t.Span($"Toplam: {rez.ToplamTutar.ToString("N2", Tr)} TL").FontSize(13).Bold(); t.Span($"   {rez.OdemeMetni}").FontColor(Gri); });
        s.Item().Text("Check-in kalkıştan 24 saat önce açılır, 1 saat önce kapanır. İptalde kalkışa 24 saatten fazla varsa %90, 2-24 saat arasında %50 iade yapılır. Kullanılan puanlar iptalde geri döner.").FontSize(8).FontColor(Gri);
    }
}

/// <summary>Bir uçuşun yolcu listesi (kabin ve yer hizmetleri için).</summary>
public sealed class YolcuListesiPdf(Ucus u, IReadOnlyList<Bilet> biletler) : PdfBelge
{
    public override string Baslik => $"Yolcu Listesi – {u.UcusNo}";
    public override string DosyaAdi => $"YolcuListesi_{u.UcusNo}_{u.KalkisZamani:yyyyMMdd}.pdf";

    protected override void Icerik(ColumnDescriptor s)
    {
        s.Item().Text($"{u.KalkisSehir} ({u.KalkisKod}) → {u.VarisSehir} ({u.VarisKod})  ·  {u.KalkisZamani.ToString("dd MMMM yyyy HH:mm", Tr)}  ·  {u.UcakModel} ({u.KuyrukNo})");
        Kutular(s, ("Yolcu", $"{biletler.Count}"), ("Kapasite", $"{u.Kapasite}"), ("Doluluk", $"%{u.DolulukYuzde:F0}"), ("Check-in", $"{biletler.Count(b => b.CheckInZamani != null)}"));
        Tablo(s, [("Koltuk", 1, false), ("Yolcu", 3, false), ("T.C. Kimlik", 2, false), ("Sınıf", 1.4f, false), ("Bagaj ve yemek", 3, false), ("Check-in", 1.3f, false)],
            biletler.Select(b => new[] { b.KoltukNo, b.AdSoyad, b.MaskeliTc, b.Sinif.ToString(), b.Ekler == "" ? "–" : b.Ekler, b.CheckInZamani is null ? "Bekliyor" : "Yapıldı" }));
    }
}

/// <summary>Seçilen tarih aralığının satış ve gelir raporu.</summary>
public sealed class GelirRaporuPdf(DateTime bas, DateTime bitis, IReadOnlyList<GunlukGelir> gunler, IReadOnlyList<HatSatisi> hatlar, IReadOnlyList<EkSatisi> ekler) : PdfBelge
{
    public override string Baslik => "Satış ve Gelir Raporu";
    public override string DosyaAdi => $"GelirRaporu_{bas:yyyyMMdd}_{bitis:yyyyMMdd}.pdf";

    protected override void Icerik(ColumnDescriptor s)
    {
        s.Item().Text($"Dönem: {bas:dd.MM.yyyy} – {bitis:dd.MM.yyyy}");
        Kutular(s, ("Net gelir (iadeler düşülmüş)", $"{gunler.Sum(g => g.Net).ToString("N2", Tr)} TL"),
            ("Rezervasyon", $"{gunler.Sum(g => g.RezervasyonSayisi)}"),
            ("Günlük ortalama", $"{(gunler.Count == 0 ? 0 : gunler.Average(g => g.Net)).ToString("N2", Tr)} TL"));
        s.Item().Text("En çok bilet satılan hatlar").FontSize(12).Bold();
        Tablo(s, [("Hat", 2, false), ("Bilet", 1, true), ("Ciro (TL)", 1.5f, true)], hatlar.Select(h => new[] { h.Rota, $"{h.BiletSayisi}", h.Ciro.ToString("N2", Tr) }));
        if (ekler.Count > 0)
        {
            s.Item().Text("Bagaj ve yemek satışları").FontSize(12).Bold();
            Tablo(s, [("Hizmet", 2, false), ("Adet", 1, true), ("Ciro (TL)", 1.5f, true)], ekler.Select(e => new[] { e.Ad, $"{e.Adet}", e.Ciro.ToString("N2", Tr) }));
        }
        s.Item().Text("Günlük hareketler").FontSize(12).Bold();
        Tablo(s, [("Tarih", 2, false), ("Rezervasyon", 1, true), ("Net gelir (TL)", 1.5f, true)],
            gunler.Select(g => new[] { g.Gun.ToString("dd MMMM yyyy dddd", Tr), $"{g.RezervasyonSayisi}", g.Net.ToString("N2", Tr) }));
    }
}
