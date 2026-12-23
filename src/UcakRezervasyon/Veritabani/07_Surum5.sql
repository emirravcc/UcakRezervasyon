/* =====================================================================
   7) SÜRÜM 5: gidiş-dönüş, ek hizmet (bagaj/yemek), puanla ödeme, değerlendirme
   ToplamTutar her zaman karttan çekilen tutardır: bilet + ek hizmet - puan.
   Böylece iade, gelir raporu ve puan hesabı aynı alanı kullanmaya devam eder.
   ===================================================================== */
CREATE TABLE dbo.EkHizmetler (
    EkHizmetId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EkHizmetler PRIMARY KEY,
    Tur        varchar(10)   NOT NULL CONSTRAINT CK_EkHizmetler_Tur CHECK (Tur IN ('Bagaj','Yemek')),
    Ad         nvarchar(60)  NOT NULL CONSTRAINT UQ_EkHizmetler_Ad UNIQUE,
    Fiyat      decimal(10,2) NOT NULL CONSTRAINT CK_EkHizmetler_Fiyat CHECK (Fiyat > 0),
    AktifMi    bit           NOT NULL CONSTRAINT DF_EkHizmetler_Aktif DEFAULT 1
);
CREATE TABLE dbo.BiletEkleri (
    BiletId    int           NOT NULL CONSTRAINT FK_BiletEkleri_Biletler REFERENCES dbo.Biletler(BiletId),
    EkHizmetId int           NOT NULL CONSTRAINT FK_BiletEkleri_EkHizmetler REFERENCES dbo.EkHizmetler(EkHizmetId),
    Fiyat      decimal(10,2) NOT NULL,   -- satış anındaki fiyat
    CONSTRAINT PK_BiletEkleri PRIMARY KEY (BiletId, EkHizmetId)
);
CREATE TABLE dbo.Degerlendirmeler (
    RezervasyonId int           NOT NULL CONSTRAINT PK_Degerlendirmeler PRIMARY KEY
                  CONSTRAINT FK_Degerlendirmeler_Rezervasyonlar REFERENCES dbo.Rezervasyonlar(RezervasyonId),
    Puan          tinyint       NOT NULL CONSTRAINT CK_Degerlendirmeler_Puan CHECK (Puan BETWEEN 1 AND 5),
    Yorum         nvarchar(500) NULL,
    Tarih         datetime2(0)  NOT NULL CONSTRAINT DF_Degerlendirmeler_Tarih DEFAULT SYSDATETIME()
);
ALTER TABLE dbo.Rezervasyonlar ADD
    EkTutar            decimal(12,2) NOT NULL CONSTRAINT DF_Rezervasyonlar_Ek DEFAULT 0,
    KullanilanPuan     int NOT NULL CONSTRAINT DF_Rezervasyonlar_Puan DEFAULT 0 CONSTRAINT CK_Rezervasyonlar_Puan CHECK (KullanilanPuan >= 0),
    GidisRezervasyonId int NULL CONSTRAINT FK_Rezervasyonlar_Gidis REFERENCES dbo.Rezervasyonlar(RezervasyonId);   -- dönüş biletinde dolu
