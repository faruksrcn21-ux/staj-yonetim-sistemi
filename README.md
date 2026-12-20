# Staj Evrak Doğrulama ve Yönetim Sistemi

Kocaeli Üniversitesi Programlama Laboratuvarı III dersi projesi. Öğrenciler Ek-16 belgesini yükler ve bilgilerini forma girer. Sistem belgeyi okur; girilen bilgileri belgeyle ve admin'in yüklediği test veri setiyle karşılaştırıp belgenin teslime hazır olup olmadığını gösterir.

## Kurulum ve Çalıştırma

### Gereksinimler

- .NET 10 SDK
- Python 3.11+ (OCR servisi için)
- Herhangi bir tarayıcı

### 1. Gizli ayarlar (.env)

JWT anahtarı ve admin şifresi repoda tutulmaz. `backend/StajEvrak.Api/.env.example` dosyasını aynı klasöre `.env` adıyla kopyalayıp doldurun:

```
Jwt__Key=<en az 32 karakterlik rastgele bir metin>
AdminSeed__Username=admin
AdminSeed__Email=admin@staj.local
AdminSeed__Password=<admin şifresi>
```

### 2. Backend

```
cd backend/StajEvrak.Api
dotnet run
```

API `http://localhost:5062` adresinde çalışır. İlk açılışta SQLite veritabanı ve tablolar otomatik oluşturulur, `.env`'deki bilgilerle admin hesabı açılır.

### 3. OCR servisi (görüntü işleme API'si)

Fotoğraf (`.jpg`, `.jpeg`, `.png`) ve taranmış PDF'leri okur. İlk kurulum (bir kez, `ocr-service` klasöründe):

```
cd ocr-service
python -m venv .venv
.venv\Scripts\python -m pip install torch torchvision --index-url https://download.pytorch.org/whl/cpu
.venv\Scripts\python -m pip install -r requirements.txt
```

Çalıştırma:

```
.venv\Scripts\python -m uvicorn app:app --port 8000
```

İlk çalıştırmada EasyOCR modellerini (yaklaşık 100 MB) indirir. Servis kapalıysa backend çökmez; görsel belge "okunamadı" notuyla admin incelemesine düşer. Ayrıntılar: `ocr-service/README.md`.

### 4. Frontend

`frontend/` klasörünü bir yerel sunucuyla açın. Örneğin:

- VS Code'da Live Server eklentisiyle `frontend/index.html`, ya da
- `cd frontend` ve `python -m http.server 5500`, ardından `http://localhost:5500`

Frontend `frontend/app.js` içindeki `API_BASE` adresine bağlanır. Backend olmadan arayüzü denemek için aynı dosyada `USE_MOCK: true` yapılabilir.

## Kullanım

1. Admin girişi yapın ve **Test veri seti** sekmesinden `ornek-veriler/test_veri_seti.xlsx` (veya `.csv`) dosyasını yükleyin.
2. Çıkış yapıp **Kayıt ol** sekmesinden öğrenci hesabı açın. E-posta, veri setindeki öğrencinin e-postası olmalıdır; öğrencinin bilgileri bu e-postayla eşleştirilir.
3. Öğrenci olarak **Evrak Yükle** ile Ek-16 belgesini yükleyin. Belge arka planda okunur (fotoğrafta ~15 sn), liste kendini yeniler. Ardından **Bilgilerimi gir** ile bilgilerinizi girin; sonraki belgelerde form son girilen bilgilerle dolu açılır.
   - `ornek_ek16_ali_veli_uyumlu.docx` / `.pdf`: bilgiler uyuşur, belge **İnceleniyor** ve teslime hazırdır.
   - `ornek_ek16_ali_veli_uyusmazlik.docx`: öğrenci no, telefon ve sağlık statüsü farklıdır, belge **Hatalı / Eksik** olur ve uyuşmayan alanlar listelenir. **Dosyayı yeniden yükle** ile düzeltilmiş belge yüklenebilir; girilen bilgiler korunur.
   - `ornek_ek16_elyazisi_*.jpg`: el yazısıyla doldurulmuş belge OCR servisiyle okunur; imza, kaşe ve onay kısımları da kontrol edilir.
4. Admin belgeyi inceler, **Dosyayı aç** ile yüklenen dosyayı görür ve onaylar. Belge **Tamamlandı** sekmesine geçer; öğrenci artık değiştiremez ve silemez. Tamamlanan belgelerden **Ek-17** Excel dosyası oluşturulabilir.

## Belge Statü Akışı

```
Yüklendi > İnceleniyor > Hatalı / Eksik > (düzeltilip yeniden yüklenir) > Onaylandı > Tamamlandı
```

- Yüklenen belge okunur ve karşılaştırılır. Uyuşmazlık yoksa İnceleniyor olur ve admin onayını bekler; varsa Hatalı / Eksik olur.
- Admin onaylayınca belge Tamamlandı olur. Tamamlandı belgeyi öğrenci değiştiremez ve silemez; admin güncelleyip silebilir.
- Kabul edilen formatlar: `.doc`, `.docx`, `.pdf`, `.jpeg`, `.jpg`, `.png`. Word ve metinli PDF doğrudan okunur; fotoğraf ve taranmış PDF OCR servisiyle okunur. Belge okunamazsa girilen bilgiler sadece veri setiyle karşılaştırılır ve belgeyi admin inceler.

