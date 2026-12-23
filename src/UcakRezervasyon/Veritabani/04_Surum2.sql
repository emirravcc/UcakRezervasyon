/* =====================================================================
   4) SÜRÜM 2: tarihe göre fiyat, taksit, KVKK kaydı, konum ve servis hatları
   Mevcut veritabanlarına da uygulanır; hiçbir veri silinmez.
   ===================================================================== */
ALTER TABLE dbo.Kullanicilar  ADD KvkkOnayTarihi datetime2(0) NULL;   -- aydınlatma metninin okunduğu an
ALTER TABLE dbo.Havalimanlari ADD Enlem decimal(8,5) NULL CONSTRAINT CK_Havalimanlari_Enlem CHECK (Enlem BETWEEN -90 AND 90),
                                  Boylam decimal(8,5) NULL CONSTRAINT CK_Havalimanlari_Boylam CHECK (Boylam BETWEEN -180 AND 180);
ALTER TABLE dbo.Odemeler      ADD TaksitSayisi int NOT NULL CONSTRAINT DF_Odemeler_Taksit DEFAULT 1
                                      CONSTRAINT CK_Odemeler_Taksit CHECK (TaksitSayisi IN (1,3,6,9,12)),
                                  VadeFarki decimal(12,2) NOT NULL CONSTRAINT DF_Odemeler_Vade DEFAULT 0;
GO
UPDATE h SET Enlem = k.Enlem, Boylam = k.Boylam
FROM dbo.Havalimanlari h JOIN (VALUES
('IST',41.27530, 28.75190),('SAW',40.89860,29.30920),('ESB',40.12810,32.99510),('ADB',38.29240,27.15700),
('AYT',36.89870, 30.80050),('TZX',40.99510,39.78970),('GZT',36.94720,37.47870),('VAN',38.46820,43.33230),
('LHR',51.47000, -0.45430),('CDG',49.00970, 2.54790),('BER',52.36670,13.50330),('FCO',41.80030,12.23890)
) k(Kod, Enlem, Boylam) ON k.Kod = h.Kod;
GO
-- Havalimanından şehre servis hatları. Saatler ÖRNEK tarifedir, firmaların resmî tarifesi değildir.
CREATE TABLE dbo.ServisHatlari (
    ServisId      int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServisHatlari PRIMARY KEY,
    HavalimaniId  int           NOT NULL CONSTRAINT FK_ServisHatlari_Havalimanlari REFERENCES dbo.Havalimanlari(HavalimaniId) ON DELETE CASCADE,
    Firma         nvarchar(50)  NOT NULL,
    Varis         nvarchar(100) NOT NULL,
    Duraklar      nvarchar(200) NOT NULL,
    IlkSefer      time(0)       NOT NULL,
    SonSefer      time(0)       NOT NULL,   -- ilk seferden küçükse ertesi güne sarkar
    SiklikDk      int           NOT NULL CONSTRAINT CK_ServisHatlari_Siklik CHECK (SiklikDk BETWEEN 5 AND 720),
    SureDk        int           NOT NULL CONSTRAINT CK_ServisHatlari_Sure CHECK (SureDk > 0)
);
GO
INSERT dbo.ServisHatlari (HavalimaniId, Firma, Varis, Duraklar, IlkSefer, SonSefer, SiklikDk, SureDk)
SELECT h.HavalimaniId, s.Firma, s.Varis, s.Duraklar, s.Ilk, s.Son, s.Siklik, s.Sure
FROM (VALUES
('IST', N'HAVAİST',  N'Taksim',            N'4. Levent · Zincirlikuyu · Beşiktaş · Taksim', '04:30','01:15', 30, 90),
('IST', N'HAVAİST',  N'Kadıköy',           N'Kozyatağı · Kadıköy İskele',                   '05:00','00:30', 60,105),
('IST', N'Metro M11',N'Gayrettepe',        N'Göktürk · Kağıthane · Gayrettepe',             '06:00','23:40', 20, 40),
('SAW', N'Servis',   N'Taksim',            N'Kavacık · 4. Levent · Taksim',                 '04:00','01:00', 30, 90),
('SAW', N'Metro M4', N'Kadıköy',           N'Pendik · Kartal · Kadıköy',                    '06:00','23:30', 15, 55),
('ESB', N'HAVAŞ',    N'AŞTİ',              N'Pursaklar · AnkaMall · AŞTİ',                  '05:00','01:00', 30, 45),
('ESB', N'EGO 442',  N'AŞTİ (Kızılay)',    N'Pursaklar · Ulus · Kızılay · AŞTİ',            '06:00','23:40', 20, 60),
('ADB', N'HAVAŞ',    N'Alsancak',          N'Gaziemir · Üçyol · Alsancak',                  '05:00','01:30', 30, 30),
('ADB', N'İZBAN',    N'Alsancak Garı',     N'Gaziemir · Şirinyer · Alsancak',               '06:00','23:50', 20, 35),
('AYT', N'HAVAŞ',    N'Antalya şehir merkezi', N'Meydan · Muratpaşa · Migros AVM',          '05:00','01:30', 30, 45),
('AYT', N'Tramvay T1A', N'İsmetpaşa',      N'Meydan · İsmetpaşa',                           '06:00','23:30', 30, 40),
('TZX', N'HAVAŞ',    N'Trabzon şehir merkezi', N'Değirmendere · Meydan',                    '06:30','23:30', 60, 25),
('GZT', N'HAVAŞ',    N'Gaziantep şehir merkezi', N'Oğuzeli Kavşağı · Kentsel Merkez',       '06:00','23:30', 60, 40),
('VAN', N'Servis',   N'Van şehir merkezi', N'Edremit yolu · Cumhuriyet Caddesi',            '08:00','20:00', 60, 20),
('LHR', N'Heathrow Express', N'Paddington', N'Direkt',                                      '05:15','23:45', 15, 20),
('CDG', N'RER B',    N'Gare du Nord',      N'Aulnay · Gare du Nord',                        '05:00','23:50', 15, 40),
('BER', N'Airport Express', N'Berlin Hauptbahnhof', N'Südkreuz · Potsdamer Platz · Hbf',    '05:00','23:30', 30, 35),
('FCO', N'Leonardo Express', N'Roma Termini', N'Direkt',                                    '06:00','23:20', 30, 32)
) s(Kod, Firma, Varis, Duraklar, Ilk, Son, Siklik, Sure)
JOIN dbo.Havalimanlari h ON h.Kod = s.Kod;
GO
-- Kalkışa kalan güne göre çarpan: son gün pahalı, erken alan ucuza uçar. Yılbaşı döneminde ek artış vardır.
CREATE FUNCTION dbo.fn_TarihCarpani (@Kalkis datetime2(0), @Simdi datetime2(0))
RETURNS decimal(5,3)
AS
BEGIN
    DECLARE @Gun int = DATEDIFF(DAY, @Simdi, @Kalkis);
    DECLARE @Carpan decimal(5,3) = CASE WHEN @Gun <= 0 THEN 2.20 WHEN @Gun = 1 THEN 1.70 WHEN @Gun <= 3 THEN 1.40
                                        WHEN @Gun <= 7 THEN 1.20 WHEN @Gun <= 14 THEN 1.00 WHEN @Gun <= 30 THEN 0.90 ELSE 0.80 END;
    IF (MONTH(@Kalkis) = 12 AND DAY(@Kalkis) >= 30) OR (MONTH(@Kalkis) = 1 AND DAY(@Kalkis) <= 2) SET @Carpan = @Carpan * 1.25;
    RETURN @Carpan;
