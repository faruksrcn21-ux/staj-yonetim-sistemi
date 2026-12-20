"""İmza, kaşe, onay bölümleri ve işaret kutuları (plan belgesi 5.2: sections, checkboxes).

Resmi Ek-16'da:
  - "İmza / Kaşe" işveren tablosunun sağında birleştirilmiş bir hücredir; yazının sağı imza ve kaşe yeridir.
  - "ÖĞRENCİNİN ONAYI" ve "STAJ DANIŞMANI ONAYI" başlıklarının altındaki kutular boş kalmalıdır
    (içlerinde sadece basılı metin olmalı: açıklama, "Tarih:", "İmza:", "Adı:", "Soyadı:").
  - Sağlık yardım statüsü "1-☐ ... 6-☐" kutularından biri işaretlenir.

Hücrelerin sınırları tablo çizgilerinden bulunur; hücredeki mürekkep basılı yazıdan ayrılarak ölçülür.
Bunlar sezgisel kontrollerdir; sonuçlar güven değeriyle döner ve son kararı admin verir.
"""

import re
from difflib import SequenceMatcher

import cv2
import numpy as np

import segment
from ocr_engine import TextBox
from textfix import _simple

# Onay kutularındaki basılı metnin kelimeleri; bunlardan oluşan yazı "doldurulmuş" sayılmaz.
_TEMPLATE_TEXT = (
    "Belge üzerindeki bilgilerin doğru olduğunu bildirir, staj yapacağım firmanın iş yeri kurallarına "
    "uyacağımı, öğrencilik sıfatına yakışmayan hiçbir eylem ve fiilde bulunmayacağıma, üniversitem ve "
    "fakültem adına iyi bir çalışma sergileyeceğimi arz ederim Tarih İmza Adı Soyadı"
)
_TEMPLATE_WORDS = set(_simple(_TEMPLATE_TEXT).split())

_CHECKBOX_LABEL = re.compile(r"^\s*([1-6])\s*[-–.]")
_YES_NO = {"yurtdisi": "yurtdisi staji", "haftaSonuCalisiliyor": "hafta sonu calisiliyor",
           "ucretAliyor": "ucret aliyor"}


class Page:
    """Sayfanın mürekkep ve çizgi maskeleri; bölüm tespitleri bunları ortak kullanır."""

    def __init__(self, image: np.ndarray):
        self.image = image
        self.ink = segment.ink_mask(image)
        self.horizontal, self.vertical = segment.line_masks(self.ink)
        lines = cv2.dilate(self.horizontal | self.vertical, np.ones((3, 3), np.uint8))
        self.text_ink = cv2.bitwise_and(self.ink, cv2.bitwise_not(lines))

    def cell_around(self, x: int, y: int):
        """(x, y) noktasını çevreleyen tablo hücresi: (sol, üst, sağ, alt). Çizgi bulunamazsa None."""
        height, width = self.ink.shape
        x, y = min(max(x, 0), width - 1), min(max(y, 0), height - 1)
        top = _first_line(self.horizontal[:y, x][::-1])
        bottom = _first_line(self.horizontal[y:, x])
        left = _first_line(self.vertical[y, :x][::-1])
        right = _first_line(self.vertical[y, x:])
        if None in (top, bottom, left, right):
            return None
        return x - left + 3, y - top + 3, x + right - 3, y + bottom - 3


def _first_line(pixels: np.ndarray):
    hits = np.nonzero(pixels)[0]
    return int(hits[0]) if len(hits) else None


def _find(boxes: list[TextBox], label: str):
    target = _simple(label)
    return next((b for b in boxes if _simple(b.text) == target), None)


def _inside(box: TextBox, region) -> bool:
    left, top, right, bottom = region
    cx, cy = (box.left + box.right) / 2, (box.top + box.bottom) / 2
    return left <= cx <= right and top <= cy <= bottom


# ---------------------------------------------------------------- onay kutuları ve E/H

