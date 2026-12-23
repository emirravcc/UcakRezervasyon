using System.IO;
using System.Text.Json;

namespace UcakRezervasyon.Servisler;

/// <summary>Sunucu ayarı. Kullanıcının belgeler alanında ayarlar.json olarak saklanır.</summary>
public class Ayarlar
{
    public string Sunucu { get; set; } = "";
    public string Veritabani { get; set; } = "UcakRezervasyonDB";

    public static string Klasor
    {
        get
        {
            var k = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UcakRezervasyon");
            Directory.CreateDirectory(k);
            return k;
        }
    }
    private static string Dosya => Path.Combine(Klasor, "ayarlar.json");

    public static Ayarlar Oku()
    {
        try { return File.Exists(Dosya) ? JsonSerializer.Deserialize<Ayarlar>(File.ReadAllText(Dosya)) ?? new() : new(); }
        catch (Exception ex) when (ex is JsonException or IOException) { return new(); }
    }

    public void Yaz() => File.WriteAllText(Dosya, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
