"""EasyOCR ile sayfadaki yazıları okur.

Yazı kutuları segment.py ile bulunur, içleri EasyOCR'ın okuyucusuyla okunur. Kendi yöntemimiz
çok az kutu bulursa (ör. tablosuz, karmaşık zeminli bir fotoğraf) EasyOCR'ın kendi bulucusu kullanılır.

Model bir kez yüklenir. Ekran kartı varsa kullanılır, yoksa işlemciyle çalışır; kod değişmez.
"""

from dataclasses import dataclass

import cv2
import easyocr
import numpy as np
import torch

import segment

_reader = None

# Bu sayıdan az kutu bulunursa kendi yöntemimiz bu sayfaya uymuyor demektir.
MIN_BOXES = 15

# Okunan kutunun etrafına bırakılan boşluk (piksel); harflerin kenarı kesilmesin.
PADDING = 3


@dataclass
class TextBox:
    text: str
    left: float      # piksel
    top: float
    right: float
    bottom: float
    confidence: float

    @property
    def height(self) -> float:
        return self.bottom - self.top


def reader() -> easyocr.Reader:
    global _reader
    if _reader is None:
        _reader = easyocr.Reader(["tr", "en"], gpu=torch.cuda.is_available(), verbose=False)
    return _reader


def read_boxes(page: np.ndarray) -> list[TextBox]:
    """Sayfadaki metin kutuları; yukarıdan aşağıya, soldan sağa sıralı."""
    found = segment.text_boxes(page)
    if len(found) >= MIN_BOXES:
        boxes = _recognize(page, found)
    else:
        boxes = _detect_and_recognize(page)
    return sorted(boxes, key=lambda b: (round(b.top / 8), b.left))


def _recognize(page: np.ndarray, found: list[tuple[int, int, int, int]]) -> list[TextBox]:
    height, width = page.shape[:2]
    gray = cv2.cvtColor(page, cv2.COLOR_BGR2GRAY)
    # EasyOCR biçimi: [x_min, x_max, y_min, y_max]
    regions = [[max(0, l - PADDING), min(width, r + PADDING), max(0, t - PADDING), min(height, b + PADDING)]
               for l, t, r, b in found]
    results = reader().recognize(gray, horizontal_list=regions, free_list=[], batch_size=8)
    return _to_boxes(results)


def _detect_and_recognize(page: np.ndarray) -> list[TextBox]:
    # width_ths küçük tutulur ki tablonun yan yana hücreleri ayrı kutular olarak kalsın.
    return _to_boxes(reader().readtext(page, width_ths=0.5, paragraph=False))


def _to_boxes(results) -> list[TextBox]:
    boxes = []
    for points, text, confidence in results:
        xs = [p[0] for p in points]
        ys = [p[1] for p in points]
        text = text.strip()
        if text:
            boxes.append(TextBox(text, min(xs), min(ys), max(xs), max(ys), float(confidence)))
    return boxes