## Proje Yapısı

```
backend/
├── StajEvrak.slnx
├── dotnet-tools.json
└── StajEvrak.Api/
    ├── Controllers/     API uç noktaları: Auth, Documents, DocumentUpload, ManualData,
    │                    AdminDocuments, AdminDataset, Ek17, StajGunleri, RoleCheck
    ├── Models/          Varlıklar: BaseUser, Student, Admin, Document, DocumentStatus,
    │                    DocumentAccess, AdminTestDataset, LoginLog, RevokedToken, Roles
    ├── Services/        İş mantığı: Auth, Jwt, BCrypt şifre hash'leme, Document,
    │                    DocumentUpload, DatasetImport, StudentDatasetMatcher,
    │                    UploadedFileValidator
    ├── Comparison/      Ek-16 alanlarını okuma ve karşılaştırma
    ├── Parsing/         Belge okuyucuları: DOCX, eski DOC, PDF, görsel, factory
    ├── Ocr/             OCR servisine bağlanan istemci ve OCR sonucu modeli
    ├── Processing/      Arka planda analiz kuyruğu ve çalışanı
    ├── Validation/      Doğrulama kuralları (reflection ile otomatik kaydedilir)
    ├── StajGunleri/     Staj günü hesaplama ve resmi tatiller
    ├── Ek17/            Ek-17 Excel üretimi (resmi şablon)
    ├── Readers/         Veri seti okuyucuları: CSV, Excel, factory
    ├── Repositories/    Veritabanı erişimi: Document, TestDataset
    ├── Storage/         Yüklenen dosyaların saklanması
    ├── Data/            AppDbContext, migration'lar, admin seed
    ├── Dtos/            İstek ve yanıt modelleri
    └── Extensions/      Servis kayıtları (modüller)
ocr-service/             Görüntü işleme API'si (Python, FastAPI, EasyOCR, OpenCV): sayfa düzeltme,
                         imza/kaşe/onay tespiti, el yazısı rakam ağı (PyTorch)
frontend/                Giriş, öğrenci ve admin sayfaları (HTML, CSS, JS)
ornek-veriler/           Demo için test veri seti ve örnek belgeler
```

## Örnek veriler (`ornek-veriler/`)

| Dosya | Açıklama |
|---|---|
| `test_veri_seti.csv`, `test_veri_seti.xlsx` | 12 sütunlu test veri seti, 8 öğrenci (biri yabancı uyruklu) |
| `test_veri_seti_hatali_satirlar.csv` | 3 hatalı, 1 doğru satır; içe aktarmadaki satır uyarılarını gösterir |
| `ornek_ek16_ali_veli_uyumlu.docx` / `.pdf` | Veri setiyle uyumlu, kurallardan geçen belge (kaşe ve imzalı) |
| `ornek_ek16_ali_veli_uyusmazlik.docx` | Veri setiyle uyuşmayan belge (öğrenci no, telefon, sağlık statüsü) |
| `ornek_ek16_ali_veli_kural_hatali.docx` | Kurallara takılan belge (yarıyıl yok, 30 gün kuralı, gün sayısı, eksik telefon, boş adres, mühendis sayısı, dolu onay) |
| `ornek_ek16_elyazisi_uyumlu.jpg`, `ornek_ek16_elyazisi_hatali.jpg` | Elle doldurulmuş formun telefonla çekilmiş hali (OCR testi; el yazısı ve fotoğraf simülasyondur) |

Belgeler resmi Ek-16 şablonu (`sablonlar/ek16_staj_formu.docx`) doldurularak hazırlandı. Staj tarihleri 2026-2027 öğretim yılı içindedir; 30 gün kuralı yükleme gününe göre işlediği için uyumlu belge 1 Haziran 2027'ye kadar yüklenmelidir. Bilgiler uydurmadır.

## Teknolojiler

- **Backend:** C# + ASP.NET Core Web API (.NET 10)
- **Veritabanı:** SQLite + Entity Framework Core
- **Kimlik doğrulama:** JWT (rol token içinde), şifreler BCrypt ile hash'lenir
- **Belge okuma:** PdfPig (PDF), DocumentFormat.OpenXml (Word); veri seti: CsvHelper, ClosedXML
- **Görüntü işleme / OCR:** Python, FastAPI, EasyOCR, OpenCV, PyTorch (el yazısı rakamlar için MNIST ile eğitilmiş küçük CNN)
- **Ek-17:** ClosedXML ile resmi Excel şablonu doldurulur
- **Frontend:** Saf HTML, CSS ve JavaScript

## Ekip Görev Dağılımı

1. Geliştirici: veritabanı, kimlik doğrulama, yetkilendirme ve güvenlik
2. Geliştirici: evrak yükleme, belge okuma, veri karşılaştırma ve test veri seti
3. Geliştirici: arayüz, rapor ve diyagramlar
