/* =====================================================================
   UÇAK REZERVASYON OTOMASYONU - 1) TABLOLAR, KISITLAR, İNDEKSLER
   Veritabanı uygulama tarafından otomatik oluşturulur. Elle kurmak için
   boş bir veritabanı açıp 01, 02 ve 03 numaralı betikleri sırayla çalıştırın.
   ===================================================================== */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO
CREATE TABLE dbo.Kullanicilar (
    KullaniciId   int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Kullanicilar PRIMARY KEY,
    AdSoyad       nvarchar(100) NOT NULL,
    Eposta        nvarchar(150) NOT NULL CONSTRAINT UQ_Kullanicilar_Eposta UNIQUE,
    Telefon       varchar(20)   NULL,
    SifreHash     varbinary(32) NOT NULL,   -- PBKDF2-SHA256 özeti; düz şifre saklanmaz
    SifreTuz      varbinary(16) NOT NULL,   -- kullanıcıya özel rastgele tuz
    Rol           varchar(10)   NOT NULL CONSTRAINT DF_Kullanicilar_Rol DEFAULT 'Musteri'
                  CONSTRAINT CK_Kullanicilar_Rol CHECK (Rol IN ('Admin','Musteri')),
    AktifMi       bit           NOT NULL CONSTRAINT DF_Kullanicilar_Aktif DEFAULT 1,
    KayitTarihi   datetime2(0)  NOT NULL CONSTRAINT DF_Kullanicilar_Kayit DEFAULT SYSDATETIME()
);

CREATE TABLE dbo.Havalimanlari (
    HavalimaniId  int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Havalimanlari PRIMARY KEY,
    Kod           char(3)       NOT NULL CONSTRAINT UQ_Havalimanlari_Kod UNIQUE,  -- IATA kodu
    Ad            nvarchar(100) NOT NULL,
    Sehir         nvarchar(60)  NOT NULL,
    Ulke          nvarchar(60)  NOT NULL,
    CONSTRAINT CK_Havalimanlari_Kod CHECK (LEN(Kod) = 3)
);

CREATE TABLE dbo.Ucaklar (
    UcakId        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ucaklar PRIMARY KEY,
    KuyrukNo      varchar(10)   NOT NULL CONSTRAINT UQ_Ucaklar_KuyrukNo UNIQUE,
    Model         nvarchar(60)  NOT NULL,
    BusinessSira  int           NOT NULL,   -- sıra başına 4 koltuk (A C D F)
    EkonomiSira   int           NOT NULL,   -- sıra başına 6 koltuk (A-F)
    CONSTRAINT CK_Ucaklar_Sira CHECK (BusinessSira BETWEEN 0 AND 10 AND EkonomiSira BETWEEN 1 AND 50)
);

CREATE TABLE dbo.Koltuklar (
    KoltukId      int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Koltuklar PRIMARY KEY,
    UcakId        int           NOT NULL
                  CONSTRAINT FK_Koltuklar_Ucaklar REFERENCES dbo.Ucaklar(UcakId) ON DELETE CASCADE,
    SiraNo        int           NOT NULL,
    Harf          char(1)       NOT NULL,
    Sinif         varchar(10)   NOT NULL CONSTRAINT CK_Koltuklar_Sinif CHECK (Sinif IN ('Business','Ekonomi')),
    KoltukNo      AS (CAST(SiraNo AS varchar(3)) + Harf) PERSISTED,
    CONSTRAINT UQ_Koltuklar UNIQUE (UcakId, SiraNo, Harf)
);

