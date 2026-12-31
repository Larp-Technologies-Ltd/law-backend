#!/usr/bin/env python3
"""Build a pinned offline manifest and texts for Ukrainian laws from the
Verkhovna Rada open-data API snapshots.

The originals are fetched once, manually, from the official API of the
Verkhovna Rada open data portal (IPS "Законодавство України"):

    curl -A "OpenData" -o rada-393-96-vr.txt \
        "https://data.rada.gov.ua/laws/show/393/96-%D0%B2%D1%80.txt"

The API requires the fixed User-Agent token ``OpenData`` and serves the
current consolidated text of each act. This script never connects to the
network: it verifies the SHA-256 of the saved originals, normalizes line
endings, checks the document structure (title, VVR citation, article
numbering, signature block) and writes the texts plus manifest.json.

Normalization is deliberately minimal and is repeated in every manifest
description: CRLF is converted to LF, trailing whitespace of each line is
removed and repeated empty lines are collapsed. Article wording is kept
verbatim, including the IPS export quirks of superscript article numbers
("Стаття 19¹" as "Стаття 191." in Law 2657-XII, "Стаття 23¹" as
"Стаття 231." in Law 393/96-ВР).
"""

import hashlib
import json
import re
import sys
from pathlib import Path


FETCHED_ON = "2026-12-31"
# actId values are assigned once and must not change between imports.
LAWS = {
    "rada-393-96-vr.txt": {
        "nreg": "393/96-%D0%B2%D1%80",
        "number": "393/96-ВР",
        "title": "№393/96-ВР Про звернення громадян",
        "title_line": "Про звернення громадян",
        "vvr": "(Відомості Верховної Ради України (ВВР), 1996, № 47, ст.256)",
        "adopted_at": "1996-10-02",
        "effective_note": ("Введено в дію Постановою ВР № 394/96-ВР від 02.10.96 "
                           "(ВВР, 1996, № 47, ст.257); дата самостійно не підтверджена."),
        "articles": set(range(1, 29)) | {231},  # 231 = article 23¹ per the IPS export
        "source_sha256": "6aa32ba093f7108e6e6432b6ee36ff1d0aaeb7bf0f6e42da40250da211b44ef0",
        "quirk": ("Статтю 23¹ (електронна петиція) експорт IPS передає як «Стаття 231»; "
                  "перехресне посилання в статті 5 має такий самий вигляд «статтею 231»."),
    },
    "rada-2657-xii.txt": {
        "nreg": "2657-12",
        "number": "2657-XII",
        "title": "№2657-XII Про інформацію",
        "title_line": "Про інформацію",
        "vvr": "(Відомості Верховної Ради України (ВВР), 1992, № 48, ст.650)",
        "adopted_at": "1992-10-02",
        "effective_note": ("Введено в дію Постановою ВР № 2658-XII від 02.10.92 "
                           "(ВВР, 1992, № 48, ст.651); дата самостійно не підтверджена."),
        "articles": set(range(1, 32)) | {191},  # 191 = article 19¹ per the IPS export
        "source_sha256": "e6ff3a28fac1c423fdadf451596617e8269b719bf07504c5b0a1502724567a63",
    },
    "rada-2297-vi.txt": {
        "nreg": "2297-17",
        "number": "2297-VI",
        "title": "№2297-VI Про захист персональних даних",
        "title_line": "Про захист персональних даних",
        "vvr": "(Відомості Верховної Ради України (ВВР), 2010, № 34, ст. 481)",
        "adopted_at": "2010-06-01",
        "effective_note": ("Дату набрання чинності окремо не підтверджено; "
                           "закон опубліковано у ВВР, 2010, № 34, ст. 481."),
        "articles": set(range(1, 31)),
        "source_sha256": "47f0b045755dac638963540e75b6571aaaad1c84528fb300de863fdfd3ea7d23",
    },
    "rada-80-94-vr.txt": {
        "nreg": "80/94-%D0%B2%D1%80",
        "number": "80/94-ВР",
        "title": "№80/94-ВР Про захист інформації в інформаційно-комунікаційних системах",
        "title_line": "Про захист інформації в інформаційно-комунікаційних системах",
        "vvr": "(Відомості Верховної Ради України (ВВР), 1994, № 31, ст.286)",
        "adopted_at": "1994-07-05",
        "effective_note": ("Введено в дію Постановою ВР № 81/94-ВР від 05.07.94 "
                           "(ВВР, 1994, № 31, ст.287); дата самостійно не підтверджена."),
        "articles": set(range(1, 14)),
        "source_sha256": "8d0761bb351a3818c9f566d8bc79995edf12f0b22baf530c73a955ce966714fe",
        "quirk": ("Назву змінено Законом № 1089-IX від 16.12.2020 з «...інформаційно-"
                  "телекомунікаційних системах» на чинну назву; оригінальну назву див. "
                  "у тексті документа."),
    },
}

