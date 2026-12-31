#!/usr/bin/env python3
"""Build a pinned, offline Law 2939-VI manifest and text from the Ministry DOCX."""

import hashlib
import io
import json
import re
import sys
from pathlib import Path
from zipfile import ZipFile

from xml.etree import ElementTree as etree


SOURCE_SHA256 = "96acb8043a010461496eed47534c1b4bf48011d50b9e426487167c2a454e1d51"
SOURCE_URL = "https://minjust.gov.ua/files/general/2025/12/05/20251205233622-86.docx"
ACT_ID = "cb67a1de-78d2-4f61-b06b-45d452cb1339"
TEXT_SHA256 = "f2d3cdd478ddfc14c08298d7a5efcf8ce4f131e4ed42f258151ee920971ffe74"
W = "{http://schemas.openxmlformats.org/wordprocessingml/2006/main}"
EXPECTED_ARTICLES = set(range(1, 25)) | {101, 151}


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def paragraph_text(paragraph):
    pieces = []
    def walk(node):
        if node.tag == W + "t":
            pieces.append(node.text or "")
        elif node.tag == W + "tab":
            pieces.append("\t")
        elif node.tag in (W + "br", W + "cr"):
            pieces.append("\n")
        elif node.tag == W + "r":
            props = node.find(W + "rPr")
            align = props.find(W + "vertAlign") if props is not None else None
            if align is not None and align.get(W + "val") == "superscript":
                value = "".join(text.text or "" for text in node.findall(".//" + W + "t")).strip()
                if value:
                    pieces.append("-" + value)
            else:
                for child in node:
                    walk(child)
        else:
            for child in node:
                walk(child)
    walk(paragraph)
    return "".join(pieces).strip()


def extract(data):
    with ZipFile(io.BytesIO(data)) as archive:
        xml = etree.fromstring(archive.read("word/document.xml"))
    paragraphs = xml.findall(W + "body//" + W + "p")
    lines = [paragraph_text(p) for p in paragraphs]
    text = "\n\n".join(line for line in lines if line).strip() + "\n"
    found = set()
    for match in re.finditer(r"(?m)^Стаття\s+(\d+)(?:[-\s]+(\d+))?\.", text):
        number = int(match.group(1))
        if match.group(2):
            number = number * 10 + int(match.group(2))
        found.add(number)
    if found != EXPECTED_ARTICLES:
        raise ValueError(f"Article coverage mismatch: missing={sorted(EXPECTED_ARTICLES-found)} extra={sorted(found-EXPECTED_ARTICLES)}")
    if "від 25 березня 2025 року N 4321-IX" not in text:
        raise ValueError("The stated latest amendment 4321-IX was not found")
    return text


def main():
    if len(sys.argv) != 3:
        raise SystemExit("usage: prepare_2939.py SOURCE.docx OUTPUT_DIR")
    source, out_dir = Path(sys.argv[1]), Path(sys.argv[2])
    data = source.read_bytes()
    source_hash = sha256(data)
    if source_hash != SOURCE_SHA256:
        raise SystemExit(f"Source SHA-256 mismatch: {source_hash}")
    text = extract(data)
    text_bytes = text.encode("utf-8")
    text_hash = sha256(text_bytes)
    if text_hash != TEXT_SHA256:
        raise SystemExit(f"Extracted text SHA-256 mismatch: {text_hash}")
    out_dir.mkdir(parents=True, exist_ok=True)
    text_name = "2939.txt"
    manifest = [{
        "code": "UA",
        "country": "Украина",
        "title": "№2939-VI Про доступ до публічної інформації",
        "publisher": "Ministry of Justice of Ukraine",
        "url": SOURCE_URL,
        "description": (
            "Ukrainian-language text supplied by the Ministry of Justice of Ukraine; "
            "includes amendments through 4321-IX of 2025-03-25. This extracted snapshot "
            "does not establish the law's currentness, legal force, or applicability; "
            "verify the current official text before relying on it."
        ),
        "actId": ACT_ID,
        "documentType": "Law",
        "adoptedAt": "2011-01-13",
        "textFile": text_name,
        "contentSha256": text_hash,
        "publishedAt": None,
        "select": True,
        "version": 1,
    }]
    (out_dir / text_name).write_bytes(text_bytes)
    (out_dir / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"source sha256: {source_hash}")
    print(f"text bytes: {len(text_bytes)}; sha256: {text_hash}")
    print(f"articles verified: {len(EXPECTED_ARTICLES)}")


if __name__ == "__main__":
    main()
