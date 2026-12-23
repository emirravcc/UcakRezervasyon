/* =====================================================================
   2) TÜR, FONKSİYON, GÖRÜNÜM, SAKLI YORDAM VE TETİKLEYİCİLER
   ===================================================================== */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
-- Bir rezervasyondaki tüm yolcuları tek parametrede taşıyan tablo tipi
CREATE TYPE dbo.YolcuListesi AS TABLE (
    KoltukId    int          NOT NULL PRIMARY KEY,
    Ad          nvarchar(50) NOT NULL,
    Soyad       nvarchar(50) NOT NULL,
    TcKimlikNo  char(11)     NOT NULL,
    DogumTarihi date         NOT NULL,
    Cinsiyet    char(1)      NOT NULL
);
GO
-- İptal iadesi: 24 saatten fazla %90, 2-24 saat arası %50, 2 saatten az %0
CREATE FUNCTION dbo.fn_IadeOrani (@KalkisZamani datetime2(0), @Simdi datetime2(0))
RETURNS decimal(4,2)
AS
BEGIN
    DECLARE @Dakika int = DATEDIFF(MINUTE, @Simdi, @KalkisZamani);
    RETURN CASE WHEN @Dakika >= 1440 THEN 0.90
                WHEN @Dakika >= 120  THEN 0.50
                ELSE 0.00 END;
END;
GO
-- Doluluk arttıkça fiyat artar: %50 -> x1,15   %80 -> x1,30
CREATE FUNCTION dbo.fn_FiyatCarpani (@Dolu int, @Kapasite int)
RETURNS decimal(4,2)
AS
BEGIN
    RETURN CASE WHEN @Kapasite = 0 THEN 1.00
                WHEN @Dolu * 100 >= @Kapasite * 80 THEN 1.30
                WHEN @Dolu * 100 >= @Kapasite * 50 THEN 1.15
                ELSE 1.00 END;
END;
GO
CREATE VIEW dbo.vw_UcusListesi
AS
SELECT  u.UcusId, u.UcusNo, u.UcakId, uc.Model AS UcakModel, uc.KuyrukNo,
        u.KalkisId, k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, k.Ad AS KalkisAd,
        u.VarisId,  v.Kod AS VarisKod,  v.Sehir AS VarisSehir,  v.Ad AS VarisAd,
        u.KalkisZamani, u.VarisZamani, u.EkonomiFiyat, u.BusinessFiyat, u.Durum,
        kap.EkonomiKapasite, kap.BusinessKapasite, dol.EkonomiDolu, dol.BusinessDolu,
        CAST(ROUND(u.EkonomiFiyat  * dbo.fn_FiyatCarpani(dol.EkonomiDolu,  kap.EkonomiKapasite),  0) AS decimal(10,2)) AS GuncelEkonomi,
        CAST(ROUND(u.BusinessFiyat * dbo.fn_FiyatCarpani(dol.BusinessDolu, kap.BusinessKapasite), 0) AS decimal(10,2)) AS GuncelBusiness
FROM dbo.Ucuslar u
JOIN dbo.Ucaklar uc      ON uc.UcakId = u.UcakId
JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
CROSS APPLY (SELECT uc.EkonomiSira * 6 AS EkonomiKapasite, uc.BusinessSira * 4 AS BusinessKapasite) kap
OUTER APPLY (SELECT ISNULL(SUM(CASE WHEN ko.Sinif = 'Ekonomi'  THEN 1 ELSE 0 END), 0) AS EkonomiDolu,
                    ISNULL(SUM(CASE WHEN ko.Sinif = 'Business' THEN 1 ELSE 0 END), 0) AS BusinessDolu
             FROM dbo.Biletler b JOIN dbo.Koltuklar ko ON ko.KoltukId = b.KoltukId
             WHERE b.UcusId = u.UcusId AND b.AktifMi = 1) dol;
