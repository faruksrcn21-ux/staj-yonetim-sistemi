"""OCR'ın sık yaptığı hataları düzeltir.

1. Etiketler: Ek-16'daki basılı etiketler bellidir. OCR'ın okuduğu metin bir etikete çok benziyorsa
   ("ITELEFON NO" -> "/TELEFON NO") etiketin doğru yazılışı kullanılır. Backend etiketleri harfi
   harfine eşleştirdiği için bu önemlidir.
2. Değerler: sadece yanlış düzeltme riski olmayan kalıplar düzeltilir
   (rakam içindeki I/l/O, e-postadaki noktaların boşluk okunması, telefonun başındaki "+" işareti).
"""

import re
from difflib import SequenceMatcher

# Resmi Ek-16'daki ve ekibin örnek Ek-16'sındaki etiketler
LABELS = [
    "ÖĞRENCİNİN", "STAJ YAPILAN YERİN", "İŞVEREN VEYA YETKİLİNİN", "ÖĞRENCİNİN ONAYI", "STAJ DANIŞMANI ONAYI",
    "T.C. KİMLİK NO/ UYRUĞU", "BÖLÜMÜ", "ADI SOYADI", "DAHA ÖNCE YAPTIĞI", "STAJ GÜN SAYISI",
    "DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI", "DOĞUM TARİHİ", "ÖĞRETİM YILI", "ÖĞRENCİ NUMARASI",
    "E-POSTA ADRESİ", "/TELEFON NO", "E-POSTA ADRESİ /TELEFON NO", "İKAMETGÂH ADRESİ",
    "SAĞLIK YARDIM", "STATÜSÜ (*)", "SAĞLIK YARDIM STATÜSÜ (*)",
    "Yurtdışı Stajımı? (E/H)", "Hizmet Alanı", "Staj Başlama Tarihi", "Telefon No", "Staj Bitiş Tarihi",
    "Faks No", "Staj Gün Sayısı", "E-Posta Adresi", "Hafta Sonu Çalışılıyor mu? (E / H)", "Web Adresi",
    "Çalışan Sayısı", "Mühendis Sayısı", "Ücret Alıyor mu? (E / H)", "Adres Bilgisi",
    "Adı Soyadı", "Görev / Unvanı", "İmza / Kaşe",
]

# Bu kadar benzerse etiket sayılır. Kısa etiketlerde (ör. "Adı") yanlış eşleşme riski yüksek
# olduğu için onlar hiç düzeltilmez.
SIMILARITY = 0.82
MIN_LABEL_LENGTH = 7
# Uzun etiketlerde ("DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI") başka bir yazıyla karışma riski düşüktür,
# fotoğraftaki küçük basılı harfler daha çok bozulduğu için daha az benzerlik yeterli sayılır.
LONG_LABEL_LENGTH = 20
LONG_SIMILARITY = 0.75

_TR = str.maketrans("ıİğĞüÜşŞöÖçÇâÂîÎ", "iigguussoocc aaii".replace(" ", ""))


def _simple(text: str) -> str:
    text = text.translate(_TR).lower()
    return " ".join(re.sub(r"[^a-z0-9]+", " ", text).split())


_SIMPLE_LABELS = [(_simple(label), label) for label in LABELS]


def fix_label(text: str) -> str:
    simple = _simple(text)
    if len(simple) < MIN_LABEL_LENGTH:
        return text
    # Fotoğrafta küçük basılı etiketin boşlukları kaybolabilir: "DAINONCEYAPTIGISTNGUNSAYISI".
    # Bu yüzden boşluksuz hâller de karşılaştırılır.
    joined = simple.replace(" ", "")
    best, score = None, 0.0
    for simple_label, label in _SIMPLE_LABELS:
        joined_label = simple_label.replace(" ", "")
        if abs(len(joined_label) - len(joined)) > 0.3 * len(joined_label):
            continue
        ratio = max(SequenceMatcher(None, simple, simple_label).ratio(),
                    SequenceMatcher(None, joined, joined_label).ratio())
        if ratio > score:
            best, score, best_length = label, ratio, len(joined_label)
    if best is None:
        return text
    needed = LONG_SIMILARITY if best_length >= LONG_LABEL_LENGTH else SIMILARITY
    return best if score >= needed else text


_DIGIT_LOOKALIKES = str.maketrans({"I": "1", "l": "1", "|": "1", "O": "0", "o": "0"})
_PHONE_LIKE = re.compile(r"^\+?[\d\s/|IloO()-]+$")
_PHONE_LOOKALIKES = str.maketrans({"/": "1", "|": "1", "I": "1", "l": "1", "o": "0", "O": "0"})
_PHONE_PLUS = re.compile(r"(?<![\d+])4\s?(90[\s\d]{10,14})")
_PLUS_BETWEEN_DIGITS = re.compile(r"(?<=\d)\+(?=\d)")
_SHORT_PLUS_NUMBER = re.compile(r"^\+(\d{1,2})$")
_ACADEMIC_YEAR = re.compile(r"(?<![\d.])(20\d\d)\s*[-–—~_.]?\s*(20\d\d)(?![\d.])")


def fix_value(text: str) -> str:
    # Çoğu rakam olan kelimelerde I/l/O harfleri rakamdır: "I11" -> "111", "2O26" -> "2026"
    words = []
    for word in text.split(" "):
        digits = sum(ch.isdigit() for ch in word)
        words.append(word.translate(_DIGIT_LOOKALIKES) if digits and digits >= len(word) / 2 else word)
    text = " ".join(words)

    # El yazısında üstü açık "4" çoğunlukla "+" okunur: "123+5678950" -> "12345678950", "+0" -> "40".
    # Telefonun başındaki "+" (önünde rakam yok, arkasında uzun numara var) etkilenmez.
    text = _PLUS_BETWEEN_DIGITS.sub("4", text)
    text = _SHORT_PLUS_NUMBER.sub(r"4\1", text)

    # Telefonun başındaki "+" çoğunlukla "4" okunur: "490 262 000 11 22" -> "+90 262 000 11 22"
    text = _PHONE_PLUS.sub(r"+\1", text)

    # Fotoğrafta telefondaki "1" çoğunlukla "/" okunur: "+90 555 //1 22 33" -> "+90 555 111 22 33".
    # Yalnızca telefon görünümlü değerde yapılır; "01/02/2003" gibi tarihler (8 rakam) değişmez.
    if _PHONE_LIKE.match(text) and sum(ch.isdigit() for ch in text) >= 9:
        text = text.translate(_PHONE_LOOKALIKES)

    # Öğretim yılındaki tire el yazısında kaybolur: "20262027 Yaz" -> "2026-2027 Yaz".
    # Yalnız ardışık iki yıl düzeltilir; tarih ve numaralar buna uymaz.
    text = _ACADEMIC_YEAR.sub(
        lambda m: f"{m[1]}-{m[2]}" if int(m[2]) == int(m[1]) + 1 else m[0], text)

    # E-postada noktalar boşluk okunabilir: "ali.veli@ogr kocaeli edu.tr" -> "ali.veli@ogr.kocaeli.edu.tr"
    if "@" in text:
        text = re.sub(r"\s*@\s*", "@", text)   # "ik @ornekyazilim.com"
        text = re.sub(r"(@[\w.-]+)((?:\s+\.?[a-z][\w-]*)+)",
                      lambda m: m.group(1) + "".join("." + p.lstrip(".") for p in m.group(2).split()),
                      text)
    return text


def fix(text: str) -> str:
    fixed = fix_label(text)
    return fixed if fixed != text else fix_value(text)
