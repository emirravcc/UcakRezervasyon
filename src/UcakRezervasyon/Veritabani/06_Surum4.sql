/* =====================================================================
   6) SÜRÜM 4: Seyahatlerim (tamamlanan uçuşlar)
   ===================================================================== */
-- İki nokta arası kuş uçuşu mesafe. Konumu girilmemiş havalimanı için 0 döner (geography::Point boş değer kabul etmez).
CREATE FUNCTION dbo.fn_MesafeKm (@Enlem1 decimal(9,6), @Boylam1 decimal(9,6), @Enlem2 decimal(9,6), @Boylam2 decimal(9,6))
RETURNS float
AS
BEGIN
    IF @Enlem1 IS NULL OR @Boylam1 IS NULL OR @Enlem2 IS NULL OR @Boylam2 IS NULL RETURN 0;
    RETURN geography::Point(@Enlem1, @Boylam1, 4326).STDistance(geography::Point(@Enlem2, @Boylam2, 4326)) / 1000;
END;
GO
ALTER PROCEDURE dbo.sp_ProfilOzeti @KullaniciId int
AS
BEGIN
    SET NOCOUNT ON;
    WITH R AS (
        SELECT r.ToplamTutar, u.KalkisZamani, u.VarisZamani, u.VarisId, v.Sehir,
               dbo.fn_MesafeKm(k.Enlem, k.Boylam, v.Enlem, v.Boylam) AS Km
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
CREATE PROCEDURE dbo.sp_Seyahatler @KullaniciId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT r.RezervasyonId, r.Pnr, u.UcusNo, uc.Model AS UcakModel, k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, v.Kod AS VarisKod, v.Sehir AS VarisSehir,
           u.KalkisZamani, u.VarisZamani, r.ToplamTutar, b.YolcuSayisi, b.Koltuklar,
           CAST(dbo.fn_MesafeKm(k.Enlem, k.Boylam, v.Enlem, v.Boylam) AS int) AS Km
    FROM dbo.Rezervasyonlar r
    JOIN dbo.Ucuslar u       ON u.UcusId = r.UcusId
    JOIN dbo.Ucaklar uc      ON uc.UcakId = u.UcakId
    JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
    JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
    CROSS APPLY (SELECT COUNT(*) AS YolcuSayisi, STRING_AGG(ko.KoltukNo, ', ') WITHIN GROUP (ORDER BY ko.SiraNo, ko.Harf) AS Koltuklar
                 FROM dbo.Biletler bi JOIN dbo.Koltuklar ko ON ko.KoltukId = bi.KoltukId WHERE bi.RezervasyonId = r.RezervasyonId) b
    WHERE r.KullaniciId = @KullaniciId AND r.Durum = 'Onaylandi' AND u.VarisZamani <= SYSDATETIME()
    ORDER BY u.KalkisZamani DESC;
END;
GO
-- Örnek yolcu hesabının geçmişini doldurur. Satışlar 45 günden eski olduğu için panodaki son 30 günü etkilemez.
CREATE PROCEDURE dbo.sp_OrnekSeyahatEkle @KullaniciId int
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    DECLARE @AdSoyad nvarchar(100), @Tc char(11), @Dogum date, @Cinsiyet char(1);
    SELECT @AdSoyad = AdSoyad, @Tc = ISNULL(TcKimlikNo, '10000000146'), @Dogum = ISNULL(DogumTarihi, '1998-04-12'), @Cinsiyet = ISNULL(Cinsiyet, 'K')
    FROM dbo.Kullanicilar WHERE KullaniciId = @KullaniciId;
    IF @AdSoyad IS NULL RETURN;
    DECLARE @Bosluk int = CHARINDEX(N' ', REVERSE(@AdSoyad));
    DECLARE @Soyad nvarchar(50) = CASE WHEN @Bosluk = 0 THEN @AdSoyad ELSE RIGHT(@AdSoyad, @Bosluk - 1) END,
            @Ad nvarchar(50) = CASE WHEN @Bosluk = 0 THEN @AdSoyad ELSE LEFT(@AdSoyad, LEN(@AdSoyad) - @Bosluk) END;

    DECLARE @Plan TABLE (Sira int IDENTITY PRIMARY KEY, GunOnce int, UcusNo varchar(10), KoltukNo varchar(5));
    INSERT @Plan (GunOnce, UcusNo, KoltukNo) VALUES
        (392,'SK803','12A'), (387,'SK804','14F'), (301,'SK401','9A'), (296,'SK402','11A'), (214,'SK701','2A'), (208,'SK702','2F'),
        (133,'SK205','18F'), (129,'SK202','7A'), (54,'SK303','10A'), (47,'SK306','15F');

    DECLARE @i int = 1, @UcusId int, @UcakId int, @KoltukId int, @RezId int, @Pnr char(6), @Metin varchar(6), @h int, @Kalkis datetime2(0), @Satis datetime2(0), @Fiyat decimal(10,2);
    DECLARE @Harfler char(32) = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
    BEGIN TRANSACTION;
    WHILE @i <= (SELECT MAX(Sira) FROM @Plan)
    BEGIN
        SELECT @UcusId = NULL, @Kalkis = NULL, @KoltukId = NULL, @Pnr = NULL;
        SELECT @Kalkis = DATEADD(MINUTE, DATEDIFF(MINUTE, '00:00', t.KalkisSaati), DATEADD(DAY, -p.GunOnce, CAST(CAST(SYSDATETIME() AS date) AS datetime2(0)))), @UcakId = t.UcakId
        FROM @Plan p JOIN dbo.Tarifeler t ON t.UcusNo = p.UcusNo WHERE p.Sira = @i;
        SELECT @KoltukId = k.KoltukId FROM @Plan p JOIN dbo.Koltuklar k ON k.UcakId = @UcakId AND k.KoltukNo = p.KoltukNo WHERE p.Sira = @i;
        IF @Kalkis IS NOT NULL AND @KoltukId IS NOT NULL
        BEGIN
            SELECT @UcusId = u.UcusId FROM dbo.Ucuslar u JOIN @Plan p ON p.UcusNo = u.UcusNo WHERE p.Sira = @i AND u.KalkisZamani = @Kalkis;
            IF @UcusId IS NULL
            BEGIN
                INSERT dbo.Ucuslar (UcusNo, UcakId, KalkisId, VarisId, KalkisZamani, VarisZamani, EkonomiFiyat, BusinessFiyat)
                SELECT t.UcusNo, t.UcakId, t.KalkisId, t.VarisId, @Kalkis, DATEADD(MINUTE, t.SureDk, @Kalkis), t.EkonomiFiyat, t.BusinessFiyat
                FROM dbo.Tarifeler t JOIN @Plan p ON p.UcusNo = t.UcusNo WHERE p.Sira = @i;
                SET @UcusId = SCOPE_IDENTITY();
            END;
            SET @Satis = DATEADD(MINUTE, -(20 + @i % 3 * 6) * 1440 - 137 * @i, @Kalkis);
            SELECT @Fiyat = ROUND(CASE WHEN k.Sinif = 'Business' THEN u.BusinessFiyat ELSE u.EkonomiFiyat END * dbo.fn_TarihCarpani(@Kalkis, @Satis), 0)
            FROM dbo.Ucuslar u JOIN dbo.Koltuklar k ON k.KoltukId = @KoltukId WHERE u.UcusId = @UcusId;
            WHILE @Pnr IS NULL OR EXISTS (SELECT 1 FROM dbo.Rezervasyonlar WHERE Pnr = @Pnr)
            BEGIN
                SELECT @h = 0, @Metin = '';
                WHILE @h < 6 SELECT @Metin = @Metin + SUBSTRING(@Harfler, CAST(CRYPT_GEN_RANDOM(1) AS tinyint) % 32 + 1, 1), @h = @h + 1;
                SET @Pnr = @Metin;
            END;
            INSERT dbo.Rezervasyonlar (Pnr, KullaniciId, UcusId, ToplamTutar, OlusturmaTarihi) VALUES (@Pnr, @KullaniciId, @UcusId, @Fiyat, @Satis);
            SET @RezId = (SELECT RezervasyonId FROM dbo.Rezervasyonlar WHERE Pnr = @Pnr);
            INSERT dbo.Biletler (RezervasyonId, UcusId, KoltukId, YolcuAd, YolcuSoyad, TcKimlikNo, DogumTarihi, Cinsiyet, Fiyat, CheckInZamani)
            VALUES (@RezId, @UcusId, @KoltukId, @Ad, @Soyad, @Tc, @Dogum, @Cinsiyet, @Fiyat, DATEADD(HOUR, -5, @Kalkis));
            INSERT dbo.Odemeler (RezervasyonId, Tur, Tutar, KartSon4, Tarih, TaksitSayisi, VadeFarki) VALUES (@RezId, 'Odeme', @Fiyat, '4242', @Satis, 1, 0);
            UPDATE dbo.IslemLoglari SET Tarih = @Satis WHERE RezervasyonId = @RezId;
            -- Üyelik tarihi ilk satın almadan sonra görünmesin
            UPDATE dbo.Kullanicilar SET KayitTarihi = DATEADD(DAY, -9, @Satis) WHERE KullaniciId = @KullaniciId AND KayitTarihi > @Satis;
        END;
        SET @i += 1;
    END;
    COMMIT;
END;
GO
-- Mevcut kurulumlarda örnek yolcuya bir kez eklenir; yeni kurulumda hesap daha sonra oluştuğu için uygulama çağırır
DECLARE @Ornek int = (SELECT KullaniciId FROM dbo.Kullanicilar WHERE Eposta = 'yolcu@gokyuzu.com');
IF @Ornek IS NOT NULL EXEC dbo.sp_OrnekSeyahatEkle @Ornek;
GO
