using Microsoft.Data.SqlClient;

namespace UcakRezervasyon.Veri;

/// <summary>
/// Bütün veri erişim sınıflarının atası (soyut ve jenerik).
/// Bağlantı açma/kapama ve parametreleme tek yerdedir; alt sınıf yalnızca satırı nesneye çevirmeyi (Esle) bilir.
/// Değerler her zaman parametre olarak gönderildiği için SQL enjeksiyonuna kapalıdır.
/// </summary>
public abstract class Depo<T>
{
    protected abstract T Esle(SqlDataReader r);

    protected Task<List<T>> ListeleAsync(string sql, params (string Ad, object? Deger)[] p) => Sql.SorguAsync(sql, Esle, p);

    protected async Task<T?> TekAsync(string sql, params (string Ad, object? Deger)[] p) =>
        (await ListeleAsync(sql, p)).FirstOrDefault();
}

/// <summary>ADO.NET üzerinde ince yardımcı katman.</summary>
public static class Sql
{
    public static string BaglantiDizesi { get; set; } = "";

    private static SqlCommand Komut(SqlConnection c, string sql, (string Ad, object? Deger)[] p)
    {
        var k = new SqlCommand(sql, c);
        foreach (var (ad, deger) in p)
            if (deger is SqlParameter hazir) k.Parameters.Add(hazir);
            else k.Parameters.AddWithValue(ad, deger ?? DBNull.Value);
        return k;
    }

    public static async Task<List<T>> SorguAsync<T>(string sql, Func<SqlDataReader, T> esle, params (string Ad, object? Deger)[] p)
    {
        await using var c = new SqlConnection(BaglantiDizesi);
        await c.OpenAsync();
        await using var k = Komut(c, sql, p);
        await using var r = await k.ExecuteReaderAsync();
        var liste = new List<T>();
        while (await r.ReadAsync()) liste.Add(esle(r));
        return liste;
    }

    public static async Task<int> CalistirAsync(string sql, params (string Ad, object? Deger)[] p)
    {
        await using var c = new SqlConnection(BaglantiDizesi);
        await c.OpenAsync();
        await using var k = Komut(c, sql, p);
        return await k.ExecuteNonQueryAsync();
    }

    public static async Task<T> DegerAsync<T>(string sql, params (string Ad, object? Deger)[] p)
    {
        await using var c = new SqlConnection(BaglantiDizesi);
        await c.OpenAsync();
        await using var k = Komut(c, sql, p);
        return (T)(await k.ExecuteScalarAsync())!;
    }

    // Kolon adına göre okuma kısayolları
    public static string Metin(this SqlDataReader r, string ad) => r[ad] as string ?? "";
    public static int Sayi(this SqlDataReader r, string ad) => (int)r[ad];
    public static decimal Para(this SqlDataReader r, string ad) => (decimal)r[ad];
    public static DateTime Tarih(this SqlDataReader r, string ad) => (DateTime)r[ad];
    public static bool Bit(this SqlDataReader r, string ad) => (bool)r[ad];
}