CREATE TABLE dbo.Ucuslar (
    UcusId        int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ucuslar PRIMARY KEY,
    UcusNo        varchar(10)   NOT NULL,
    UcakId        int           NOT NULL CONSTRAINT FK_Ucuslar_Ucaklar REFERENCES dbo.Ucaklar(UcakId),
    KalkisId      int           NOT NULL CONSTRAINT FK_Ucuslar_Kalkis  REFERENCES dbo.Havalimanlari(HavalimaniId),
    VarisId       int           NOT NULL CONSTRAINT FK_Ucuslar_Varis   REFERENCES dbo.Havalimanlari(HavalimaniId),
    KalkisZamani  datetime2(0)  NOT NULL,
    VarisZamani   datetime2(0)  NOT NULL,
    EkonomiFiyat  decimal(10,2) NOT NULL,
    BusinessFiyat decimal(10,2) NOT NULL,
    Durum         varchar(10)   NOT NULL CONSTRAINT DF_Ucuslar_Durum DEFAULT 'Planlandi'
                  CONSTRAINT CK_Ucuslar_Durum CHECK (Durum IN ('Planlandi','Iptal')),
    CONSTRAINT CK_Ucuslar_Rota  CHECK (KalkisId <> VarisId),
    CONSTRAINT CK_Ucuslar_Zaman CHECK (VarisZamani > KalkisZamani),
    CONSTRAINT CK_Ucuslar_Fiyat CHECK (EkonomiFiyat > 0 AND BusinessFiyat >= EkonomiFiyat),
    CONSTRAINT UQ_Ucuslar_NoZaman UNIQUE (UcusNo, KalkisZamani)
);
CREATE INDEX IX_Ucuslar_Arama ON dbo.Ucuslar (KalkisId, VarisId, KalkisZamani) INCLUDE (Durum, UcakId);
CREATE INDEX IX_Ucuslar_Ucak  ON dbo.Ucuslar (UcakId, KalkisZamani) INCLUDE (VarisZamani, Durum);

CREATE TABLE dbo.Rezervasyonlar (
    RezervasyonId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Rezervasyonlar PRIMARY KEY,
    Pnr           char(6)       NOT NULL CONSTRAINT UQ_Rezervasyonlar_Pnr UNIQUE,
    KullaniciId   int           NOT NULL CONSTRAINT FK_Rezervasyonlar_Kullanicilar REFERENCES dbo.Kullanicilar(KullaniciId),
    UcusId        int           NOT NULL CONSTRAINT FK_Rezervasyonlar_Ucuslar REFERENCES dbo.Ucuslar(UcusId),
    ToplamTutar   decimal(12,2) NOT NULL CONSTRAINT CK_Rezervasyonlar_Tutar CHECK (ToplamTutar >= 0),
    Durum         varchar(10)   NOT NULL CONSTRAINT DF_Rezervasyonlar_Durum DEFAULT 'Onaylandi'
                  CONSTRAINT CK_Rezervasyonlar_Durum CHECK (Durum IN ('Onaylandi','Iptal')),
    OlusturmaTarihi datetime2(0) NOT NULL CONSTRAINT DF_Rezervasyonlar_Tarih DEFAULT SYSDATETIME(),
    IptalTarihi   datetime2(0)  NULL,
    CONSTRAINT UQ_Rezervasyonlar_Ucus UNIQUE (RezervasyonId, UcusId)   -- Biletler'deki bileşik anahtar için
);
CREATE INDEX IX_Rezervasyonlar_Kullanici ON dbo.Rezervasyonlar (KullaniciId, OlusturmaTarihi DESC);

