"""Sayı alanlarını (TC, öğrenci no, tarih, telefon, gün/kişi sayısı) yalnız rakamla yeniden okur.

EasyOCR el yazısı rakamları sık sık harf sanar: "2" -> "Q"/"a", "1" -> "l"/"/", "0" -> "o".
Ek-16'da bu alanların etiketi bellidir. Etiketin sağındaki değer hücresi bulunur, içindeki yazılar
izin verilen karakterlerle (allowlist) bir daha okunur; okuyucu harf seçemediği için en yakın rakamı verir.

Değer hücresi tablo çizgilerinden bulunur; çizgi bulunamazsa etiketle aynı satırdaki yazılar alınır.

Her değer için sırayla:
  1. İlk okuma temiz ve alana uygunsa (geçerli tarih, sağlaması tutan TC, +90 telefon) aynen kalır.
  2. Değilse el yazısı rakam ağı (handdigits.py) okur; sonuç güvenli ve alana uygunsa o alınır.
  3. O da olmazsa EasyOCR yalnız rakama izin verilerek bir daha okur.

E/H sorularının (yurt dışı, hafta sonu, ücret) cevabı da aynı yolla yalnız E ya da H olarak okunur.
"""

import re

import cv2
import numpy as np

import handdigits
from ocr_engine import PADDING, TextBox, reader
from textfix import LABELS, _simple, fix_value

DIGITS = "0123456789"
DATE = DIGITS + ".-/"
PHONE = DIGITS + "+"

# Etiket -> alanın türü. Öğrencinin "E-POSTA ADRESİ /TELEFON NO" hücresinde e-posta da olduğu için
# orada sadece rakam görünümlü yazılar okunur (bkz. _looks_numeric).
FIELDS = {
    "T.C. KİMLİK NO/ UYRUĞU": "tc",
    "ÖĞRENCİ NUMARASI": "number",
    "DOĞUM TARİHİ": "date",
    "DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI": "number",
    "E-POSTA ADRESİ /TELEFON NO": "phone",
    "Staj Başlama Tarihi": "date",
    "Staj Bitiş Tarihi": "date",
    "Staj Gün Sayısı": "number",
    "Telefon No": "phone",
    "/TELEFON NO": "phone",
    "Faks No": "phone",
    "Çalışan Sayısı": "number",
    "Mühendis Sayısı": "number",
    # E/H soruları: el yazısı "H" sık sık "4" okunur, burada yalnız E ve H harflerine izin verilir
    "Yurtdışı Stajımı? (E/H)": "yesno",
    "Hafta Sonu Çalışılıyor mu? (E / H)": "yesno",
    "Ücret Alıyor mu? (E / H)": "yesno",
}
YES_NO = "EH"
ALLOWED = {"tc": DIGITS, "number": DIGITS, "date": DATE, "phone": PHONE, "yesno": YES_NO}
_FIELDS = {_simple(label): kind for label, kind in FIELDS.items()}
_LABELS = {_simple(label) for label in LABELS}

# Rakama benzeyen harfler: el yazısı rakam bunlardan biri olarak okunmuş olabilir.
_LOOKALIKES = set("0123456789.-/+()| oOQqaIlLiSsBbZzGgTtDA")

# Değer hücresine geçerken etiket hücresinin sağ çizgisinin üzerinden atlanan mesafe (piksel)
LINE_STEP = 10

# El yazısı rakam ağının sonucu, en az güvenli rakamı bu kadar emin değilse kullanılmaz
HAND_MIN_CONFIDENCE = 0.5


def reread(page, boxes: list[TextBox]) -> int:
    """Sayı alanlarındaki yazıları rakamla yeniden okunmuş hâliyle değiştirir; kaç yazı değişti.

    Aynı satırda birkaç kutuya bölünmüş değer ("+90 262 0oo" + "33 44") tek parça okunur,
    fazla kutular listeden çıkarılır.
    """
    gray = cv2.cvtColor(page.image, cv2.COLOR_BGR2GRAY) if page.image.ndim == 3 else page.image
    changed = 0
    for label in list(boxes):
        kind = _FIELDS.get(_simple(label.text))
        if kind is None:
            continue
        cell, values = _values_of(page, boxes, label)
        if kind == "yesno":
            changed += _reread_yes_no(gray, values)
            continue
        for line in _lines(values):
            old = " ".join(b.text for b in line)
            if not _looks_numeric(old, strict=kind == "phone"):
                continue   # ör. öğrencinin e-postası ya da uyruk yazısı
            box = _merge(line, boxes)
            clean = _is_clean(old, kind)
            if clean and _plausible(_tidy(old, kind), kind):
                # doğru okunmuş, sadece biçim: "01 .07 2027" -> "01.07.2027"
                box.text = _tidy(old, kind) + (_nationality(old) if kind == "tc" else "")
                continue
            suffix = _nationality(old) if kind == "tc" else ""

            text, confidence = _read_hand(page, box, cell, kind)
            if confidence >= HAND_MIN_CONFIDENCE and _plausible(text, kind):
                box.text, box.confidence = text + suffix, confidence
                changed += 1
                continue

            text, confidence = _read(gray, box, ALLOWED[kind])
            text = _tidy(text, kind) + suffix
            if text and _digits(text) != _digits(old) \
                    and _better(old, box.confidence, text, confidence, ALLOWED[kind]):
                box.text, box.confidence = text, confidence
                changed += 1
            else:
                box.text = _tidy(old, kind) + suffix if clean else old
    return changed