END;
GO
-- Taksit vade farkı oranı: 3 taksite kadar farksız
CREATE FUNCTION dbo.fn_VadeOrani (@Taksit int)
RETURNS decimal(5,3)
AS
BEGIN
    RETURN CASE @Taksit WHEN 1 THEN 0 WHEN 3 THEN 0 WHEN 6 THEN 0.06 WHEN 9 THEN 0.10 WHEN 12 THEN 0.14 END;
END;
GO
ALTER VIEW dbo.vw_UcusListesi
AS
SELECT  u.UcusId, u.UcusNo, u.UcakId, uc.Model AS UcakModel, uc.KuyrukNo,
        u.KalkisId, k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, k.Ad AS KalkisAd,
        u.VarisId,  v.Kod AS VarisKod,  v.Sehir AS VarisSehir,  v.Ad AS VarisAd,
        u.KalkisZamani, u.VarisZamani, u.EkonomiFiyat, u.BusinessFiyat, u.Durum,
        kap.EkonomiKapasite, kap.BusinessKapasite, dol.EkonomiDolu, dol.BusinessDolu,
        -- Güncel fiyat = taban fiyat x tarih çarpanı x doluluk çarpanı
        CAST(ROUND(u.EkonomiFiyat  * t.Carpan * dbo.fn_FiyatCarpani(dol.EkonomiDolu,  kap.EkonomiKapasite),  0) AS decimal(10,2)) AS GuncelEkonomi,
        CAST(ROUND(u.BusinessFiyat * t.Carpan * dbo.fn_FiyatCarpani(dol.BusinessDolu, kap.BusinessKapasite), 0) AS decimal(10,2)) AS GuncelBusiness