def apply_checkboxes(page: Page, boxes: list[TextBox]) -> dict:
    """Sağlık yardım kutularını ölçer, kutu metinlerini Word'deki gibi "2-☒" / "1-☐" yapar.

    Backend bu işaretleri Word belgesindeki gibi okur. Ayrıca E/H sorularının cevaplarını döner.
    """
    result: dict = {"saglikYardimi": None, "yurtdisi": None, "haftaSonuCalisiliyor": None, "ucretAliyor": None}

    options = []
    for box in boxes:
        match = _CHECKBOX_LABEL.match(box.text)
        # Seçenek açıklamaları ("2- Anne-Baba üzerinden...") da rakamla başlar; kutular kısa metindir.
        if match and len(_simple(box.text)) <= 3:
            options.append((int(match.group(1)), box, _fill_ratio(page, box)))

    by_rows = _health_by_rows(page, boxes, options) if options else None
    if by_rows is not None:
        result["saglikYardimi"] = by_rows or None   # "" = altı kutu bulundu, hiçbiri işaretli değil
    elif options:
        best = max(options, key=lambda o: o[2])
        chosen = best[0] if best[2] >= 0.12 else None
        for number, box, _ in options:
            box.text = f"{number}-{'☒' if number == chosen else '☐'}"
        result["saglikYardimi"] = str(chosen) if chosen else None

    for key, label in _YES_NO.items():
        result[key] = _yes_no_answer(boxes, label)
    return result


HEALTH_OPTIONS = 6
MARK_RATIO = 1.5   # işaretli satırın mürekkebi, satırların ortancasının en az bu katı olmalı


