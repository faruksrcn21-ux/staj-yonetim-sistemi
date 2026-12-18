"""OCR kutularını backend'in beklediği hücrelere (text, x, y) çevirir.

Backend'deki Ek-16 okuyucusu, PDF metnindeki gibi aynı satırdaki etiket ve değerin aynı Y
değerine sahip olmasını bekler. El yazısı hücre içinde yukarı-aşağı kayabildiği için kutular
tablonun yatay çizgilerine göre satırlara oturtulur:

  - Bir tablo satırındaki ilk metin satırı: y = satırın üstü + 10 nokta
  - Aynı tablo satırındaki sonraki metin satırları 12'şer nokta aşağı (alt satıra kaymış etiketler)

Tablo çizgisi bulunamayan yerlerde kutunun kendi alt kenarı kullanılır ve yakın kutular PDF'teki
gibi aynı satırda toplanır.
"""

import cv2
import numpy as np

from ocr_engine import TextBox

FIRST_LINE_OFFSET_PT = 10.0
LINE_STEP_PT = 12.0


def horizontal_lines(page: np.ndarray) -> list[int]:
    """Sayfadaki yatay tablo çizgilerinin Y değerleri (piksel), yukarıdan aşağıya."""
    gray = cv2.cvtColor(page, cv2.COLOR_BGR2GRAY)
    binary = cv2.adaptiveThreshold(gray, 255, cv2.ADAPTIVE_THRESH_MEAN_C, cv2.THRESH_BINARY_INV, 25, 15)
    width = page.shape[1]
    kernel = cv2.getStructuringElement(cv2.MORPH_RECT, (width // 12, 1))
    mask = cv2.morphologyEx(binary, cv2.MORPH_OPEN, kernel)

    # Çizgi: satırın en az %25'ini kaplayan yatay mürekkep. Yan yana çizgi pikselleri tek çizgidir.
    rows = np.where(mask.sum(axis=1) / 255 > 0.25 * width)[0]
    lines: list[int] = []
    for y in rows:
        if lines and y - lines[-1] <= 6:
            lines[-1] = int(y)
        else:
            lines.append(int(y))
    return lines


def to_cells(boxes: list[TextBox], lines: list[int], scale: float) -> list[dict]:
    """Kutuları {text, x, y} hücrelerine çevirir; koordinatlar A4 nokta ölçeğindedir."""
    median_height = float(np.median([b.height for b in boxes])) if boxes else 20.0
    cells = []
    in_rows: dict[int, list[TextBox]] = {}
    loose: list[TextBox] = []

    for box in boxes:
        center = (box.top + box.bottom) / 2
        row = _row_of(center, lines)
        if row is None:
            loose.append(box)
        else:
            in_rows.setdefault(row, []).append(box)

    for row, row_boxes in in_rows.items():
        top_pt = lines[row] * scale
        # Alt satırlar tablo satırının içinde kalır; yoksa bir sonraki satırın etiketinin altına düşer.
        last_pt = max(top_pt + FIRST_LINE_OFFSET_PT + 1, lines[row + 1] * scale - 1)
        for line_index, line in enumerate(_text_lines(row_boxes, median_height)):
            y = min(top_pt + FIRST_LINE_OFFSET_PT + line_index * LINE_STEP_PT, last_pt)
            cells.extend({"text": b.text, "x": round(b.left * scale, 1), "y": round(y, 1)} for b in line)

    for line in _text_lines(loose, median_height):
        y = line[0].bottom * scale
        cells.extend({"text": b.text, "x": round(b.left * scale, 1), "y": round(y, 1)} for b in line)

    return sorted(cells, key=lambda c: (c["y"], c["x"]))


def to_lines(cells: list[dict]) -> list[str]:
    """Aynı Y'deki hücreler soldan sağa birleştirilip metin satırı yapılır."""
    by_y: dict[float, list[dict]] = {}
    for cell in cells:
        by_y.setdefault(cell["y"], []).append(cell)
    return [" ".join(c["text"] for c in sorted(row, key=lambda c: c["x"])) for _, row in sorted(by_y.items())]


def _row_of(center: float, lines: list[int]):
    """Merkezi iki tablo çizgisi arasında kalan kutunun satır numarası; dışındaysa None."""
    for i in range(len(lines) - 1):
        if lines[i] <= center < lines[i + 1]:
            # Çok yüksek "satırlar" (ör. iki tablo arasındaki boşluk) satır sayılmaz.
            return i if lines[i + 1] - lines[i] < 140 else None
    return None


def _text_lines(boxes: list[TextBox], median_height: float) -> list[list[TextBox]]:
    """Kutuları dikey merkezlerine göre metin satırlarına ayırır."""
    lines: list[list[TextBox]] = []
    for box in sorted(boxes, key=lambda b: (b.top + b.bottom) / 2):
        center = (box.top + box.bottom) / 2
        if lines:
            last = lines[-1]
            last_center = np.mean([(b.top + b.bottom) / 2 for b in last])
            if center - last_center <= 0.6 * median_height:
                last.append(box)
                continue
        lines.append([box])
    return [sorted(line, key=lambda b: b.left) for line in lines]