def _reread_yes_no(gray: np.ndarray, values: list[TextBox]) -> int:
    """E/H hücresindeki tek harflik yazıyı yalnız E ya da H olarak okur ("4" -> "H")."""
    changed = 0
    for box in values:
        compact = box.text.replace(" ", "")
        if compact.upper() in ("E", "H"):
            box.text = compact.upper()
        elif 0 < len(compact) <= 2:
            text, confidence = _read(gray, box, YES_NO)
            if text in ("E", "H"):
                box.text, box.confidence = text, confidence
                changed += 1
    return changed


def _lines(values: list[TextBox]) -> list[list[TextBox]]:
    """Değer kutularını satırlara ayırır (öğrencinin hücresinde e-posta ve telefon alt alta)."""
    lines: list[list[TextBox]] = []
    for box in sorted(values, key=lambda b: b.top):
        line = lines[-1] if lines else None
        if line and min(box.bottom, max(b.bottom for b in line)) - max(box.top, min(b.top for b in line)) \
                > 0.5 * min(box.height, min(b.height for b in line)):
            line.append(box)
        else:
            lines.append([box])
    return [sorted(line, key=lambda b: b.left) for line in lines]


def _merge(line: list[TextBox], boxes: list[TextBox]) -> TextBox:
    first = line[0]
    for other in line[1:]:
        first.left, first.top = min(first.left, other.left), min(first.top, other.top)
        first.right, first.bottom = max(first.right, other.right), max(first.bottom, other.bottom)
        first.confidence = min(first.confidence, other.confidence)
        boxes.remove(other)
    return first


def _read_hand(page, box: TextBox, cell, kind: str) -> tuple[str, float]:
    """El yazısı rakam ağıyla okur. Hücre biliniyorsa yazının taşmış ucu da alınsın diye satır hücre boyunca okunur."""
    if not handdigits.available():
        return "", 0.0
    left, right = (cell[0] + 2, cell[2] - 2) if cell else (box.left - PADDING, box.right + PADDING)
    text, confidence = handdigits.read(page.text_ink, (left, box.top, right, box.bottom))
    return _tidy(text, kind), confidence


def _values_of(page, boxes: list[TextBox], label: TextBox):
    """(değer hücresi ya da None, değer kutuları)"""
    cy = int((label.top + label.bottom) / 2)
    label_cell = page.cell_around(int((label.left + label.right) / 2), cy)
    if label_cell is not None:
        cell = page.cell_around(label_cell[2] + 3 + LINE_STEP, cy)
        if cell is not None and cell[2] - cell[0] > label.height:
            return cell, [b for b in boxes if b is not label and _center_in(b, cell) and not _is_label(b)]

    # Çizgi yok: etiketle aynı satırda, sağındaki ilk etikete kadar olan yazılar
    margin = label.height * 0.6
    row = sorted((b for b in boxes if b.left > label.right
                  and label.top - margin <= (b.top + b.bottom) / 2 <= label.bottom + margin),
                 key=lambda b: b.left)
    values = []
    for box in row:
        if _is_label(box):
            break
        values.append(box)
    return None, values


def _read(gray: np.ndarray, box: TextBox, allow: str) -> tuple[str, float]:
    height, width = gray.shape
    region = [max(0, int(box.left) - PADDING), min(width, int(box.right) + PADDING),
              max(0, int(box.top) - PADDING), min(height, int(box.bottom) + PADDING)]
    results = reader().recognize(gray, horizontal_list=[region], free_list=[], allowlist=allow)
    if not results:
        return "", 0.0
    _, text, confidence = results[0]
    return text.strip(), float(confidence)