def _health_by_rows(page: Page, boxes: list[TextBox], options) -> str | None:
    """Sağlık kutularını OCR'ın okuduğu rakama değil, sütundaki sırasına göre numaralar.

    El yazısıyla atılan çarpı çoğu zaman "2-" yazısını bozar; OCR o satırı hiç okumayabilir ya da
    başka rakam okuyabilir. Kareler hep yukarıdan aşağı 1..6 dizildiği için kare sütunundaki
    mürekkep satırları sayılır; en yoğun satır işaretli kutudur. Altı satır bulunamazsa None,
    bulunup hiçbiri işaretli değilse "" döner.
    """
    heights = [b.bottom - b.top for _, b, _ in options]
    row_height = float(np.median(heights))
    left = int(np.median([b.left + (b.right - b.left) * 0.45 for _, b, _ in options]))
    right = int(np.median([b.right for _, b, _ in options])) + 2
    probe = options[0][1]
    cell = page.cell_around(int((probe.left + probe.right) / 2), int((probe.top + probe.bottom) / 2))
    if cell is None or right - left < 4:
        return None
    top, bottom = cell[1], cell[3]
    strip = page.ink[top:bottom, left:right] > 0
    has_ink = strip.sum(axis=1) > 1

    bands, start = [], None
    for i, ink in enumerate(list(has_ink) + [False]):
        if ink and start is None:
            start = i
        elif not ink and start is not None:
            if i - start >= row_height * 0.3:
                bands.append((start, i))
            start = None
    if len(bands) != HEALTH_OPTIONS:
        return None

    # Satırın orta yarısı: karenin üst/alt kenar çizgisi dışarıda kalır, kenarlar her satırda aynıdır.
    def inner(a, b):
        part = strip[a + (b - a) // 4: a + (b - a) * 3 // 4]
        return part.sum() / max(1, part.size)

    density = [inner(a, b) for a, b in bands]
    best = int(np.argmax(density))
    others = sorted(density[:best] + density[best + 1:])
    chosen = best + 1 if density[best] >= MARK_RATIO * others[len(others) // 2] else None

    # Kutu metinleri satır sırasına göre yeniden yazılır; okunamayan işaretli satır için kutu eklenir.
    covered = set()
    for _, box, _ in options:
        cy = (box.top + box.bottom) / 2 - top
        row = next((i for i, (a, b) in enumerate(bands) if a - 3 <= cy <= b + 3), None)
        if row is None:
            continue
        covered.add(row + 1)
        box.text = f"{row + 1}-{'☒' if row + 1 == chosen else '☐'}"
    if chosen and chosen not in covered:
        a, b = bands[chosen - 1]
        boxes.append(TextBox(f"{chosen}-☒", probe.left, top + a, probe.right, top + b, 0.5))
    return str(chosen) if chosen else ""


def _fill_ratio(page: Page, box: TextBox) -> float:
    """Kutudaki onay karesinin içinin ne kadar dolu olduğu (0-1)."""
    left, top, right, bottom = int(box.left), int(box.top), int(box.right), int(box.bottom)
    crop = page.ink[top:bottom, left:right]
    contours, _ = cv2.findContours(crop, cv2.RETR_LIST, cv2.CHAIN_APPROX_SIMPLE)
    height = bottom - top
    squares = []
    for contour in contours:
        x, y, w, h = cv2.boundingRect(contour)
        if 0.4 * height <= h <= 1.2 * height and 0.75 <= w / max(h, 1) <= 1.33:
            squares.append((x, y, w, h))
    if squares:
        x, y, w, h = max(squares, key=lambda s: s[2] * s[3])
    else:
        # Kare bulunamazsa kutunun sağ yarısına bakılır (rakam solda, kare sağda).
        x, y, w, h = (right - left) // 2, 0, (right - left) // 2, height
    # Karenin kenar çizgisi sayılmasın diye içi %25 daraltılır.
    inner = crop[y + h // 4: y + h - h // 4, x + w // 4: x + w - w // 4]
    return cv2.countNonZero(inner) / inner.size if inner.size else 0.0


def _yes_no_answer(boxes: list[TextBox], label: str):
    label_box = next((b for b in boxes if _simple(b.text).startswith(label)), None)
    if label_box is None:
        return None
    center = (label_box.top + label_box.bottom) / 2
    right = [b for b in boxes if b.left > label_box.right and b.top <= center <= b.bottom]
    for box in sorted(right, key=lambda b: b.left):
        answer = _simple(box.text)
        if answer in ("e", "evet"):
            return "E"
        if answer in ("h", "hayir"):
            return "H"
    return None


# ---------------------------------------------------------------- imza, kaşe, onaylar

def detect_sections(page: Page, boxes: list[TextBox]) -> dict:
    sections = {}
    sections.update(_signature_and_stamp(page, boxes))
    sections["ogrenciOnay"] = _approval(page, boxes, "ÖĞRENCİNİN ONAYI")
    sections["danismanOnay"] = _approval(page, boxes, "STAJ DANIŞMANI ONAYI")
    return {k: v for k, v in sections.items() if v is not None}


def _signature_and_stamp(page: Page, boxes: list[TextBox]) -> dict:
    label = _find(boxes, "İmza / Kaşe")
    if label is None:
        return {}
    cell = page.cell_around(int(label.right) + 10, int((label.top + label.bottom) / 2))
    if cell is None:
        return {}
    left, top, right, bottom = cell
    left = max(left, int(label.right) + 4)  # etiketin kendisi sayılmaz
    region = page.text_ink[top:bottom, left:right]
    if region.size == 0:
        return {}

    stamp_score, signature_ink = _classify_marks(region)

    # Kaşenin içindeki firma adı gibi yazılar da kaşe olduğunu gösterir.
    words_in_stamp = [b for b in boxes if _inside(b, (left, top, right, bottom)) and len(_simple(b.text)) >= 4]
    if len(words_in_stamp) >= 2:
        stamp_score = max(stamp_score, 0.7)

    signature_score = min(1.0, signature_ink / 400)
    return {
        "isverenKase": {"present": stamp_score >= 0.6, "confidence": round(max(stamp_score, 1 - stamp_score), 2)},
        "isverenImza": {"present": signature_score >= 0.5,
                        "confidence": round(max(signature_score, 1 - signature_score), 2)},
    }


# Kaşe sayılmak için lekede en az bu kadar küçük harf parçası olmalı (çerçevesiz kaşeler için).
STAMP_MIN_LETTERS = 8


def _classify_marks(region: np.ndarray) -> tuple[float, int]:
    """Hücredeki mürekkebi kaşe ve imza olarak ayırır; (kaşe puanı, imza mürekkebi) döner.

    Yakın çizgiler birleştirilip lekeler bulunur. Bir leke şu durumda kaşedir: içinde lekenin tamamını
    saran bir çerçeve (yuvarlak/dikdörtgen kenar) varsa ya da çok sayıda küçük harf parçası varsa.
    İmza ise birkaç büyük, uzun çizgiden oluşur; kaşenin üstüne atılan imzanın büyük çizgileri de imzadır."""
    joined = cv2.morphologyEx(region, cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8))
    count, blobs, blob_stats, _ = cv2.connectedComponentsWithStats(joined)
    part_count, parts, part_stats, _ = cv2.connectedComponentsWithStats(region)

    # Her mürekkep parçası hangi lekenin içinde?
    ink_pixels = region > 0
    owner = np.zeros(part_count, np.int32)
    owner[parts[ink_pixels]] = blobs[ink_pixels]

    stamp_score, signature_ink = 0.0, 0
    for i in range(1, count):
        bx, by, bw, bh, _ = blob_stats[i]
        members = [j for j in range(1, part_count) if owner[j] == i and part_stats[j][4] >= 8]
        ink = sum(int(part_stats[j][4]) for j in members)
        if ink < 40:
            continue  # leke
        frames = [j for j in members if part_stats[j][2] >= 0.6 * bw and part_stats[j][3] >= 0.6 * bh
                  and bw >= 40 and bh >= 40 and _is_frame(parts, j, part_stats[j])]
        letters, strokes = 0, 0
        for j in members:
            if j in frames:
                continue
            x, y, w, h, area = part_stats[j]
            if w < 0.35 * bw and h < 0.35 * bh:
                letters += 1
            elif min(w, h) <= 8 or any(_concentric(parts, j, part_stats[j], part_stats[f]) for f in frames):
                continue              # kaşenin kesilmiş dış kenarı (düz çizgi ya da aynı merkezli yay)
            else:
                strokes += int(area)
        frames = len(frames)
        size = min(bw, bh) / region.shape[0]
        if size >= 0.3 and (frames or letters >= STAMP_MIN_LETTERS):
            stamp_score = max(stamp_score, min(1.0, 0.6 + 0.2 * frames + 0.02 * letters))
            signature_ink += strokes
        else:
            signature_ink += ink
    return stamp_score, signature_ink


def _is_frame(parts: np.ndarray, index: int, stat) -> bool:
    """Parça, içi boş bir kenar mı (kaşe çerçevesi)? Çerçevenin içinde büyük tek bir delik olur;
    imzanın ilmekleri ise küçük deliklerdir."""
    x, y, w, h, _ = stat
    shape = (parts[y:y + h, x:x + w] == index).astype(np.uint8)
    contours, hierarchy = cv2.findContours(shape, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_SIMPLE)
    if hierarchy is None:
        return False
    holes = [cv2.contourArea(c) for c, hr in zip(contours, hierarchy[0]) if hr[3] >= 0]
    return bool(holes) and max(holes) >= 0.35 * w * h


def _concentric(parts: np.ndarray, index: int, stat, frame_stat) -> bool:
    """Parçanın her noktası çerçevenin merkezine yaklaşık aynı uzaklıktaysa kaşenin bir yayıdır."""
    x, y, w, h, _ = stat
    ys, xs = np.nonzero(parts[y:y + h, x:x + w] == index)
    fx, fy, fw, fh, _ = frame_stat
    dist = np.hypot(xs + x - (fx + fw / 2), ys + y - (fy + fh / 2))
    return dist.mean() > 0 and dist.std() / dist.mean() < 0.12


def _approval(page: Page, boxes: list[TextBox], heading: str):
    title = _find(boxes, heading)
    if title is None:
        return None
    cell = page.cell_around(int((title.left + title.right) / 2), int(title.bottom) + 40)
    if cell is None:
        return None

    inside = [b for b in boxes if _inside(b, cell)]
    filled = [b for b in _answer_row(inside) if not _is_template(b.text)]
    return {"empty": not filled, "confidence": 0.8 if not filled else min(0.95, 0.6 + 0.1 * len(filled))}


def _answer_row(inside: list[TextBox]) -> list[TextBox]:
    """Onay kutusunda elle yazılacak yer "Tarih:" / "İmza:" satırıdır; üstü basılı açıklamadır.

    Fotoğrafta açıklamanın satırları tek kutu olarak okunup "52" gibi anlamsız bir metne dönüşebilir;
    o yüzden açıklamanın bulunduğu üst kısım hiç sayılmaz.
    """
    labels = [b for b in inside if _is_date_or_signature_label(b.text)]
    if labels:
        row_top = min(b.top for b in labels) - 0.8 * max(b.height for b in labels)
        return [b for b in inside if (b.top + b.bottom) / 2 >= row_top]
    # Etiketler okunamadı: birkaç satırı kapsayan kutular basılı açıklamanın birleşmiş okunuşudur.
    heights = sorted(b.height for b in inside)
    usual = heights[len(heights) // 2] if heights else 0
    return [b for b in inside if b.height <= 2 * usual]


def _is_date_or_signature_label(text: str) -> bool:
    """"Tarih:" ya da "İmza:" (OCR bozmuş olsa da: "Inva:")."""
    if not re.fullmatch(r"\W*\w{2,8}\s*:?\s*", text):
        return False
    word = _simple(text)
    return any(SequenceMatcher(None, word, label).ratio() >= 0.5 for label in ("tarih", "imza"))


def _is_template(text: str) -> bool:
    """Yazı onay kutusunun basılı metninden mi (OCR hatalarına rağmen)?"""
    # "Tarih:", "İmza:", "Adı:" gibi tek kelimelik basılı etiketler; OCR kelimeyi bozsa da
    # ("İmza:" -> "Inva:") sondaki iki nokta kalır. Elle yazılan değerde bu biçim olmaz.
    if re.fullmatch(r"\W*\w{2,8}\s*:\s*", text):
        return True
    words = _simple(text).split()
    if not words:
        return True
    known = sum(1 for w in words if w in _TEMPLATE_WORDS
                or any(SequenceMatcher(None, w, t).ratio() >= 0.8 for t in _TEMPLATE_WORDS))
    return known / len(words) >= 0.7