GO
CREATE UNIQUE INDEX UX_Rezervasyonlar_Gidis ON dbo.Rezervasyonlar (GidisRezervasyonId) WHERE GidisRezervasyonId IS NOT NULL;
INSERT dbo.EkHizmetler (Tur, Ad, Fiyat) VALUES
('Bagaj', N'+5 kg bagaj', 250), ('Bagaj', N'+10 kg bagaj', 450), ('Bagaj', N'+20 kg bagaj', 800), ('Bagaj', N'Spor ekipmanı', 600),
('Yemek', N'Sandviç menü', 180), ('Yemek', N'Tavuklu sıcak yemek', 320), ('Yemek', N'Vejetaryen menü', 300), ('Yemek', N'Vegan menü', 300),
('Yemek', N'Glütensiz menü', 320), ('Yemek', N'Çocuk menüsü', 220);
GO
CREATE TYPE dbo.EkHizmetListesi AS TABLE (KoltukId int NOT NULL, EkHizmetId int NOT NULL, PRIMARY KEY (KoltukId, EkHizmetId));
GO
-- Harcanabilir puan: yalnızca tamamlanan uçuşlar kazandırır (10 TL = 1 puan). İptal edilen rezervasyonda harcanan puan geri gelir.
CREATE FUNCTION dbo.fn_KullanilabilirPuan (@KullaniciId int) RETURNS int
AS
BEGIN
    RETURN (SELECT ISNULL(SUM(CASE WHEN u.VarisZamani <= SYSDATETIME() THEN CAST(FLOOR(r.ToplamTutar / 10) AS int) ELSE 0 END - r.KullanilanPuan), 0)
            FROM dbo.Rezervasyonlar r JOIN dbo.Ucuslar u ON u.UcusId = r.UcusId
            WHERE r.KullaniciId = @KullaniciId AND r.Durum = 'Onaylandi');
END;
GO
ALTER VIEW dbo.vw_RezervasyonListesi
AS
SELECT  r.RezervasyonId, r.Pnr, r.KullaniciId, ku.AdSoyad AS KullaniciAd, r.UcusId, u.UcusNo,
        k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, v.Kod AS VarisKod, v.Sehir AS VarisSehir,
        u.KalkisZamani, u.VarisZamani, r.ToplamTutar, r.Durum, r.OlusturmaTarihi,
        b.YolcuSayisi, b.CheckInSayisi, o.TaksitSayisi, o.VadeFarki,
        r.EkTutar, r.KullanilanPuan, r.GidisRezervasyonId, bagli.RezervasyonId AS BagliId, bagli.Pnr AS BagliPnr,
        dbo.fn_IadeOrani(u.KalkisZamani, SYSDATETIME()) AS IadeOrani
FROM dbo.Rezervasyonlar r
JOIN dbo.Kullanicilar ku ON ku.KullaniciId = r.KullaniciId
JOIN dbo.Ucuslar u       ON u.UcusId = r.UcusId
JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
CROSS APPLY (SELECT COUNT(*) AS YolcuSayisi, COUNT(CheckInZamani) AS CheckInSayisi
             FROM dbo.Biletler WHERE RezervasyonId = r.RezervasyonId) b
CROSS APPLY (SELECT TOP (1) TaksitSayisi, VadeFarki FROM dbo.Odemeler
             WHERE RezervasyonId = r.RezervasyonId AND Tur = 'Odeme' ORDER BY OdemeId) o
OUTER APPLY (SELECT TOP (1) x.RezervasyonId, x.Pnr FROM dbo.Rezervasyonlar x
             WHERE x.RezervasyonId = r.GidisRezervasyonId OR x.GidisRezervasyonId = r.RezervasyonId) bagli;