def _tidy(text: str, kind: str) -> str:
    digits = _digits(text)
    if kind == "date":
        # "01-02-2003", "01 .07 2027", "01072027" -> "01.07.2027" (backend noktalı biçimi okur)
        return f"{digits[:2]}.{digits[2:4]}.{digits[4:]}" if len(digits) == 8 else text
    if kind == "phone":
        return _phone(text, digits)
    # TC kimlik / yabancı kimlik numarası 11 hanedir; arkasındaki "/ TC" (uyruk) rakam okunmuş olabilir.
    return digits[:11] if kind == "tc" and len(digits) > 11 else digits


def _is_clean(text: str, kind: str) -> bool:
    """İlk okuma zaten doğru görünüyor mu? (basılı ya da düzgün yazılmış değer yeniden okunup bozulmasın)"""
    tidy = _tidy(text, kind)
    compact = text.replace(" ", "")
    if kind == "date":
        return bool(re.fullmatch(r"\d{2}\.\d{2}\.\d{4}", tidy)) and all(ch in DATE for ch in compact)
    if kind == "phone":
        return bool(re.fullmatch(r"\+90 \d{3} \d{3} \d{2} \d{2}", tidy))
    if kind == "tc":
        return len(tidy) == 11 and compact.startswith(tidy)   # "12345678950 / TC"
    return compact.isdigit()


def _phone(text: str, digits: str) -> str:
    """Türkiye numarasıysa "+90 262 000 11 22" biçimine getirir. Baştaki "+" el yazısında 1/4/7 okunur."""
    if len(digits) == 13 and digits[1:3] == "90":
        digits = digits[1:]
    if len(digits) == 11 and digits[0] == "0":
        digits = "9" + digits
    if len(digits) == 12 and digits.startswith("90"):
        d = digits[2:]
        return f"+90 {d[:3]} {d[3:6]} {d[6:8]} {d[8:]}"
    return fix_value(" ".join(text.split()))


def _nationality(text: str) -> str:
    """TC hücresindeki "/ T.C." (uyruk) kısmı; backend uyruğu buradan okur."""
    if "/" not in text:
        return ""
    nationality = text.split("/", 1)[1].strip()
    # El yazısında "T.C" sık sık "1 C", "IC", "T C" okunur.
    if re.fullmatch(r"[T1Il|]\W*C\W*", nationality, re.IGNORECASE):
        nationality = "T.C."
    return " / " + nationality


def _digits(text: str) -> str:
    return re.sub(r"\D", "", text)


def _plausible(text: str, kind: str) -> bool:
    """Değer alana uygun mu? Yanlış okunmuş rakamlar çoğunlukla bu kontrolden geçemez."""
    if kind == "date":
        match = re.fullmatch(r"(\d{2})\.(\d{2})\.(\d{4})", text)
        return bool(match) and 1 <= int(match[1]) <= 31 and 1 <= int(match[2]) <= 12 \
            and 1950 <= int(match[3]) <= 2100
    if kind == "phone":
        return bool(re.fullmatch(r"\+90 \d{3} \d{3} \d{2} \d{2}", text))
    if kind == "tc":
        return _tc_checksum(text)
    return text.isdigit() and len(text) <= 11


def _tc_checksum(text: str) -> bool:
    """T.C. kimlik / yabancı kimlik numarasının (11 hane) son iki hanesi ilk dokuzundan hesaplanır."""
    if not re.fullmatch(r"[1-9]\d{10}", text):
        return False
    d = [int(ch) for ch in text]
    tenth = ((d[0] + d[2] + d[4] + d[6] + d[8]) * 7 - (d[1] + d[3] + d[5] + d[7])) % 10
    return d[9] == tenth and d[10] == sum(d[:10]) % 10


def _better(old: str, old_confidence: float, text: str, confidence: float, allow: str) -> bool:
    """Eski metin izinli karakterlerden oluşuyorsa (yanlış ama rakam) yenisi daha emin olmalı."""
    compact = old.replace(" ", "")
    if any(ch not in allow for ch in compact):
        return True
    return confidence > old_confidence


def _looks_numeric(text: str, strict: bool) -> bool:
    """Yazı rakamın yanlış okunmuşu olabilir mi? ("QIoQLaQl" evet, "SURİYE" hayır)

    Telefon hücresinde e-posta da olabildiği için orada en az üç gerçek rakam aranır.
    """
    compact = text.replace(" ", "")
    if not compact or "@" in compact:
        return False
    ratio = sum(ch in _LOOKALIKES for ch in compact) / len(compact)
    if strict:
        return sum(ch.isdigit() for ch in compact) >= 3 and ratio >= 0.8
    return ratio >= 0.6


def _is_label(box: TextBox) -> bool:
    return _simple(box.text) in _LABELS


def _center_in(box: TextBox, region) -> bool:
    left, top, right, bottom = region
    cx, cy = (box.left + box.right) / 2, (box.top + box.bottom) / 2
    return left <= cx <= right and top <= cy <= bottom
