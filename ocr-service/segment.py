"""Sayfadaki yazı kutularını görüntü işlemeyle bulur (EasyOCR'ın metin bulucusu yerine).

Ek-16 beyaz zemin üzerinde bir tablo formudur. Tablo çizgileri silinince kalan mürekkep yazıdır;
yan yana harfler yatay genişletmeyle kelime/hücre kutularına birleştirilir. Bu yöntem:
  - EasyOCR'ın bulucusundan çok daha hızlıdır (işlemcide ~7 sn yerine milisaniyeler),
  - tek başına duran "0", "6", "E" gibi karakterleri de bulur (EasyOCR bunları atlıyor),
  - kutular dikey tablo çizgilerini aşmaz, yani bir kutu hiçbir zaman iki hücreye taşmaz.
Kutuların içindeki yazıyı yine EasyOCR okur.
"""

import cv2
import numpy as np


def ink_mask(page: np.ndarray) -> np.ndarray:
    """Mürekkep (yazı + çizgi) beyaz, zemin siyah."""
    gray = cv2.cvtColor(page, cv2.COLOR_BGR2GRAY)
    return cv2.adaptiveThreshold(gray, 255, cv2.ADAPTIVE_THRESH_GAUSSIAN_C, cv2.THRESH_BINARY_INV, 31, 15)


def line_masks(binary: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Yatay ve dikey tablo çizgileri."""
    height, width = binary.shape
    horizontal = cv2.morphologyEx(binary, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_RECT, (width // 25, 1)))
    vertical = cv2.morphologyEx(binary, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_RECT, (1, height // 50)))
    return horizontal, _table_verticals(vertical, horizontal, height // 25)


def _table_verticals(vertical: np.ndarray, horizontal: np.ndarray, min_length: int) -> np.ndarray:
    """Kısa dikey parçalardan yalnızca iki ucu yatay çizgiye değenleri (tek satırlık hücre ayracı) tutar.
    Kaşe halkasının dik kenarı ya da el yazısındaki uzun bir "l" tablo çizgisi sanılmaz."""
    count, labels, stats, _ = cv2.connectedComponentsWithStats(vertical)
    near_horizontal = cv2.dilate(horizontal, np.ones((9, 9), np.uint8)) > 0
    keep = np.zeros(count, bool)
    for i in range(1, count):
        x, y, w, h, _ = stats[i]
        keep[i] = h >= min_length or (near_horizontal[y, x:x + w].any() and near_horizontal[y + h - 1, x:x + w].any())
    return np.where(keep[labels], 255, 0).astype(np.uint8)


def text_boxes(page: np.ndarray) -> list[tuple[int, int, int, int]]:
    """Yazı kutuları (sol, üst, sağ, alt) piksel olarak."""
    binary = ink_mask(page)
    horizontal, vertical = line_masks(binary)
    lines = cv2.dilate(horizontal | vertical, np.ones((3, 3), np.uint8))
    text = cv2.bitwise_and(binary, cv2.bitwise_not(lines))

    width = page.shape[1]
    # Harf arası boşluğu kapatacak kadar yatay, Türkçe harflerin noktasını/şapkasını gövdeye
    # bağlayacak kadar dikey genişletme. Kelime arası boşluk da kapanır; bir hücredeki yazı tek kutu olur.
    gap = max(6, width // 110)
    merged = cv2.dilate(text, cv2.getStructuringElement(cv2.MORPH_RECT, (gap, 5)))
    # Kutular dikey tablo çizgisini geçemez.
    merged[cv2.dilate(vertical, np.ones((1, 5), np.uint8)) > 0] = 0

    count, _, stats, _ = cv2.connectedComponentsWithStats(merged, connectivity=8)
    boxes = []
    for i in range(1, count):
        x, y, w, h, area = stats[i]
        # Genişletmenin eklediği kenar boşluğu geri alınır.
        left, right = x + gap // 2, x + w - gap // 2
        top, bottom = y + 2, y + h - 2
        if right - left < 3 or bottom - top < 6:
            continue  # leke
        ink = cv2.countNonZero(text[top:bottom, left:right])
        if ink < 12:
            continue  # genişletmenin bıraktığı boş iz
        boxes.append((int(left), int(top), int(right), int(bottom)))
    return _split_stacked_lines(boxes, text)


def _split_stacked_lines(boxes, text: np.ndarray):
    """Satır aralığı dar paragraflarda dikey genişletme alt alta satırları tek kutuya birleştirir
    (resmi Ek-16'daki onay metni). Ortanca yükseklikten çok uzun kutular, satır aralarındaki
    neredeyse boş piksel satırlarından bölünür."""
    if len(boxes) < 5:
        return boxes
    median = float(np.median([b[3] - b[1] for b in boxes]))
    result = []
    for left, top, right, bottom in boxes:
        if bottom - top < 1.7 * median:
            result.append((left, top, right, bottom))
            continue
        region = text[top:bottom, left:right]
        profile = (region > 0).sum(axis=1)
        # Ğ/Ş/Ç kuyrukları ve İ noktaları satır arasına birkaç piksel taşabilir.
        empty = profile <= max(1, 0.02 * (right - left))
        pieces, start = [], None
        for y, is_empty in enumerate(empty):
            if not is_empty and start is None:
                start = y
            elif is_empty and start is not None:
                pieces.append([start, y]); start = None
        if start is not None:
            pieces.append([start, len(empty)])
        # Nokta/şapka gibi ince parçalar alttaki (yoksa üstteki) satıra katılır.
        merged = []
        for piece in pieces:
            if merged and (piece[1] - piece[0] < 0.4 * median or merged[-1][1] - merged[-1][0] < 0.4 * median):
                merged[-1][1] = piece[1]
            else:
                merged.append(piece)
        if len(merged) < 2:
            result.append((left, top, right, bottom))
            continue
        for y0, y1 in merged:
            cols = np.nonzero((region[y0:y1] > 0).any(axis=0))[0]
            if len(cols):
                result.append((left + int(cols[0]), top + y0, left + int(cols[-1]) + 1, top + y1))
    return result