GO
CREATE VIEW dbo.vw_RezervasyonListesi
AS
SELECT  r.RezervasyonId, r.Pnr, r.KullaniciId, ku.AdSoyad AS KullaniciAd, r.UcusId, u.UcusNo,
        k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, v.Kod AS VarisKod, v.Sehir AS VarisSehir,
        u.KalkisZamani, u.VarisZamani, r.ToplamTutar, r.Durum, r.OlusturmaTarihi,
        b.YolcuSayisi, b.CheckInSayisi,
        dbo.fn_IadeOrani(u.KalkisZamani, SYSDATETIME()) AS IadeOrani
FROM dbo.Rezervasyonlar r
JOIN dbo.Kullanicilar ku ON ku.KullaniciId = r.KullaniciId
JOIN dbo.Ucuslar u       ON u.UcusId = r.UcusId
JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
CROSS APPLY (SELECT COUNT(*) AS YolcuSayisi, COUNT(CheckInZamani) AS CheckInSayisi
             FROM dbo.Biletler WHERE RezervasyonId = r.RezervasyonId) b;
GO
-- Uçağı ve koltuk planını birlikte oluşturur
CREATE PROCEDURE dbo.sp_UcakEkle
    @KuyrukNo varchar(10), @Model nvarchar(60), @BusinessSira int, @EkonomiSira int
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRANSACTION;
    INSERT dbo.Ucaklar (KuyrukNo, Model, BusinessSira, EkonomiSira)
    VALUES (@KuyrukNo, @Model, @BusinessSira, @EkonomiSira);
    DECLARE @UcakId int = SCOPE_IDENTITY();

    WITH Siralar AS (
        SELECT 1 AS SiraNo
        UNION ALL
        SELECT SiraNo + 1 FROM Siralar WHERE SiraNo < @BusinessSira + @EkonomiSira
    )
    INSERT dbo.Koltuklar (UcakId, SiraNo, Harf, Sinif)
    SELECT @UcakId, s.SiraNo, h.Harf, CASE WHEN s.SiraNo <= @BusinessSira THEN 'Business' ELSE 'Ekonomi' END
    FROM Siralar s
    CROSS JOIN (VALUES ('A'),('B'),('C'),('D'),('E'),('F')) h(Harf)
    WHERE s.SiraNo > @BusinessSira OR h.Harf IN ('A','C','D','F');   -- business'ta orta koltuk yok
    COMMIT;
END;
GO
CREATE PROCEDURE dbo.sp_UcusAra
    @KalkisId int, @VarisId int, @Tarih date, @YolcuSayisi int, @Sinif varchar(10)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT * FROM dbo.vw_UcusListesi
    WHERE KalkisId = @KalkisId AND VarisId = @VarisId
      AND KalkisZamani >= CAST(@Tarih AS datetime2(0))
      AND KalkisZamani <  DATEADD(DAY, 1, CAST(@Tarih AS datetime2(0)))
      AND KalkisZamani >  SYSDATETIME()
      AND Durum = 'Planlandi'
      AND CASE WHEN @Sinif = 'Business' THEN BusinessKapasite - BusinessDolu
               ELSE EkonomiKapasite - EkonomiDolu END >= @YolcuSayisi
    ORDER BY KalkisZamani;