FROM dbo.Ucuslar u
JOIN dbo.Ucaklar uc      ON uc.UcakId = u.UcakId
JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
CROSS APPLY (SELECT uc.EkonomiSira * 6 AS EkonomiKapasite, uc.BusinessSira * 4 AS BusinessKapasite) kap
CROSS APPLY (SELECT dbo.fn_TarihCarpani(u.KalkisZamani, SYSDATETIME()) AS Carpan) t
OUTER APPLY (SELECT ISNULL(SUM(CASE WHEN ko.Sinif = 'Ekonomi'  THEN 1 ELSE 0 END), 0) AS EkonomiDolu,
                    ISNULL(SUM(CASE WHEN ko.Sinif = 'Business' THEN 1 ELSE 0 END), 0) AS BusinessDolu
             FROM dbo.Biletler b JOIN dbo.Koltuklar ko ON ko.KoltukId = b.KoltukId
             WHERE b.UcusId = u.UcusId AND b.AktifMi = 1) dol;
GO
ALTER VIEW dbo.vw_RezervasyonListesi
AS
SELECT  r.RezervasyonId, r.Pnr, r.KullaniciId, ku.AdSoyad AS KullaniciAd, r.UcusId, u.UcusNo,
        k.Kod AS KalkisKod, k.Sehir AS KalkisSehir, v.Kod AS VarisKod, v.Sehir AS VarisSehir,
        u.KalkisZamani, u.VarisZamani, r.ToplamTutar, r.Durum, r.OlusturmaTarihi,
        b.YolcuSayisi, b.CheckInSayisi, o.TaksitSayisi, o.VadeFarki,
        dbo.fn_IadeOrani(u.KalkisZamani, SYSDATETIME()) AS IadeOrani
FROM dbo.Rezervasyonlar r
JOIN dbo.Kullanicilar ku ON ku.KullaniciId = r.KullaniciId
JOIN dbo.Ucuslar u       ON u.UcusId = r.UcusId
JOIN dbo.Havalimanlari k ON k.HavalimaniId = u.KalkisId
JOIN dbo.Havalimanlari v ON v.HavalimaniId = u.VarisId
CROSS APPLY (SELECT COUNT(*) AS YolcuSayisi, COUNT(CheckInZamani) AS CheckInSayisi
             FROM dbo.Biletler WHERE RezervasyonId = r.RezervasyonId) b
CROSS APPLY (SELECT TOP (1) TaksitSayisi, VadeFarki FROM dbo.Odemeler
             WHERE RezervasyonId = r.RezervasyonId AND Tur = 'Odeme' ORDER BY OdemeId) o;
GO
-- Seçilen güzergâhta her günün en ucuz bileti (arama ekranındaki tarih şeridi)
CREATE PROCEDURE dbo.sp_FiyatTakvimi
    @KalkisId int, @VarisId int, @Baslangic date, @GunSayisi int, @YolcuSayisi int, @Sinif varchar(10)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT CAST(KalkisZamani AS date) AS Gun,
           MIN(CASE WHEN @Sinif = 'Business' THEN GuncelBusiness ELSE GuncelEkonomi END) AS Fiyat
    FROM dbo.vw_UcusListesi
    WHERE KalkisId = @KalkisId AND VarisId = @VarisId AND Durum = 'Planlandi'
      AND KalkisZamani > SYSDATETIME()
      AND KalkisZamani >= CAST(@Baslangic AS datetime2(0))
      AND KalkisZamani <  DATEADD(DAY, @GunSayisi, CAST(@Baslangic AS datetime2(0)))
      AND CASE WHEN @Sinif = 'Business' THEN BusinessKapasite - BusinessDolu
               ELSE EkonomiKapasite - EkonomiDolu END >= @YolcuSayisi
    GROUP BY CAST(KalkisZamani AS date);
END;
GO
-- Rezervasyon yordamına taksit desteği
ALTER PROCEDURE dbo.sp_RezervasyonOlustur
    @KullaniciId int, @UcusId int, @Yolcular dbo.YolcuListesi READONLY,
    @BeklenenTutar decimal(12,2), @KartSon4 char(4), @RezervasyonId int OUTPUT,
    @TaksitSayisi int = 1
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