GO
ALTER PROCEDURE dbo.sp_RezervasyonOlustur
    @KullaniciId int, @UcusId int, @Yolcular dbo.YolcuListesi READONLY,
    @BeklenenTutar decimal(12,2), @KartSon4 char(4), @RezervasyonId int OUTPUT,
    @TaksitSayisi int = 1, @EkHizmetler dbo.EkHizmetListesi READONLY, @KullanilanPuan int = 0, @GidisRezervasyonId int = NULL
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
        IF dbo.fn_VadeOrani(@TaksitSayisi) IS NULL THROW 50008, N'Geçersiz taksit seçeneği.', 1;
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

        IF EXISTS (SELECT 1 FROM @EkHizmetler e LEFT JOIN dbo.EkHizmetler h ON h.EkHizmetId = e.EkHizmetId AND h.AktifMi = 1
                   LEFT JOIN @Yolcular y ON y.KoltukId = e.KoltukId WHERE h.EkHizmetId IS NULL OR y.KoltukId IS NULL)
           OR EXISTS (SELECT 1 FROM @EkHizmetler e JOIN dbo.EkHizmetler h ON h.EkHizmetId = e.EkHizmetId GROUP BY e.KoltukId, h.Tur HAVING COUNT(*) > 1)
            THROW 50050, N'Ek hizmet seçimi geçersiz. Lütfen yeniden seçin.', 1;
        DECLARE @Ek decimal(12,2) = ISNULL((SELECT SUM(h.Fiyat) FROM @EkHizmetler e JOIN dbo.EkHizmetler h ON h.EkHizmetId = e.EkHizmetId), 0);
        SET @Toplam = @Toplam + @Ek;

        IF @KullanilanPuan < 0 OR @KullanilanPuan > FLOOR(@Toplam * 0.5) THROW 50052, N'Puanla tutarın en fazla yarısı ödenebilir.', 1;
        IF @KullanilanPuan > 0
        BEGIN
            -- Kullanıcı satırı kilitlenir: aynı puan eş zamanlı iki satışta harcanamaz
            DECLARE @Kilit int;
            SELECT @Kilit = KullaniciId FROM dbo.Kullanicilar WITH (UPDLOCK, HOLDLOCK) WHERE KullaniciId = @KullaniciId;
            IF @KullanilanPuan > dbo.fn_KullanilabilirPuan(@KullaniciId) THROW 50053, N'Yeterli puanın yok.', 1;
            SET @Toplam = @Toplam - @KullanilanPuan;
        END;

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

        INSERT dbo.Rezervasyonlar (Pnr, KullaniciId, UcusId, ToplamTutar, EkTutar, KullanilanPuan, GidisRezervasyonId)
        VALUES (@Pnr, @KullaniciId, @UcusId, @Toplam, @Ek, @KullanilanPuan, @GidisRezervasyonId);
        SET @RezervasyonId = SCOPE_IDENTITY();

        INSERT dbo.Biletler (RezervasyonId, UcusId, KoltukId, YolcuAd, YolcuSoyad, TcKimlikNo, DogumTarihi, Cinsiyet, Fiyat)
        SELECT @RezervasyonId, @UcusId, y.KoltukId, y.Ad, y.Soyad, y.TcKimlikNo, y.DogumTarihi, y.Cinsiyet,
               CASE WHEN k.Sinif = 'Business' THEN @Business ELSE @Ekonomi END
        FROM @Yolcular y JOIN dbo.Koltuklar k ON k.KoltukId = y.KoltukId;

        INSERT dbo.BiletEkleri (BiletId, EkHizmetId, Fiyat)
        SELECT b.BiletId, h.EkHizmetId, h.Fiyat
        FROM @EkHizmetler e JOIN dbo.EkHizmetler h ON h.EkHizmetId = e.EkHizmetId
        JOIN dbo.Biletler b ON b.RezervasyonId = @RezervasyonId AND b.KoltukId = e.KoltukId;

        -- Vade farkı bankaya aittir: bilet gelirine ve iade tutarına katılmaz, ayrı kolonda tutulur
        INSERT dbo.Odemeler (RezervasyonId, Tur, Tutar, KartSon4, TaksitSayisi, VadeFarki)
        VALUES (@RezervasyonId, 'Odeme', @Toplam, @KartSon4, @TaksitSayisi, ROUND(@Toplam * dbo.fn_VadeOrani(@TaksitSayisi), 2));
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
-- Gidiş ve dönüş tek işlemdir: biri satılamazsa ikisi de satılmaz
CREATE PROCEDURE dbo.sp_GidisDonusOlustur
    @KullaniciId int, @KartSon4 char(4), @TaksitSayisi int,
    @GidisUcusId int, @GidisYolcular dbo.YolcuListesi READONLY, @GidisEkler dbo.EkHizmetListesi READONLY, @GidisTutar decimal(12,2), @GidisPuan int,
    @DonusUcusId int, @DonusYolcular dbo.YolcuListesi READONLY, @DonusEkler dbo.EkHizmetListesi READONLY, @DonusTutar decimal(12,2), @DonusPuan int,
    @GidisId int OUTPUT, @DonusId int OUTPUT
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    BEGIN TRY
        IF NOT EXISTS (SELECT 1 FROM dbo.Ucuslar g JOIN dbo.Ucuslar d ON d.KalkisId = g.VarisId AND d.VarisId = g.KalkisId AND d.KalkisZamani > g.VarisZamani
                       WHERE g.UcusId = @GidisUcusId AND d.UcusId = @DonusUcusId)
            THROW 50051, N'Dönüş uçuşu, gidişin ters yönünde ve gidiş uçağı indikten sonra olmalıdır.', 1;
        BEGIN TRANSACTION;
        EXEC dbo.sp_RezervasyonOlustur @KullaniciId = @KullaniciId, @UcusId = @GidisUcusId, @Yolcular = @GidisYolcular, @BeklenenTutar = @GidisTutar, @KartSon4 = @KartSon4,
             @RezervasyonId = @GidisId OUTPUT, @TaksitSayisi = @TaksitSayisi, @EkHizmetler = @GidisEkler, @KullanilanPuan = @GidisPuan;
        EXEC dbo.sp_RezervasyonOlustur @KullaniciId = @KullaniciId, @UcusId = @DonusUcusId, @Yolcular = @DonusYolcular, @BeklenenTutar = @DonusTutar, @KartSon4 = @KartSon4,
             @RezervasyonId = @DonusId OUTPUT, @TaksitSayisi = @TaksitSayisi, @EkHizmetler = @DonusEkler, @KullanilanPuan = @DonusPuan, @GidisRezervasyonId = @GidisId;
        COMMIT;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK;
        THROW;
    END CATCH
