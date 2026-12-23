/* =====================================================================
   5) SÜRÜM 3: ayrıntılı kullanıcı profili
   Yaş saklanmaz, doğum tarihinden hesaplanır; böylece hiçbir zaman eskimez.
   ===================================================================== */
ALTER TABLE dbo.Kullanicilar ADD
    DogumTarihi   date          NULL,
    Cinsiyet      char(1)       NULL CONSTRAINT CK_Kullanicilar_Cinsiyet CHECK (Cinsiyet IN ('E','K')),
    TcKimlikNo    char(11)      NULL CONSTRAINT CK_Kullanicilar_Tc CHECK (TcKimlikNo NOT LIKE '%[^0-9]%' AND LEN(TcKimlikNo) = 11),
    Sehir         nvarchar(60)  NULL,
    KoltukTercihi varchar(10)   NULL CONSTRAINT CK_Kullanicilar_Koltuk CHECK (KoltukTercihi IN ('Cam','Koridor')),
    AcilKisi      nvarchar(100) NULL,
    AcilTelefon   varchar(20)   NULL;
GO
-- Bir T.C. kimlik numarası yalnızca bir hesapta bulunabilir
CREATE UNIQUE INDEX UX_Kullanicilar_Tc ON dbo.Kullanicilar (TcKimlikNo) WHERE TcKimlikNo IS NOT NULL;
GO
-- Profil sayfasındaki özet: iptal edilen rezervasyonlar sayılmaz
CREATE PROCEDURE dbo.sp_ProfilOzeti @KullaniciId int
AS
BEGIN
    SET NOCOUNT ON;
    WITH R AS (
        SELECT r.ToplamTutar, u.KalkisZamani, u.VarisZamani, u.VarisId, v.Sehir,
               geography::Point(k.Enlem, k.Boylam, 4326).STDistance(geography::Point(v.Enlem, v.Boylam, 4326)) / 1000 AS Km
        FROM dbo.Rezervasyonlar r
        JOIN dbo.Ucuslar u ON u.UcusId = r.UcusId
        JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
        JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
        WHERE r.KullaniciId = @KullaniciId AND r.Durum = 'Onaylandi'
    )
    SELECT COUNT(CASE WHEN VarisZamani <= SYSDATETIME() THEN 1 END) AS Tamamlanan,
           COUNT(CASE WHEN KalkisZamani > SYSDATETIME() THEN 1 END) AS Yaklasan,
           CAST(ISNULL(SUM(Km), 0) AS int) AS ToplamKm,
           ISNULL(SUM(ToplamTutar), 0) AS Harcama,
           COUNT(DISTINCT VarisId) AS SehirSayisi,
           (SELECT TOP (1) Sehir FROM R GROUP BY Sehir ORDER BY COUNT(*) DESC, Sehir) AS FavoriSehir
    FROM R;
END;
GO