END;
GO
-- Rezervasyon + biletler + ödeme tek işlemde (transaction): ya hepsi yazılır ya hiçbiri
CREATE PROCEDURE dbo.sp_RezervasyonOlustur
    @KullaniciId int, @UcusId int, @Yolcular dbo.YolcuListesi READONLY,
    @BeklenenTutar decimal(12,2), @KartSon4 char(4), @RezervasyonId int OUTPUT
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;

        -- Aynı uçuşa eş zamanlı satışlar bu kilitte sıraya girer
        DECLARE @UcakId int, @Kalkis datetime2(0), @UcusDurum varchar(10);
        SELECT @UcakId = UcakId, @Kalkis = KalkisZamani, @UcusDurum = Durum
        FROM dbo.Ucuslar WITH (UPDLOCK, HOLDLOCK) WHERE UcusId = @UcusId;

        IF @UcakId IS NULL OR @UcusDurum <> 'Planlandi' THROW 50001, N'Bu uçuş satışa açık değil.', 1;
        IF @Kalkis <= SYSDATETIME() THROW 50002, N'Kalkış saati geçmiş bir uçuşa rezervasyon yapılamaz.', 1;
        IF NOT EXISTS (SELECT 1 FROM @Yolcular) THROW 50003, N'En az bir yolcu gereklidir.', 1;
        IF EXISTS (SELECT 1 FROM @Yolcular y LEFT JOIN dbo.Koltuklar k ON k.KoltukId = y.KoltukId AND k.UcakId = @UcakId
                   WHERE k.KoltukId IS NULL) THROW 50004, N'Seçilen koltuk bu uçağa ait değil.', 1;
        IF EXISTS (SELECT 1 FROM @Yolcular y JOIN dbo.Biletler b ON b.KoltukId = y.KoltukId
                   WHERE b.UcusId = @UcusId AND b.AktifMi = 1)
            THROW 50005, N'Seçtiğiniz koltuklardan biri az önce satıldı. Lütfen başka bir koltuk seçin.', 1;
        IF EXISTS (SELECT 1 FROM @Yolcular y JOIN dbo.Biletler b ON b.TcKimlikNo = y.TcKimlikNo
                   WHERE b.UcusId = @UcusId AND b.AktifMi = 1)
           OR EXISTS (SELECT 1 FROM @Yolcular GROUP BY TcKimlikNo HAVING COUNT(*) > 1)
            THROW 50006, N'Aynı yolcu bir uçuşa yalnızca bir kez bilet alabilir.', 1;

        DECLARE @Ekonomi decimal(10,2), @Business decimal(10,2), @Toplam decimal(12,2);
        SELECT @Ekonomi = GuncelEkonomi, @Business = GuncelBusiness FROM dbo.vw_UcusListesi WHERE UcusId = @UcusId;
        SELECT @Toplam = SUM(CASE WHEN k.Sinif = 'Business' THEN @Business ELSE @Ekonomi END)
        FROM @Yolcular y JOIN dbo.Koltuklar k ON k.KoltukId = y.KoltukId;
        IF @Toplam <> @BeklenenTutar
            THROW 50007, N'Uçuşun fiyatı değişti. Lütfen aramayı yenileyip tekrar deneyin.', 1;

        -- Benzersiz 6 haneli PNR (karışan 0/O ve 1/I karakterleri kullanılmaz)
        DECLARE @Harfler char(32) = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789', @Pnr char(6), @i int, @Metin varchar(6);
        WHILE @Pnr IS NULL OR EXISTS (SELECT 1 FROM dbo.Rezervasyonlar WHERE Pnr = @Pnr)
        BEGIN
            SELECT @i = 0, @Metin = '';
            WHILE @i < 6
                SELECT @Metin = @Metin + SUBSTRING(@Harfler, CAST(CRYPT_GEN_RANDOM(1) AS tinyint) % 32 + 1, 1), @i = @i + 1;
            SET @Pnr = @Metin;
        END;

        INSERT dbo.Rezervasyonlar (Pnr, KullaniciId, UcusId, ToplamTutar) VALUES (@Pnr, @KullaniciId, @UcusId, @Toplam);
        SET @RezervasyonId = SCOPE_IDENTITY();

        INSERT dbo.Biletler (RezervasyonId, UcusId, KoltukId, YolcuAd, YolcuSoyad, TcKimlikNo, DogumTarihi, Cinsiyet, Fiyat)
        SELECT @RezervasyonId, @UcusId, y.KoltukId, y.Ad, y.Soyad, y.TcKimlikNo, y.DogumTarihi, y.Cinsiyet,
               CASE WHEN k.Sinif = 'Business' THEN @Business ELSE @Ekonomi END
        FROM @Yolcular y JOIN dbo.Koltuklar k ON k.KoltukId = y.KoltukId;

        INSERT dbo.Odemeler (RezervasyonId, Tur, Tutar, KartSon4) VALUES (@RezervasyonId, 'Odeme', @Toplam, @KartSon4);
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
CREATE PROCEDURE dbo.sp_RezervasyonIptal
    @RezervasyonId int, @KullaniciId int, @AdminMi bit, @IadeTutari decimal(12,2) OUTPUT
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        DECLARE @Sahip int, @Durum varchar(10), @Toplam decimal(12,2), @Kalkis datetime2(0);
        SELECT @Sahip = r.KullaniciId, @Durum = r.Durum, @Toplam = r.ToplamTutar, @Kalkis = u.KalkisZamani
        FROM dbo.Rezervasyonlar r WITH (UPDLOCK, HOLDLOCK) JOIN dbo.Ucuslar u ON u.UcusId = r.UcusId
        WHERE r.RezervasyonId = @RezervasyonId;

        IF @Sahip IS NULL OR (@AdminMi = 0 AND @Sahip <> @KullaniciId) THROW 50010, N'Rezervasyon bulunamadı.', 1;
        IF @Durum = 'Iptal' THROW 50011, N'Bu rezervasyon zaten iptal edilmiş.', 1;
        IF @Kalkis <= SYSDATETIME() THROW 50012, N'Kalkmış bir uçuşun rezervasyonu iptal edilemez.', 1;
        IF EXISTS (SELECT 1 FROM dbo.Biletler WHERE RezervasyonId = @RezervasyonId AND CheckInZamani IS NOT NULL)
            THROW 50013, N'Check-in yapılmış rezervasyon iptal edilemez.', 1;

        SET @IadeTutari = ROUND(@Toplam * dbo.fn_IadeOrani(@Kalkis, SYSDATETIME()), 2);
        UPDATE dbo.Biletler SET AktifMi = 0 WHERE RezervasyonId = @RezervasyonId;
        UPDATE dbo.Rezervasyonlar SET Durum = 'Iptal', IptalTarihi = SYSDATETIME() WHERE RezervasyonId = @RezervasyonId;
        IF @IadeTutari > 0
            INSERT dbo.Odemeler (RezervasyonId, Tur, Tutar, KartSon4)
            SELECT TOP (1) @RezervasyonId, 'Iade', @IadeTutari, KartSon4
            FROM dbo.Odemeler WHERE RezervasyonId = @RezervasyonId AND Tur = 'Odeme';
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
-- Havayolu uçuşu iptal ederse bütün yolculara %100 iade yapılır
CREATE PROCEDURE dbo.sp_UcusIptal @UcusId int
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        UPDATE dbo.Ucuslar SET Durum = 'Iptal'
        WHERE UcusId = @UcusId AND Durum = 'Planlandi' AND KalkisZamani > SYSDATETIME();
        IF @@ROWCOUNT = 0 THROW 50020, N'Yalnızca kalkmamış ve planlı uçuşlar iptal edilebilir.', 1;

        INSERT dbo.Odemeler (RezervasyonId, Tur, Tutar, KartSon4)
        SELECT r.RezervasyonId, 'Iade', r.ToplamTutar, o.KartSon4
        FROM dbo.Rezervasyonlar r JOIN dbo.Odemeler o ON o.RezervasyonId = r.RezervasyonId AND o.Tur = 'Odeme'
        WHERE r.UcusId = @UcusId AND r.Durum = 'Onaylandi';
        UPDATE dbo.Biletler SET AktifMi = 0 WHERE UcusId = @UcusId AND AktifMi = 1;
        UPDATE dbo.Rezervasyonlar SET Durum = 'Iptal', IptalTarihi = SYSDATETIME()
        WHERE UcusId = @UcusId AND Durum = 'Onaylandi';
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
-- Check-in kalkıştan 24 saat önce açılır, 1 saat önce kapanır
CREATE PROCEDURE dbo.sp_CheckIn @RezervasyonId int, @KullaniciId int, @AdminMi bit
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    DECLARE @Dakika int;
    SELECT @Dakika = DATEDIFF(MINUTE, SYSDATETIME(), u.KalkisZamani)
    FROM dbo.Rezervasyonlar r JOIN dbo.Ucuslar u ON u.UcusId = r.UcusId
    WHERE r.RezervasyonId = @RezervasyonId AND r.Durum = 'Onaylandi' AND (@AdminMi = 1 OR r.KullaniciId = @KullaniciId);
    IF @Dakika IS NULL THROW 50030, N'Aktif rezervasyon bulunamadı.', 1;
    IF @Dakika > 1440 THROW 50031, N'Check-in kalkıştan 24 saat önce açılır.', 1;
    IF @Dakika < 60   THROW 50032, N'Check-in kalkıştan 1 saat önce kapanır.', 1;
    UPDATE dbo.Biletler SET CheckInZamani = SYSDATETIME()
    WHERE RezervasyonId = @RezervasyonId AND AktifMi = 1 AND CheckInZamani IS NULL;