END;
GO
ALTER PROCEDURE dbo.sp_Seyahatler @KullaniciId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT r.RezervasyonId, r.Pnr, u.UcusNo, uc.Model AS UcakModel, k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, v.Kod AS VarisKod, v.Sehir AS VarisSehir,
           u.KalkisZamani, u.VarisZamani, r.ToplamTutar, b.YolcuSayisi, b.Koltuklar, dg.Puan, dg.Yorum,
           CAST(dbo.fn_MesafeKm(k.Enlem, k.Boylam, v.Enlem, v.Boylam) AS int) AS Km
    FROM dbo.Rezervasyonlar r
    JOIN dbo.Ucuslar u       ON u.UcusId = r.UcusId
    JOIN dbo.Ucaklar uc      ON uc.UcakId = u.UcakId
    JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
    JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
    LEFT JOIN dbo.Degerlendirmeler dg ON dg.RezervasyonId = r.RezervasyonId
    CROSS APPLY (SELECT COUNT(*) AS YolcuSayisi, STRING_AGG(ko.KoltukNo, ', ') WITHIN GROUP (ORDER BY ko.SiraNo, ko.Harf) AS Koltuklar
                 FROM dbo.Biletler bi JOIN dbo.Koltuklar ko ON ko.KoltukId = bi.KoltukId WHERE bi.RezervasyonId = r.RezervasyonId) b
    WHERE r.KullaniciId = @KullaniciId AND r.Durum = 'Onaylandi' AND u.VarisZamani <= SYSDATETIME()
    ORDER BY u.KalkisZamani DESC;
