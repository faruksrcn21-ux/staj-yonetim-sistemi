# OCR servisi (görüntü işleme API'si)

Ek-16 fotoğrafını (jpeg, png) veya taranmış PDF'ini okur. Backend yüklenen görseli bu servise gönderir.

## Kurulum (bir kez, `ocr-service` klasöründe)

```
python -m venv .venv
.venv\Scripts\python -m pip install torch torchvision --index-url https://download.pytorch.org/whl/cpu
.venv\Scripts\python -m pip install -r requirements.txt
```

İlk çalıştırmada EasyOCR modellerini (yaklaşık 100 MB) kendisi indirir.

## Çalıştırma

```
.venv\Scripts\python -m uvicorn app:app --port 8000
```

Servis kapalıysa backend çökmez; görsel belge "okunamadı" notuyla admin incelemesine düşer.

## Uç noktalar

- `GET /health`: servis ayakta mı.
- `POST /analyze`: form alanı `file`. Cevap biçimi plan belgesinin 5.2 bölümündeki gibidir:
  `readable`, `reason`, `lines`, `cells` (`text`, `x`, `y`; A4 nokta ölçeğinde), `sections`, `checkboxes`.

## Dosyalar

- `page.py`: PDF'i resme çevirir, eğik fotoğrafı düzleştirir.
- `segment.py`: yazı kutularını OpenCV ile bulur (tablo çizgileri silinir, harfler birleştirilir).
- `ocr_engine.py`: kutuların içindeki yazıyı EasyOCR ile okur.
- `textfix.py`: OCR hatalarını düzeltir (etiketler bilinen Ek-16 etiketlerine, boşlukları kaybolmuş etiketler
  de; telefon/e-posta değerleri; tiresi kaybolmuş öğretim yılı "20262027" -> "2026-2027").
- `digits.py`: TC, öğrenci no, tarih, telefon ve sayı alanlarını yeniden okur. İlk okuma alana uygun değilse
  (geçersiz tarih, sağlaması tutmayan TC, harf karışmış numara) önce el yazısı rakam ağı, o da olmazsa
  yalnız rakama izin verilen EasyOCR denenir. Tarih/telefonu backend'in beklediği biçime getirir.
  E/H sorularının (yurt dışı, hafta sonu, ücret) cevabını da yalnız E ya da H olarak okur ("4" -> "H").
- `handdigits.py`: el yazısı rakamları tek tek ayırıp MNIST ile eğitilmiş küçük bir sinir ağıyla okur
  (EasyOCR halkalı "2"yi "8"/"Q" okuyor). Model `models/digit_cnn.pt` (~2 MB); yeniden eğitmek için
  `tools/train_digits.py`.
- `layout.py`: kutuları tablo satırlarına oturtup backend'in beklediği hücrelere çevirir.
- `sections.py`: işaret kutuları (☒/☐), işveren imza/kaşe ve öğrenci/danışman onay bölümleri.

## Bilinen sınırlar

- El yazısı okunur ama basılı yazıya göre daha çok hata yapar; adres gibi serbest metinlerde harf hataları kalabilir.
- Kaşenin üzerinden geçen bir imza çizgisi kaşe çerçevesiyle birleşirse imza ayrıca sayılmayabilir.
- İşlemcide bir sayfa yaklaşık 6-12 saniye sürer.