END;
GO
-- Tarifeden önümüzdeki @GunSayisi gün için eksik uçuşları üretir (tekrar çalıştırmak güvenlidir)
CREATE PROCEDURE dbo.sp_UcusUret @GunSayisi int
AS
BEGIN
    SET NOCOUNT ON;
    WITH Gunler AS (
        SELECT 0 AS n UNION ALL SELECT n + 1 FROM Gunler WHERE n < @GunSayisi - 1
    )
    INSERT dbo.Ucuslar (UcusNo, UcakId, KalkisId, VarisId, KalkisZamani, VarisZamani, EkonomiFiyat, BusinessFiyat)
    SELECT t.UcusNo, t.UcakId, t.KalkisId, t.VarisId, z.Kalkis, DATEADD(MINUTE, t.SureDk, z.Kalkis),
           ROUND(t.EkonomiFiyat * c.Carpan, 0), ROUND(t.BusinessFiyat * c.Carpan, 0)
    FROM dbo.Tarifeler t
    CROSS JOIN Gunler g
    CROSS APPLY (SELECT DATEADD(DAY, g.n, DATEADD(MINUTE, DATEDIFF(MINUTE, CAST('00:00' AS time(0)), t.KalkisSaati),
                        CAST(CAST(SYSDATETIME() AS date) AS datetime2(0)))) AS Kalkis) z
    CROSS APPLY (SELECT CASE WHEN DATEDIFF(DAY, 0, z.Kalkis) % 7 IN (4,5,6) THEN 1.12 ELSE 1.00 END AS Carpan) c  -- Cuma-Pazar zammı
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Ucuslar u WHERE u.UcusNo = t.UcusNo AND u.KalkisZamani = z.Kalkis)
      AND NOT EXISTS (SELECT 1 FROM dbo.Ucuslar u WHERE u.UcakId = t.UcakId AND u.Durum = 'Planlandi'
                      AND u.KalkisZamani < DATEADD(MINUTE, t.SureDk, z.Kalkis) AND u.VarisZamani > z.Kalkis)
    OPTION (MAXRECURSION 400);
