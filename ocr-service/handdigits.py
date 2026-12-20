"""El yazısı rakamları tek tek ayırıp kendi eğittiğimiz küçük bir sinir ağıyla okur.

EasyOCR basılı yazı için eğitilmiştir; elle yazılmış halkalı "2"yi "8" ya da "Q" okur. Burada:
  1. Değer hücresindeki mürekkep (tablo çizgileri silinmiş hâli) bağlı parçalara ayrılır,
  2. kısa ve yatay parçalar "-", küçük noktalar "." sayılır,
  3. kalan her parça MNIST'e benzetilerek (28x28, ortalanmış) rakam ağına verilir.
Ağ MNIST el yazısı rakam veri setiyle eğitildi (tools/train_digits.py), dosyası models/digit_cnn.pt.

Sonuçla birlikte en düşük rakam güveni döner; çağıran taraf sonucun alana uygunluğuna da bakar.
"""

from pathlib import Path

import cv2
import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F

MODEL_PATH = Path(__file__).parent / "models" / "digit_cnn.pt"

# Rakam yüksekliğine göre: bundan alçak parçalar işarettir ("-" ya da ".")
MARK_HEIGHT = 0.4
# Bundan küçük parçalar kir / gürültüdür (piksel)
MIN_AREA = 12

_net = None


class DigitNet(nn.Module):
    def __init__(self):
        super().__init__()
        self.c1 = nn.Conv2d(1, 32, 3, padding=1)
        self.c2 = nn.Conv2d(32, 32, 3, padding=1)
        self.c3 = nn.Conv2d(32, 64, 3, padding=1)
        self.c4 = nn.Conv2d(64, 64, 3, padding=1)
        self.f1 = nn.Linear(64 * 7 * 7, 128)
        self.f2 = nn.Linear(128, 10)
        self.d = nn.Dropout(0.3)

    def forward(self, x):
        x = F.max_pool2d(F.relu(self.c2(F.relu(self.c1(x)))), 2)
        x = F.max_pool2d(F.relu(self.c4(F.relu(self.c3(x)))), 2)
        return self.f2(self.d(F.relu(self.f1(x.flatten(1)))))


def available() -> bool:
    return MODEL_PATH.exists()


def _model() -> DigitNet:
    global _net
    if _net is None:
        _net = DigitNet()
        _net.load_state_dict(torch.load(MODEL_PATH, map_location="cpu"))
        _net.eval()
    return _net


def read(ink: np.ndarray, region, pad: float = 0.1) -> tuple[str, float]:
    """Bölgedeki (sol, üst, sağ, alt) el yazısı rakamlar: ("01-02-2003", en düşük güven).

    El yazısı satır çizgisine taşabildiği için bölge yukarı/aşağı biraz genişletilir; ortası bölgenin
    dışında kalan parçalar (üst satırın yazısı) alınmaz.
    """
    left, top, right, bottom = (int(v) for v in region)
    extra = int(pad * (bottom - top))
    y0 = max(0, top - extra)
    crop = _without_lines(ink[y0:bottom + extra, max(0, left):right].copy())
    if crop.size == 0:
        return "", 0.0
    band = (top - y0, bottom - y0)
    parts = [p for p in _parts(crop) if band[0] <= p[1] + p[3] / 2 <= band[1]]
    if not parts:
        return "", 0.0

    digit_height = np.median([h for _, _, _, h, _ in parts if h >= 0.6 * max(p[3] for p in parts)])
    text, images = [], []
    band_height = band[1] - band[0]
    for x, y, w, h, mask in parts:
        if h < MARK_HEIGHT * digit_height:
            center = y + h / 2 - band[0]
            if w > 1.3 * h and not 0.25 * band_height <= center <= 0.8 * band_height:
                continue   # satırın altında/üstünde yatay iz: tablo çizgisi kalıntısı, tire değil
            text.append("-" if w > 1.3 * h else ".")
        else:
            text.append(None)
            images.append(_to_mnist(mask))
    if not images:
        return "", 0.0

    with torch.no_grad():
        probs = F.softmax(_model()(torch.from_numpy(np.stack(images))[:, None]), dim=1)
    confidence, digits = probs.max(dim=1)
    it = iter(str(int(d)) for d in digits)
    return "".join(ch if ch is not None else next(it) for ch in text), float(confidence.min())


def _without_lines(crop: np.ndarray) -> np.ndarray:
    """Eğik fotoğrafta silinemeyen tablo çizgisi kalıntıları: rakamdan çok daha uzun yatay/dikey izler."""
    height, width = crop.shape[:2]
    if height == 0 or width == 0:
        return crop
    long_h = cv2.morphologyEx(crop, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_RECT, (max(15, int(0.9 * height)), 1)))
    long_v = cv2.morphologyEx(crop, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_RECT, (1, max(10, int(0.95 * height)))))
    return cv2.subtract(crop, cv2.dilate(long_h | long_v, np.ones((3, 3), np.uint8)))


def _parts(crop: np.ndarray):
    """Bağlı parçalar soldan sağa; üst üste binen parçalar (kopuk "5", "4") birleştirilir."""
    count, labels, stats, _ = cv2.connectedComponentsWithStats(crop, connectivity=8)
    boxes = [list(stats[i][:4]) + [[i]] for i in range(1, count) if stats[i][4] >= MIN_AREA]
    boxes.sort(key=lambda b: b[0])
    merged = []
    for box in boxes:
        if merged:
            last = merged[-1]
            overlap = min(last[0] + last[2], box[0] + box[2]) - max(last[0], box[0])
            if overlap > 0.5 * min(last[2], box[2]):
                x0, y0 = min(last[0], box[0]), min(last[1], box[1])
                x1, y1 = max(last[0] + last[2], box[0] + box[2]), max(last[1] + last[3], box[1] + box[3])
                merged[-1] = [x0, y0, x1 - x0, y1 - y0, last[4] + box[4]]
                continue
        merged.append(box)

    parts = []
    for x, y, w, h, ids in merged:
        mask = np.isin(labels[y:y + h, x:x + w], ids).astype(np.uint8) * 255
        parts.append((x, y, w, h, mask))
    return parts


def _to_mnist(mask: np.ndarray) -> np.ndarray:
    """MNIST biçimi: uzun kenarı 20 piksel, 28x28 içinde kütle merkezine göre ortalanmış, 0-1 arası."""
    h, w = mask.shape
    scale = 20.0 / max(h, w)
    small = cv2.resize(mask, (max(1, round(w * scale)), max(1, round(h * scale))), interpolation=cv2.INTER_AREA)
    # Fotoğraftaki ince kalem izi MNIST'teki kalın izden incedir; bir piksel kalınlaştırılır.
    small = cv2.dilate(small, np.ones((2, 2), np.uint8))
    canvas = np.zeros((28, 28), np.float32)
    sh, sw = small.shape
    y0, x0 = (28 - sh) // 2, (28 - sw) // 2
    canvas[y0:y0 + sh, x0:x0 + sw] = small / 255.0
    moments = cv2.moments(canvas)
    if moments["m00"] > 0:
        dx, dy = 14 - moments["m10"] / moments["m00"], 14 - moments["m01"] / moments["m00"]
        canvas = cv2.warpAffine(canvas, np.float32([[1, 0, dx], [0, 1, dy]]), (28, 28))
    return canvas