FETCH_URL = "https://data.rada.gov.ua/laws/show/{nreg}.txt"
CARD_URL = "https://zakon.rada.gov.ua/laws/show/{nreg}"


def sha256(data):
    return hashlib.sha256(data).hexdigest()


def normalize(raw):
    text = raw.decode("utf-8", errors="strict").replace("\r\n", "\n")
    if "\r" in text:
        raise ValueError("Stray carriage return outside CRLF pairs")
    lines = [line.rstrip() for line in text.split("\n")]
    result = []
    for line in lines:
        if not line and (not result or not result[-1]):
            continue
        result.append(line)
    while result and not result[-1]:
        result.pop()
    return "\n".join(result) + "\n"


def verify(name, law, text):
    lines = text.split("\n")
    if lines[0] != "ЗАКОН УКРАЇНИ":
        raise ValueError(f"{name}: unexpected first line {lines[0]!r}")
    if lines[1] != law["title_line"]:
        raise ValueError(f"{name}: unexpected title line {lines[1]!r}")
    if law["vvr"] not in text:
        raise ValueError(f"{name}: VVR citation not found")
    found = {int(match.group(1)) for match in re.finditer(r"(?m)^Стаття (\d+)\.", text)}
    if found != law["articles"]:
        raise ValueError(
            f"{name}: article mismatch missing={sorted(law['articles'] - found)} "
            f"extra={sorted(found - law['articles'])}"
        )
    if "Президент України" not in text or f"№ {law['number']}" not in text:
        raise ValueError(f"{name}: signature block not found")


def main():
    if len(sys.argv) != 3:
        raise SystemExit("usage: prepare_rada.py SOURCE_DIR OUTPUT_DIR")
    source_dir, out_dir = Path(sys.argv[1]), Path(sys.argv[2])
    manifest = []
    for name, law in LAWS.items():
        path = source_dir / name
        if not path.is_file():
            raise SystemExit(f"missing original: {path}")
        raw = path.read_bytes()
        source_hash = sha256(raw)
        if source_hash != law["source_sha256"]:
            raise SystemExit(f"{name}: source SHA-256 mismatch: {source_hash}")
        text = normalize(raw)
        verify(name, law, text)
        text_bytes = text.encode("utf-8")
        text_hash = sha256(text_bytes)
        out_dir.mkdir(parents=True, exist_ok=True)
        (out_dir / name).write_bytes(text_bytes)
        fetch_url = FETCH_URL.format(nreg=law["nreg"])
        description = (
            f"Украинский язык. Сводный текст IPS «Законодавство України» Верховной Рады "
            f"Украины, получен {FETCHED_ON} через официальный API портала открытых данных ВР "
            f"({fetch_url}, User-Agent: OpenData). Каноническая карточка акта: "
            f"{CARD_URL.format(nreg=law['nreg'])}. {law['vvr']} {law['effective_note']} "
            f"Даты публикации и действия не подтверждены и оставлены пустыми. "
            f"Нормализация: CRLF→LF, удалены хвостовые пробелы строк; формулировки статей "
            f"сохранены дословно. "
            + law.get("quirk", "")
            + " Снимок не устанавливает чинність норми на текущую дату; "
            "перед использованием сверяйте с офіційной публикацией."
        )
        manifest.append({
            "code": "UA",
            "country": "Украина",
            "title": law["title"],
            "publisher": "Верховна Рада України — портал відкритих даних (IPS «Законодавство України»)",
            "url": fetch_url,
            "description": description,
            "actId": {
                "rada-393-96-vr.txt": "dc0b2632-ec74-4ebf-ac7c-ec0533707c59",
                "rada-2657-xii.txt": "2daa137f-399e-4ddb-b8c5-224e84c9b387",
                "rada-2297-vi.txt": "649b6dc5-82b7-4229-82b3-38d9298c00d7",
                "rada-80-94-vr.txt": "ae8f370e-d673-4310-9fb0-3d7e22c014d2",
            }[name],
            "documentType": "Law",
            "adoptedAt": law["adopted_at"],
            "textFile": name,
            "contentSha256": text_hash,
            "publishedAt": None,
            "select": True,
            "version": 1,
        })
        print(f"{name}: source {source_hash}")
        print(f"  text {len(text_bytes)} bytes; sha256 {text_hash}; "
              f"articles verified: {len(law['articles'])}")
    (out_dir / "manifest.json").write_text(
        json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"
    )
    print(f"manifest: {out_dir / 'manifest.json'} ({len(manifest)} entries)")


if __name__ == "__main__":
    main()