END;
GO
-- Bir uçak aynı anda iki seferde olamaz
CREATE TRIGGER dbo.trg_Ucuslar_Cakisma ON dbo.Ucuslar AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM inserted i JOIN dbo.Ucuslar u
                 ON u.UcakId = i.UcakId AND u.UcusId <> i.UcusId
                AND u.KalkisZamani < i.VarisZamani AND u.VarisZamani > i.KalkisZamani
               WHERE i.Durum = 'Planlandi' AND u.Durum = 'Planlandi')
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW 50040, N'Seçilen uçağın bu saatlerde başka bir seferi var.', 1;
    END;
END;
GO
-- Rezervasyon hareketlerini otomatik kayıt altına alır
CREATE TRIGGER dbo.trg_Rezervasyonlar_Log ON dbo.Rezervasyonlar AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT dbo.IslemLoglari (RezervasyonId, Islem, Aciklama)
    SELECT i.RezervasyonId, 'Olusturma', CONCAT(i.Pnr, N' oluşturuldu, tutar: ', i.ToplamTutar, N' TL')
    FROM inserted i LEFT JOIN deleted d ON d.RezervasyonId = i.RezervasyonId WHERE d.RezervasyonId IS NULL
    UNION ALL
    SELECT i.RezervasyonId, 'Iptal', CONCAT(i.Pnr, N' iptal edildi')
    FROM inserted i JOIN deleted d ON d.RezervasyonId = i.RezervasyonId WHERE i.Durum = 'Iptal' AND d.Durum <> 'Iptal';
END;
GO
