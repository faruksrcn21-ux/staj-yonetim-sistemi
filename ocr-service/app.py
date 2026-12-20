"""Görüntü işleme API'si: Ek-16 fotoğrafını / taranmış PDF'ini okur.

Çalıştırma (ocr-service klasöründe):
    .venv\\Scripts\\python -m uvicorn app:app --port 8000

POST /analyze  form alanı "file" (jpeg, png, pdf) -> sözleşmedeki (prolab3final.pdf, 5.2) JSON
GET  /health   servis ayakta mı
"""

import logging
import time

from fastapi import FastAPI, File, UploadFile

import digits
import layout
import sections
import textfix
from ocr_engine import read_boxes, reader
from page import UnreadableFile, load_page, to_points

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s")
log = logging.getLogger("ocr")

app = FastAPI(title="Staj Evrak OCR")


@app.on_event("startup")
def warm_up() -> None:
    # Model ilk istekte değil açılışta yüklenir; böylece ilk yükleme beklemez.
    started = time.perf_counter()
    reader()
    log.info("OCR modeli yüklendi (%.1f sn)", time.perf_counter() - started)


@app.get("/health")
def health() -> dict:
    return {"status": "ok"}


@app.post("/analyze")
async def analyze(file: UploadFile = File(...)) -> dict:
    started = time.perf_counter()
    data = await file.read()

    try:
        page = load_page(data, file.filename or "")
    except UnreadableFile as ex:
        return _unreadable(str(ex))

    boxes = read_boxes(page)
    if not boxes:
        return _unreadable("Belgede okunabilir yazı bulunamadı.")

    for box in boxes:
        box.text = textfix.fix(box.text)

    masks = sections.Page(page)
    checkboxes = sections.apply_checkboxes(masks, boxes)   # kutu metinlerini "2-☒" yapar
    found_sections = sections.detect_sections(masks, boxes)
    digits.reread(masks, boxes)   # sayı alanlarını yalnız rakamla yeniden okur

    cells = layout.to_cells(boxes, layout.horizontal_lines(page), to_points(page))
    result = {
        "readable": True,
        "reason": None,
        "lines": layout.to_lines(cells),
        "cells": cells,
        "sections": found_sections,
        "checkboxes": checkboxes,
    }
    log.info("%s okundu: %d kutu, %.1f sn", file.filename, len(boxes), time.perf_counter() - started)
    return result


def _unreadable(reason: str) -> dict:
    return {"readable": False, "reason": reason, "lines": [], "cells": [], "sections": {}, "checkboxes": {}}