END;
GO
CREATE PROCEDURE dbo.sp_Degerlendir @RezervasyonId int, @KullaniciId int, @Puan int, @Yorum nvarchar(500)
AS
BEGIN
    SET NOCOUNT ON; SET XACT_ABORT ON;
    IF @Puan NOT BETWEEN 1 AND 5 OR @Puan IS NULL THROW 50060, N'1 ile 5 arasında puan verin.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Rezervasyonlar r JOIN dbo.Ucuslar u ON u.UcusId = r.UcusId
                   WHERE r.RezervasyonId = @RezervasyonId AND r.KullaniciId = @KullaniciId AND r.Durum = 'Onaylandi' AND u.VarisZamani <= SYSDATETIME())
        THROW 50061, N'Yalnızca tamamladığın uçuşları değerlendirebilirsin.', 1;
    BEGIN TRANSACTION;
    UPDATE dbo.Degerlendirmeler WITH (UPDLOCK, HOLDLOCK) SET Puan = @Puan, Yorum = @Yorum, Tarih = SYSDATETIME() WHERE RezervasyonId = @RezervasyonId;
    IF @@ROWCOUNT = 0 INSERT dbo.Degerlendirmeler (RezervasyonId, Puan, Yorum) VALUES (@RezervasyonId, @Puan, @Yorum);
    COMMIT;
END;
GO
CREATE VIEW dbo.vw_Degerlendirmeler
AS
SELECT dg.RezervasyonId, dg.Puan, dg.Yorum, dg.Tarih, ku.AdSoyad AS KullaniciAd, u.UcusNo, u.KalkisZamani, uc.Model AS UcakModel, uc.KuyrukNo, k.Kod AS KalkisKod, v.Kod AS VarisKod
FROM dbo.Degerlendirmeler dg
JOIN dbo.Rezervasyonlar r ON r.RezervasyonId = dg.RezervasyonId
JOIN dbo.Kullanicilar ku  ON ku.KullaniciId = r.KullaniciId
JOIN dbo.Ucuslar u        ON u.UcusId = r.UcusId
JOIN dbo.Ucaklar uc       ON uc.UcakId = u.UcakId
JOIN dbo.Havalimanlari k  ON k.HavalimaniId = u.KalkisId
JOIN dbo.Havalimanlari v  ON v.HavalimaniId = u.VarisId;
GO
-- Örnek yolcunun bazı geçmiş uçuşlarına örnek yorum ekler
CREATE PROCEDURE dbo.sp_OrnekDegerlendirmeEkle @KullaniciId int
AS
BEGIN
    SET NOCOUNT ON;
    INSERT dbo.Degerlendirmeler (RezervasyonId, Puan, Yorum, Tarih)
    SELECT r.RezervasyonId, o.Puan, o.Yorum, DATEADD(DAY, 1, u.VarisZamani)
    FROM (VALUES ('SK803', 4, N'Uçak temizdi, koltuk aralığı yeterliydi.'), ('SK804', 5, N'Tam saatinde indik, ekip çok ilgiliydi.'),
                 ('SK401', 5, N'Yeni ve sessiz bir uçak.'), ('SK701', 5, N'Business kabin çok rahattı.'), ('SK702', 4, NULL),
                 ('SK205', 3, N'Biniş biraz geç başladı, uçuş iyiydi.'), ('SK303', 4, N'Kısa ve rahat bir uçuştu.')) o(UcusNo, Puan, Yorum)
    JOIN dbo.Ucuslar u ON u.UcusNo = o.UcusNo AND u.VarisZamani <= DATEADD(DAY, -40, SYSDATETIME())
    JOIN dbo.Rezervasyonlar r ON r.UcusId = u.UcusId AND r.KullaniciId = @KullaniciId AND r.Durum = 'Onaylandi'
    WHERE NOT EXISTS (SELECT 1 FROM dbo.Degerlendirmeler d WHERE d.RezervasyonId = r.RezervasyonId);
END;
GO
DECLARE @Ornek int = (SELECT KullaniciId FROM dbo.Kullanicilar WHERE Eposta = 'yolcu@gokyuzu.com');
IF @Ornek IS NOT NULL EXEC dbo.sp_OrnekDegerlendirmeEkle @Ornek;
GO
