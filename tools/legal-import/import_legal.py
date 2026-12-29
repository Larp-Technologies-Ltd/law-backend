"""Validate four public constitutional texts. Only --apply opens PostgreSQL."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
from urllib.request import urlopen
from uuid import NAMESPACE_URL, uuid5

from lxml import html


HERE = Path(__file__).resolve().parent
MAX_BYTES = 4 * 1024 * 1024
SOURCES = {
    "UA": (
        "Украина", "Конституція України", "Конституційний Суд України",
        "https://ccu.gov.ua/sites/default/files/konstytuciya_ukrayiny_0.pdf",
        "uk: украинский. PDF КСУ перечисляет изменения по 3 сентября 2019 года.",
        "3aac72802f2c7bc17d981a91673c00016fb7852f658f806c9afe76e2e405f015",
    ),
    "US": (
        "США", "The Constitution of the United States (1787, Articles I–VII)",
        "U.S. National Archives",
        "https://www.archives.gov/founding-docs/constitution-transcript",
        "en: английский. Историческая транскрипция 1787 года: преамбула и статьи I–VII. "
        "Без подписей и последующих поправок; отдельные положения изменены или отменены.",
        "ffbd158eeb69d2de569031188153518f76f245b2b74f64f4b79fb389cfe60a69",
    ),
    "PL": (
        "Польша", "Konstytucja Rzeczypospolitej Polskiej z dnia 2 kwietnia 1997 r.",
        "Kancelaria Sejmu",
        "https://api.sejm.gov.pl/eli/acts/DU/1997/483/text/U/D19970483Lj.pdf",
        "pl: польский. Сводный текст Сейма (U), Dz.U. 1997 nr 78 poz. 483, "
        "отметка PDF 2015-01-07. Справочная редакция.",
        "9758dc31bcbcae253d0ac5499d1734954979d123397d61fc9773e287412d64b2",
    ),
    "NO": (
        "Норвегия", "The Constitution of the Kingdom of Norway (English, May 2018)",
        "Stortinget",
        "https://www.stortinget.no/globalassets/pdf/english/constitutionenglish.pdf",
        "en: английский перевод парламента с поправками по май 2018 года. "
        "Для правового применения необходима сверка с норвежским оригиналом.",
        "50c7323161ca73f378ab481ae132c448e02175c2a68e78fff8ed8095c0182351",
    ),
}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def fetch(url, path):
    if path:
        with path.open("rb") as stream:
            return stream.read(MAX_BYTES + 1)
    with urlopen(url, timeout=35) as response:
        if response.status != 200 or response.url != url:
            raise ValueError(f"Unexpected HTTP response: {response.status} {response.url}")
        return response.read(MAX_BYTES + 1)


def us_text(data):
    page = html.fromstring(data.decode("utf-8"))
    first, = page.xpath('//*[@id="block-system-main"]/p[contains(., "We the People")]')
    blocks = []
    for element in [first, *first.itersiblings()]:
        line = " ".join(element.text_content().split())
        blocks.append(line)
        if line.startswith("The Ratification of the Conventions"):
            break
    return "\n\n".join(blocks)


def pdf_text(code, data):
    raw = subprocess.run(
        ["pdftotext", "-layout", "-enc", "UTF-8", "-", "-"],
        input=data, stdout=subprocess.PIPE, check=True, timeout=30,
    ).stdout.decode("utf-8")
    pages = raw.rstrip().split("\f")
    if len(pages) != {"UA": 71, "PL": 56, "NO": 28}[code]:
        raise ValueError("Unexpected page count")
    result = []
    for number, page in enumerate(pages, 1):
        lines = page.strip().splitlines()
        if code == "UA":
            if lines.pop().strip() != str(number):
                raise ValueError("Unexpected UA footer")
        if code == "PL":
            if not re.fullmatch(rf"©Kancelaria Sejmu\s+s\. {number}/56", lines.pop(0)):
                raise ValueError("Unexpected PL header")
            if lines.pop().strip() != "2015-01-07":
                raise ValueError("Unexpected PL footer")
            if number == 1:
                # Isolate the first-page editorial sidebar from the preamble.
                start = next(i for i, line in enumerate(lines) if "Opracowano na" in line)
                end = next(i for i, line in enumerate(lines) if line.endswith("poz. 946."))
                for i in range(start, end + 1):
                    lines[i] = lines[i][:88]
        result.extend(" ".join(line.split()) for line in lines)
    text = re.sub(r"\n{3,}", "\n\n", "\n".join(result)).strip()
    pattern, last = {"UA": (r"Стаття (\d+)", 161), "PL": (r"Art\. (\d+)", 243),
                     "NO": (r"Article (\d+)", 121)}[code]
    missing = set(range(1, last + 1)) - set(map(int, re.findall("^" + pattern, text, re.M)))
    # The Ukrainian edition explicitly removes chapter VII.
    if missing != ({121, 122, 123} if code == "UA" else set()):
        raise ValueError(f"Unexpected article coverage: missing {sorted(missing)}")
    return text


def prepare(code, source, data):
    country, title, publisher, url, status, expected = source
    if not 0 < len(data) <= MAX_BYTES:
        raise ValueError("Empty or oversized response")
    # HTML navigation changes independently of the transcription.
    text = us_text(data) if code == "US" else None
    actual = digest(text.encode() if code == "US" else data)
    if actual != expected:
        raise ValueError(f"Source changed, review required: SHA-256 {actual}")
    if code != "US":
        text = pdf_text(code, data)
    if "\0" in text or "\ufffd" in text or not 24000 <= len(text.encode("utf-16-le")) // 2 <= 1048576:
        raise ValueError("Invalid extracted text")
    checksum = digest(text.encode())
    description = (status + " Актуальность и юридическая сила не проверены. "
                   "Автоматическое извлечение; сверяйте с первоисточником. "
                   f"SHA-256 текста: {checksum}")
    return dict(code=code, country=country, title=title, publisher=publisher, url=url,
                description=description, content=text,
                doc_id=str(uuid5(NAMESPACE_URL, url + "#law-document")),
                source_id=str(uuid5(NAMESPACE_URL, url)))


def apply(records, ssh_host=None):
    # Only hex digits enter the SQL template; no document text becomes SQL or psql commands.
    payload = json.dumps(records, ensure_ascii=False).encode().hex()
    sql = (HERE / "insert.sql").read_text(encoding="utf-8").replace("__HEX__", payload)
    if ssh_host:
        if not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9._-]*", ssh_host):
            raise ValueError("Invalid SSH host alias")
        command = [
            "ssh", "-o", "BatchMode=yes", "--", ssh_host,
            'id=$(docker ps -q --filter label=com.docker.compose.project=law-backend '
            '--filter label=com.docker.compose.service=postgres); '
            'test -n "$id" && test "$(printf "%s\\n" "$id" | wc -l)" -eq 1 && '
            'docker exec -i "$id" psql -X -w -v ON_ERROR_STOP=1 -U law -d law',
        ]
    else:
        command = ["docker", "compose", "-f", "docker-compose.yml", "exec", "-T", "postgres",
                   "psql", "-X", "-w", "-v", "ON_ERROR_STOP=1", "-U", "law", "-d", "law"]
    subprocess.run(
        command,
        cwd=HERE.parents[1], input=sql.encode(), check=True,
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("--apply", action="store_true", help="insert into the local Compose database")
    parser.add_argument("--from-dir", type=Path, help="read previously saved originals offline")
    parser.add_argument("--save-to", type=Path, help="save originals and extracted texts in a NEW directory")
    parser.add_argument("--ssh-host", help="SSH alias for deployed law-backend database")
    args = parser.parse_args()
    if args.ssh_host and not args.apply:
        parser.error("--ssh-host requires --apply")
    records, files = [], {}
    for code, source in SOURCES.items():
        name = code + (".html" if code == "US" else ".pdf")
        try:
            data = fetch(source[3], args.from_dir / name if args.from_dir else None)
            record = prepare(code, source, data)
        except (OSError, ValueError, subprocess.SubprocessError) as exc:
            parser.error(f"{code} {source[3]}: {exc}")
        files[name] = data
        files[code + ".txt"] = record["content"].encode()
        records.append(record)
        print(code, len(record["content"]), record["url"], record["description"], flush=True)
    if args.save_to:
        args.save_to.mkdir()
        for name, data in files.items():
            with (args.save_to / name).open("xb") as out:
                out.write(data)
    if args.apply:
        apply(records, args.ssh_host)
    else:
        print("Проверка завершена. Соединение с БД не открывалось.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