CREATE TABLE dbo.Biletler (
    BiletId       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Biletler PRIMARY KEY,
    RezervasyonId int           NOT NULL,
    UcusId        int           NOT NULL,
    KoltukId      int           NOT NULL CONSTRAINT FK_Biletler_Koltuklar REFERENCES dbo.Koltuklar(KoltukId),
    YolcuAd       nvarchar(50)  NOT NULL,
    YolcuSoyad    nvarchar(50)  NOT NULL,
    TcKimlikNo    char(11)      NOT NULL CONSTRAINT CK_Biletler_Tc CHECK (TcKimlikNo NOT LIKE '%[^0-9]%' AND LEN(TcKimlikNo) = 11),
    DogumTarihi   date          NOT NULL,
    Cinsiyet      char(1)       NOT NULL CONSTRAINT CK_Biletler_Cinsiyet CHECK (Cinsiyet IN ('E','K')),
    Fiyat         decimal(10,2) NOT NULL,
    AktifMi       bit           NOT NULL CONSTRAINT DF_Biletler_Aktif DEFAULT 1,
    CheckInZamani datetime2(0)  NULL,
    CONSTRAINT FK_Biletler_Rezervasyonlar FOREIGN KEY (RezervasyonId, UcusId)
        REFERENCES dbo.Rezervasyonlar (RezervasyonId, UcusId)
);
-- Bir uçuştaki koltuk yalnızca BİR aktif bilete ait olabilir. İptal edilen koltuk yeniden satılabilir.
CREATE UNIQUE INDEX UX_Biletler_UcusKoltuk ON dbo.Biletler (UcusId, KoltukId)   WHERE AktifMi = 1;
-- Aynı yolcu aynı uçuşa iki kez bilet alamaz.
CREATE UNIQUE INDEX UX_Biletler_UcusYolcu  ON dbo.Biletler (UcusId, TcKimlikNo) WHERE AktifMi = 1;
CREATE INDEX IX_Biletler_Rezervasyon ON dbo.Biletler (RezervasyonId);

CREATE TABLE dbo.Odemeler (
    OdemeId       int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Odemeler PRIMARY KEY,
    RezervasyonId int           NOT NULL CONSTRAINT FK_Odemeler_Rezervasyonlar REFERENCES dbo.Rezervasyonlar(RezervasyonId),
    Tur           varchar(10)   NOT NULL CONSTRAINT CK_Odemeler_Tur CHECK (Tur IN ('Odeme','Iade')),
    Tutar         decimal(12,2) NOT NULL CONSTRAINT CK_Odemeler_Tutar CHECK (Tutar >= 0),
    KartSon4      char(4)       NOT NULL,   -- kart numarasının tamamı hiçbir zaman saklanmaz
    Tarih         datetime2(0)  NOT NULL CONSTRAINT DF_Odemeler_Tarih DEFAULT SYSDATETIME()
);
CREATE INDEX IX_Odemeler_Rezervasyon ON dbo.Odemeler (RezervasyonId);
CREATE INDEX IX_Odemeler_Tarih ON dbo.Odemeler (Tarih) INCLUDE (Tur, Tutar);

-- Günlük sefer planı: uçuşlar bu tablodan ileri tarihlere üretilir.
CREATE TABLE dbo.Tarifeler (
    TarifeId      int IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tarifeler PRIMARY KEY,
    UcusNo        varchar(10)   NOT NULL CONSTRAINT UQ_Tarifeler_UcusNo UNIQUE,
    UcakId        int           NOT NULL CONSTRAINT FK_Tarifeler_Ucaklar REFERENCES dbo.Ucaklar(UcakId),
    KalkisId      int           NOT NULL CONSTRAINT FK_Tarifeler_Kalkis REFERENCES dbo.Havalimanlari(HavalimaniId),
    VarisId       int           NOT NULL CONSTRAINT FK_Tarifeler_Varis  REFERENCES dbo.Havalimanlari(HavalimaniId),
    KalkisSaati   time(0)       NOT NULL,
    SureDk        int           NOT NULL,
    EkonomiFiyat  decimal(10,2) NOT NULL,
    BusinessFiyat decimal(10,2) NOT NULL
);

CREATE TABLE dbo.IslemLoglari (
    LogId         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_IslemLoglari PRIMARY KEY,
    RezervasyonId int           NOT NULL,
    Islem         varchar(20)   NOT NULL,
    Aciklama      nvarchar(200) NOT NULL,
    Tarih         datetime2(0)  NOT NULL CONSTRAINT DF_IslemLoglari_Tarih DEFAULT SYSDATETIME()
);
GO
