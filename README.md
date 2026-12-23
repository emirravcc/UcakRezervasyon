# Gökyüzü – Uçak Rezervasyon Otomasyonu

C# (.NET 10, WPF) ve Microsoft SQL Server ile geliştirilmiş masaüstü uçak bileti rezervasyon sistemi.

![Uçuş arama](docs/ekranlar/03_ucus_ara.png)

## Özellikler

**Yolcu:** KVKK aydınlatmalı kayıt ve giriş, kimlik doğrulamalı şifre yenileme, gün gün fiyat şeridiyle uçuş arama, tek yön veya gidiş-dönüş bilet, görsel koltuk seçimi, bagaj ve yemek seçimi, puanla ödeme, 1-6 yolculu rezervasyon, taksitli ödeme simülasyonu, QR kodlu PDF bilet, check-in, iade oranlı iptal, geçmiş uçuşların yıllara göre listelendiği, yıldız ve yorumla değerlendirildiği Seyahatlerim sayfası, haritada canlı uçuş takibi, havalimanından şehre servis saatleri.

**Profil:** doğum tarihi ve otomatik yaş, cinsiyet, T.C. kimlik no, şehir, koltuk tercihi, acil durum kişisi, üyelik seviyesi, uçuş istatistikleri; bilgiler bilet alırken forma aktarılır.

**Yönetici:** gösterge paneli, uçuş/uçak/havalimanı yönetimi, rezervasyon arama ve iptal, kullanıcı yönetimi, uçuş değerlendirmeleri ve uçak modeli ortalamaları, PDF yolcu listesi ve gelir raporu.

## Çalıştırma

Gerekli: Windows 10/11 ve SQL Server (Express yeterli). Kaynaktan derlemek için .NET 10 SDK.

```powershell
dotnet run --project src/UcakRezervasyon
```

Veritabanı (`UcakRezervasyonDB`) ilk açılışta otomatik kurulur. Uygulama `.\SQLEXPRESS`, yerel varsayılan sunucu ve LocalDB'yi sırayla dener; farklı bir sunucu için giriş ekranındaki **Veritabanı ayarları** kullanılır.

| Hesap | E-posta | Şifre |
|---|---|---|
| Yönetici | emir@gokyuzu.com | Gokyuzu2026! |
| Yolcu (örnek veriyle) | yolcu@gokyuzu.com | Yolcu123 |

Ödeme gerçek değildir; deneme kartı `4242 4242 4242 4242`, ileri bir tarih ve herhangi bir 3 haneli CVV ile çalışır.

## Proje yapısı

| Klasör | İçerik |
|---|---|
| `src/UcakRezervasyon/Modeller` | Varlık sınıfları; soyut `Kullanici` → `Yonetici`, `Musteri` |
| `src/UcakRezervasyon/Veri` | ADO.NET veri erişimi; soyut `Depo<T>` ve alt sınıfları, veritabanı kurucusu |
| `src/UcakRezervasyon/Servisler` | Doğrulama, şifre özetleme, oturum, ayarlar, hata mesajları |
| `src/UcakRezervasyon/Belgeler` | PDF çıktıları; soyut `PdfBelge` ve üç belge |
| `src/UcakRezervasyon/Arayuz` | WPF ekranları; ortak davranış soyut `Sayfa` sınıfında |
| `src/UcakRezervasyon/Veritabani` | Tablo, görünüm, saklı yordam, tetikleyici ve başlangıç verisi betikleri |
| `tests` | Birim ve veritabanı testleri |
| `araclar/EkranGoruntusu` | Ekranları gezip görüntülerini alan yardımcı araç |

## İş kuralları

- Bir koltuk bir uçuşta yalnızca bir kez satılır (transaction + kilit + filtreli benzersiz indeks).
- Fiyat kalkışa yaklaştıkça artar: aynı gün x2,20 · 1 gün x1,70 · 2-3 gün x1,40 · 4-7 gün x1,20 · 8-14 gün x1,00 · 15-30 gün x0,90 · sonrası x0,80. 30 Aralık - 2 Ocak arası ek %25.
- 1 ve 3 taksit vade farksızdır; 6 taksit %6, 9 taksit %10, 12 taksit %14. Vade farkı bilet gelirine ve iadeye katılmaz.
- Gidiş-dönüşte iki bilet tek işlemde satılır; biri satılamazsa ikisi de satılmaz. Dönüş ters yönde ve gidiş indikten sonra olmalıdır. Yönler ayrı ayrı iptal edilir.
- Tamamlanan uçuşta ödenen her 10 TL 1 puan kazandırır. 1 puan = 1 TL; tutarın en fazla yarısı puanla ödenir. İptalde kullanılan puan geri döner. Puan harcamak üyelik seviyesini düşürmez.
- Bagaj ve yemek yolcu ve uçuş başına seçilir, toplama ve iadeye dahildir.
- Yalnızca tamamlanan uçuş değerlendirilir (1-5 yıldız ve isteğe bağlı yorum); sonradan değiştirilebilir.
- Doluluk %50'yi geçince fiyat %15, %80'i geçince %30 artar.
- İptal iadesi: 24 saatten fazla %90, 2-24 saat %50, 2 saatten az %0. Uçuşu havayolu iptal ederse %100.
- Check-in kalkıştan 24 saat önce açılır, 1 saat önce kapanır; sonrasında iptal yapılamaz.
- Bir uçak aynı anda iki seferde olamaz (tetikleyici).
- Bütün saatler Türkiye saatidir.

## Bilinen sınırlar

- "Oturumu açık tut" kutusu görseldir, henüz etkin değildir.
- "Şifremi unuttum" e-posta göndermez; e-posta, T.C. kimlik no ve telefon eşleşmesiyle doğrular. Bu bilgileri bilen biri şifreyi değiştirebilir.
- Canlı takipteki konumlar gerçek radar verisi değildir; uçuş tarifesinden hesaplanır.
- Servis saatleri örnek tarifedir; firmaların resmî saatleri değildir.
- Harita verisi: [Natural Earth](https://www.naturalearthdata.com) (kamu malı), [world-atlas](https://github.com/topojson/world-atlas) paketi üzerinden.

## Test

```powershell
dotnet test tests/UcakRezervasyon.Testler
```

Veritabanı testleri geçici bir veritabanı kurar ve bitince siler.

## Kurulum dosyası (.exe)

```powershell
dotnet publish src/UcakRezervasyon -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o yayin
ISCC kurulum\kurulum.iss
```

Çıktı: `kurulum\cikti\GokyuzuKurulum.exe` (Inno Setup 6 gerekir).
