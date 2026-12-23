/* =====================================================================
   3) BAŞLANGIÇ VERİSİ: havalimanları, uçaklar, günlük tarife
   ===================================================================== */
INSERT dbo.Havalimanlari (Kod, Ad, Sehir, Ulke) VALUES
('IST', N'İstanbul Havalimanı',        N'İstanbul',   N'Türkiye'),
('SAW', N'Sabiha Gökçen Havalimanı',   N'İstanbul (Sabiha Gökçen)', N'Türkiye'),
('ESB', N'Esenboğa Havalimanı',        N'Ankara',     N'Türkiye'),
('ADB', N'Adnan Menderes Havalimanı',  N'İzmir',      N'Türkiye'),
('AYT', N'Antalya Havalimanı',         N'Antalya',    N'Türkiye'),
('TZX', N'Trabzon Havalimanı',         N'Trabzon',    N'Türkiye'),
('GZT', N'Gaziantep Havalimanı',       N'Gaziantep',  N'Türkiye'),
('VAN', N'Ferit Melen Havalimanı',     N'Van',        N'Türkiye'),
('LHR', N'Heathrow Havalimanı',        N'Londra',     N'Birleşik Krallık'),
('CDG', N'Charles de Gaulle Havalimanı', N'Paris',    N'Fransa'),
('BER', N'Berlin Brandenburg Havalimanı', N'Berlin',  N'Almanya'),
('FCO', N'Fiumicino Havalimanı',       N'Roma',       N'İtalya');
GO
EXEC dbo.sp_UcakEkle 'TC-EMR', N'Airbus A321neo',   4, 26;
EXEC dbo.sp_UcakEkle 'TC-AVC', N'Airbus A320neo',   3, 24;
EXEC dbo.sp_UcakEkle 'TC-GOK', N'Boeing 737-800',   3, 25;
EXEC dbo.sp_UcakEkle 'TC-RUZ', N'Boeing 737 MAX 8', 4, 24;
EXEC dbo.sp_UcakEkle 'TC-BLT', N'Airbus A320neo',   3, 24;
EXEC dbo.sp_UcakEkle 'TC-YLD', N'Airbus A319',      2, 20;
EXEC dbo.sp_UcakEkle 'TC-MAV', N'Airbus A321neo',   4, 26;
EXEC dbo.sp_UcakEkle 'TC-KNT', N'Boeing 737-800',   3, 25;
GO
INSERT dbo.Tarifeler (UcusNo, UcakId, KalkisId, VarisId, KalkisSaati, SureDk, EkonomiFiyat, BusinessFiyat)
SELECT t.UcusNo, u.UcakId, k.HavalimaniId, v.HavalimaniId, t.Saat, t.Sure, t.Eko, t.Bus
FROM (VALUES
('SK101','TC-EMR','IST','ESB','07:00', 70, 1450, 3900), ('SK102','TC-EMR','ESB','IST','09:15', 75, 1450, 3900),
('SK103','TC-EMR','IST','ESB','13:00', 70, 1650, 4200), ('SK104','TC-EMR','ESB','IST','15:15', 75, 1650, 4200),
('SK105','TC-EMR','IST','ESB','19:30', 70, 1550, 4000), ('SK106','TC-EMR','ESB','IST','21:45', 75, 1350, 3700),
('SK201','TC-AVC','IST','ADB','06:45', 75, 1390, 3800), ('SK202','TC-AVC','ADB','IST','09:00', 75, 1390, 3800),
('SK203','TC-AVC','IST','ADB','12:30', 75, 1590, 4100), ('SK204','TC-AVC','ADB','IST','15:00', 75, 1590, 4100),
('SK205','TC-AVC','IST','ADB','18:15', 75, 1690, 4300), ('SK206','TC-AVC','ADB','IST','20:45', 75, 1490, 3950),
('SK301','TC-GOK','IST','AYT','07:30', 85, 1590, 4200), ('SK302','TC-GOK','AYT','IST','10:00', 90, 1590, 4200),
('SK303','TC-GOK','IST','AYT','14:00', 85, 1790, 4600), ('SK304','TC-GOK','AYT','IST','16:30', 90, 1790, 4600),
('SK305','TC-GOK','IST','AYT','20:00', 85, 1690, 4400), ('SK306','TC-GOK','AYT','IST','22:15', 90, 1490, 4000),
('SK401','TC-RUZ','IST','TZX','08:00',110, 1690, 4400), ('SK402','TC-RUZ','TZX','IST','10:45',120, 1690, 4400),
('SK403','TC-RUZ','IST','GZT','14:30',110, 1650, 4300), ('SK404','TC-RUZ','GZT','IST','17:15',115, 1650, 4300),
('SK501','TC-BLT','SAW','ESB','07:15', 65, 1290, 3500), ('SK502','TC-BLT','ESB','SAW','09:15', 65, 1290, 3500),
('SK503','TC-BLT','SAW','AYT','12:00', 80, 1390, 3700), ('SK504','TC-BLT','AYT','SAW','14:30', 80, 1390, 3700),
('SK505','TC-BLT','SAW','ADB','17:30', 70, 1290, 3500), ('SK506','TC-BLT','ADB','SAW','19:45', 70, 1290, 3500),
('SK601','TC-YLD','ESB','VAN','08:30',100, 1550, 4000), ('SK602','TC-YLD','VAN','ESB','11:15',105, 1550, 4000),
('SK603','TC-YLD','ESB','ADB','15:00', 80, 1350, 3600), ('SK604','TC-YLD','ADB','ESB','17:30', 80, 1350, 3600),
('SK701','TC-MAV','IST','LHR','08:15',245, 5400,14900), ('SK702','TC-MAV','LHR','IST','13:45',230, 5400,14900),
('SK703','TC-MAV','IST','BER','18:30',180, 4200,11900), ('SK704','TC-MAV','BER','IST','22:15',165, 4200,11900),
('SK801','TC-KNT','IST','CDG','07:45',225, 4900,13500), ('SK802','TC-KNT','CDG','IST','12:45',210, 4900,13500),
('SK803','TC-KNT','IST','FCO','17:30',165, 4100,11500), ('SK804','TC-KNT','FCO','IST','21:00',155, 4100,11500)
) t(UcusNo, Kuyruk, Kalkis, Varis, Saat, Sure, Eko, Bus)
JOIN dbo.Ucaklar u ON u.KuyrukNo = t.Kuyruk
JOIN dbo.Havalimanlari k ON k.Kod = t.Kalkis
JOIN dbo.Havalimanlari v ON v.Kod = t.Varis;
GO
EXEC dbo.sp_UcusUret 45;
GO
