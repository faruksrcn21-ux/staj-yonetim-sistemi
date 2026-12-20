"""El yazısı rakam ağını (handdigits.py) MNIST ile eğitir ve models/digit_cnn.pt olarak kaydeder.

Çalıştırma (ocr-service klasöründe):
    .venv\\Scripts\\python tools\\train_digits.py [epoch sayısı] [MNIST klasörü]

MNIST (~11 MB) ilk çalıştırmada torchvision ile indirilir. İşlemcide epoch başına ~1 dakika sürer,
4 epoch sonunda MNIST test setinde ~%99 doğruluk verir. Model dosyası repoda olduğu için bunu yalnızca
modeli yeniden eğitmek isteyen çalıştırır.
"""

import sys
import tempfile
import time
from pathlib import Path

import torch
import torch.nn.functional as F
from torchvision import datasets, transforms

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
from handdigits import MODEL_PATH, DigitNet  # noqa: E402


def main() -> None:
    epochs = int(sys.argv[1]) if len(sys.argv) > 1 else 4
    root = sys.argv[2] if len(sys.argv) > 2 else str(Path(tempfile.gettempdir()) / "mnist")
    torch.manual_seed(0)

    # Fotoğraftaki yazı eğik, farklı boyutta ve farklı kalınlıkta olabilir; eğitim verisi buna göre bozulur.
    augment = transforms.Compose([
        transforms.RandomAffine(degrees=12, translate=(0.08, 0.08), scale=(0.8, 1.1), shear=12),
        transforms.ToTensor(),
    ])
    train = datasets.MNIST(root, train=True, download=True, transform=augment)
    test = datasets.MNIST(root, train=False, download=True, transform=transforms.ToTensor())

    net = DigitNet()
    optimizer = torch.optim.Adam(net.parameters(), 1e-3)
    loader = torch.utils.data.DataLoader(train, batch_size=128, shuffle=True)
    for epoch in range(epochs):
        net.train()
        started = time.time()
        for images, labels in loader:
            chance = torch.rand(1).item()
            if chance < 0.25:     # kalın kalem
                images = F.max_pool2d(images, 3, 1, 1)
            elif chance < 0.4:    # ince kalem
                images = -F.max_pool2d(-images, 2, 1, 0)
                images = F.pad(images, (0, 28 - images.shape[3], 0, 28 - images.shape[2]))
            optimizer.zero_grad()
            F.cross_entropy(net(images), labels).backward()
            optimizer.step()

        net.eval()
        correct = 0
        with torch.no_grad():
            for images, labels in torch.utils.data.DataLoader(test, batch_size=1000):
                correct += (net(images).argmax(1) == labels).sum().item()
        print(f"epoch {epoch + 1}/{epochs}: test doğruluğu %{correct / 100:.2f} ({time.time() - started:.0f} sn)")

    MODEL_PATH.parent.mkdir(exist_ok=True)
    torch.save(net.state_dict(), MODEL_PATH)
    print("kaydedildi:", MODEL_PATH)


if __name__ == "__main__":
    main()
