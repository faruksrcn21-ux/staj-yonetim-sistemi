"""Yüklenen dosyayı OCR'a hazır, düz bir sayfa resmine çevirir.

- PDF: ilk sayfa 200 dpi ile resme çevrilir.
- Fotoğraf: kâğıdın dört köşesi bulunursa perspektif düzeltilir (eğik çekilmiş fotoğraf
  düz bir A4 sayfasına dönüşür). Köşeler bulunamazsa resim olduğu gibi kullanılır.
- Sayfa genişliği sabit tutulur; koordinatlar sonra A4 nokta ölçeğine (595 x 842) çevrilir.
  Backend'deki Ek-16 okuyucusu PDF metnindeki koordinatlarla aynı ölçeği bekler.
"""

import cv2
import fitz  # PyMuPDF
import numpy as np

A4_WIDTH_PT = 595.0
A4_HEIGHT_PT = 842.0

# OCR'a verilen sayfanın genişliği (piksel). Daha büyüğü yavaşlatır, küçüğü okumayı bozar.
PAGE_WIDTH_PX = 1650


class UnreadableFile(Exception):
    """Dosya resim veya PDF olarak açılamadı."""


def load_page(data: bytes, filename: str) -> np.ndarray:
    """Dosyayı BGR renkli, düzleştirilmiş ve boyutlandırılmış bir sayfa resmine çevirir."""
    if filename.lower().endswith(".pdf") or data[:4] == b"%PDF":
        image = _pdf_first_page(data)
    else:
        image = cv2.imdecode(np.frombuffer(data, np.uint8), cv2.IMREAD_COLOR)
        if image is None:
            raise UnreadableFile("Resim dosyası açılamadı.")
        image = _flatten_photo(image)

    scale = PAGE_WIDTH_PX / image.shape[1]
    return cv2.resize(image, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA if scale < 1 else cv2.INTER_CUBIC)


def to_points(page: np.ndarray) -> float:
    """Piksel koordinatını A4 nokta ölçeğine çeviren çarpan."""
    return A4_WIDTH_PT / page.shape[1]


def _pdf_first_page(data: bytes) -> np.ndarray:
    try:
        doc = fitz.open(stream=data, filetype="pdf")
    except Exception as ex:  # PyMuPDF bozuk dosyada farklı hata türleri fırlatabiliyor
        raise UnreadableFile(f"PDF açılamadı: {ex}") from ex
    if doc.page_count == 0:
        raise UnreadableFile("PDF'te sayfa yok.")
    pix = doc[0].get_pixmap(dpi=200)
    image = np.frombuffer(pix.samples, np.uint8).reshape(pix.height, pix.width, pix.n)
    return cv2.cvtColor(image, cv2.COLOR_RGBA2BGR if pix.n == 4 else cv2.COLOR_RGB2BGR)


def _flatten_photo(image: np.ndarray) -> np.ndarray:
    """Fotoğraftaki kâğıdı bulup düz bir sayfaya çevirir; bulunamazsa resmi aynen döndürür."""
    corners = _find_paper(image)
    if corners is None:
        return image

    tl, tr, br, bl = corners
    width = int(max(np.linalg.norm(tr - tl), np.linalg.norm(br - bl)))
    height = int(width * A4_HEIGHT_PT / A4_WIDTH_PT)
    target = np.array([[0, 0], [width - 1, 0], [width - 1, height - 1], [0, height - 1]], dtype=np.float32)
    matrix = cv2.getPerspectiveTransform(corners, target)
    return cv2.warpPerspective(image, matrix, (width, height))


def _find_paper(image: np.ndarray):
    """Resimdeki en büyük dörtgeni (kâğıdı) bulur. Köşeler sol-üstten saat yönünde döner."""
    small_scale = 800 / max(image.shape[:2])
    small = cv2.resize(image, None, fx=small_scale, fy=small_scale) if small_scale < 1 else image
    small_scale = min(small_scale, 1.0)

    gray = cv2.GaussianBlur(cv2.cvtColor(small, cv2.COLOR_BGR2GRAY), (5, 5), 0)
    edges = cv2.dilate(cv2.Canny(gray, 50, 150), np.ones((3, 3), np.uint8))
    contours, _ = cv2.findContours(edges, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)

    area = small.shape[0] * small.shape[1]
    for contour in sorted(contours, key=cv2.contourArea, reverse=True)[:5]:
        # Kâğıt resmin en az %25'ini kaplamalı; daha küçük dörtgenler tablo hücresidir.
        if cv2.contourArea(contour) < 0.25 * area:
            break
        approx = cv2.approxPolyDP(contour, 0.02 * cv2.arcLength(contour, True), True)
        if len(approx) == 4 and _has_background_around(gray, approx):
            return _order_corners(approx.reshape(4, 2).astype(np.float32) / small_scale)
    return None


# Kâğıdın dışı, kâğıttan en az bu kadar koyu olmalı (0-255 parlaklık).
BACKGROUND_CONTRAST = 30


def _has_background_around(gray: np.ndarray, quad: np.ndarray) -> bool:
    """Dörtgenin dışı kâğıttan belirgin koyuysa (masa, zemin) gerçek bir fotoğraftır.
    Taranmış/temiz sayfada dışarısı da beyazdır; o zaman bulunan dörtgen sayfadaki bir tablodur
    ve sayfa kırpılmamalıdır."""
    mask = np.zeros(gray.shape, np.uint8)
    cv2.fillPoly(mask, [quad.reshape(-1, 2).astype(np.int32)], 255)
    outside = gray[mask == 0]
    if outside.size < 0.02 * gray.size:   # dörtgen neredeyse resmin tamamı: kırpmak zararsız
        return True
    paper = np.percentile(gray[mask == 255], 75)   # yazılar değil, kâğıdın kendisi
    return float(np.median(outside)) < paper - BACKGROUND_CONTRAST


def _order_corners(points: np.ndarray) -> np.ndarray:
    s = points.sum(axis=1)
    d = np.diff(points, axis=1).ravel()
    return np.array([points[np.argmin(s)], points[np.argmin(d)], points[np.argmax(s)], points[np.argmax(d)]],
                    dtype=np.float32)
