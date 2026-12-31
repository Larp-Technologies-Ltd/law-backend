"""Validate pinned constitutional texts or an offline manifest. Only --apply opens PostgreSQL."""

import argparse
from datetime import date
import hashlib
import json
from pathlib import Path
import re
import subprocess
import sys
from urllib.parse import urlsplit
from urllib.request import urlopen
from uuid import NAMESPACE_URL, UUID, uuid5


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


def pinned_document_id(url):
    return str(uuid5(NAMESPACE_URL, url + "#law-document"))


PINNED_CODES = {pinned_document_id(source[3]): code for code, source in SOURCES.items()}
MANIFEST_FIELDS = {
    "code": 2, "country": 256, "title": 256, "publisher": 256,
    "url": 2048, "description": 4096,
}
MANIFEST_DATES = {
    "adoptedAt": "adopted_at", "effectiveFrom": "effective_from",
    "effectiveTo": "effective_to", "publishedAt": "published_at",
}


def fetch(url, path):
    if path:
        with path.open("rb") as stream:
            return stream.read(MAX_BYTES + 1)
    with urlopen(url, timeout=35) as response:
        if response.status != 200 or response.url != url:
            raise ValueError(f"Unexpected HTTP response: {response.status} {response.url}")
        return response.read(MAX_BYTES + 1)


def us_text(data):
    from lxml import html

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
    doc_id = pinned_document_id(url)
    description = (status + " Актуальность и юридическая сила не проверены. "
                   "Автоматическое извлечение; сверяйте с первоисточником. "
                   f"SHA-256 текста: {checksum}")
    return dict(code=code, country=country, title=title, publisher=publisher, url=url,
                 description=description, content=text, document_type="Constitution",
                 doc_id=doc_id, source_id=str(uuid5(NAMESPACE_URL, url)),
                 act_id=doc_id, version=1, content_sha256=checksum,
                 is_selected=True, allow_legacy=True, requires_baseline=False)


def unique_json_object(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"Duplicate JSON field {key!r}")
        result[key] = value
    return result


def validate_publication_url(url):
    parts = urlsplit(url)
    if (parts.scheme not in {"http", "https"} or not parts.hostname
            or re.search(r"[\s\\\x00-\x1f\x7f]", url)):
        raise ValueError("url must be an absolute HTTP(S) URL")
    if parts.username is not None or parts.password is not None:
        raise ValueError("url must not contain credentials")
    try:
        _ = parts.port
    except ValueError as exc:
        raise ValueError("url must use a valid port") from exc


def manifest_content(directory, name, checksum):
    if (not isinstance(name, str) or name in {"", ".", ".."}
            or any(separator in name for separator in ("/", "\\", "\0", ":"))):
        raise ValueError("textFile must be a basename beside the manifest")
    try:
        path = (directory / name).resolve(strict=True)
    except RuntimeError as exc:
        raise ValueError(f"Cannot resolve textFile {name!r}: {exc}") from exc
    if path.parent != directory or not path.is_file():
        raise ValueError("textFile must point to a regular file beside the manifest")
    with path.open("rb") as stream:
        data = stream.read(MAX_BYTES + 1)
    if not 0 < len(data) <= MAX_BYTES:
        raise ValueError("textFile is empty or oversized")
    if not isinstance(checksum, str) or not re.fullmatch(r"[0-9a-f]{64}", checksum):
        raise ValueError("contentSha256 must be 64 lowercase hexadecimal digits")
    if digest(data) != checksum:
        raise ValueError(f"textFile {name!r} does not match contentSha256")
    text = data.decode("utf-8")
    if not text.strip() or "\0" in text or len(text.encode("utf-16-le")) // 2 > 1048576:
        raise ValueError("textFile must contain nonempty UTF-8 text within the document length limit")
    return text


def manifest_record(item, directory):
    required = MANIFEST_FIELDS.keys() | {"textFile", "contentSha256", "actId", "version"}
    if not isinstance(item, dict):
        raise ValueError("Every manifest entry must be an object")
    if missing := required - item.keys():
        raise ValueError(f"Missing fields: {', '.join(sorted(missing))}")
    if unknown := item.keys() - required - MANIFEST_DATES.keys() - {"select", "documentType"}:
        raise ValueError(f"Unknown fields: {', '.join(sorted(unknown))}")

    document_type = item.get("documentType", "Constitution")
    if document_type not in ("Constitution", "Law"):
        raise ValueError("documentType must be Constitution or Law")
    record = {"document_type": document_type}
    for key, max_length in MANIFEST_FIELDS.items():
        value = item[key]
        if (not isinstance(value, str) or not value.strip() or "\0" in value
                or len(value.encode("utf-16-le")) // 2 > max_length):
            raise ValueError(f"{key} must be nonempty text (limit {max_length} UTF-16 units)")
        record[key] = value
    if not re.fullmatch(r"[A-Z]{2}", record["code"]):
        raise ValueError("code must be two uppercase ASCII letters")
    validate_publication_url(record["url"])

    raw_act_id = item["actId"]
    if not isinstance(raw_act_id, str) or not re.fullmatch(
        r"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}", raw_act_id
    ):
        raise ValueError("actId must be a hyphenated UUID")
    parsed_act_id = UUID(raw_act_id)
    if parsed_act_id.int == 0:
        raise ValueError("actId must not be the nil UUID")
    act_id = str(parsed_act_id)
    version = item["version"]
    if type(version) is not int or not 1 <= version <= 2147483647:
        raise ValueError("version must be an integer from 1 to 2147483647")
    known_code = PINNED_CODES.get(act_id)
    if known_code and (version < 2 or record["code"] != known_code):
        raise ValueError(f"Pinned act {act_id} requires code {known_code} and version >= 2")
    if known_code and document_type != "Constitution":
        raise ValueError(f"Pinned act {act_id} requires documentType Constitution")
    is_selected = item.get("select", False)
    if type(is_selected) is not bool:
        raise ValueError("select must be a Boolean")

    for key, column in MANIFEST_DATES.items():
        value = item.get(key)
        if value is not None:
            if not isinstance(value, str) or not re.fullmatch(r"[0-9]{4}-[0-9]{2}-[0-9]{2}", value):
                raise ValueError(f"{key} must be an ISO date (YYYY-MM-DD) or null")
            try:
                date.fromisoformat(value)
            except ValueError as exc:
                raise ValueError(f"{key}: {exc}") from exc
        record[column] = value
    start, end = record["effective_from"], record["effective_to"]
    if start is not None and end is not None and end < start:
        raise ValueError("effectiveTo must not precede effectiveFrom")

    checksum = item["contentSha256"]
    revision_key = f"{act_id}:{version}"
    return dict(record, content=manifest_content(directory, item["textFile"], checksum),
                doc_id=str(uuid5(NAMESPACE_URL, revision_key + "#law-document")),
                source_id=str(uuid5(NAMESPACE_URL, revision_key + "#law-source")),
                act_id=act_id, version=version, content_sha256=checksum,
                is_selected=is_selected, allow_legacy=False, requires_baseline=bool(known_code))


def load_manifest(path):
    directory = path.parent.resolve(strict=True)
    with path.open(encoding="utf-8") as stream:
        items = json.load(stream, object_pairs_hook=unique_json_object)
    if not isinstance(items, list) or not items:
        raise ValueError("Expected a nonempty JSON array")

    versions = set()
    countries = {}
    act_codes = dict(PINNED_CODES)
    act_types = {}
    urls = {source[3]: pinned_document_id(source[3]) for source in SOURCES.values()}
    titles = {(code, source[1]): urls[source[3]] for code, source in SOURCES.items()}
    records = []
    for index, item in enumerate(items, 1):
        try:
            record = manifest_record(item, directory)
            act_id, version, code = record["act_id"], record["version"], record["code"]
            if (act_id, version) in versions:
                raise ValueError(f"Duplicate revision {act_id} v{version}")
            if act_types.setdefault(act_id, record["document_type"]) != record["document_type"]:
                raise ValueError(f"Conflicting documentType for act {act_id}")
            if (act_codes.setdefault(act_id, code) != code
                    or countries.setdefault(code, record["country"]) != record["country"]):
                raise ValueError("Conflicting country for the act or country code")
            if (urls.setdefault(record["url"], act_id) != act_id
                    or titles.setdefault((code, record["title"]), act_id) != act_id):
                raise ValueError("Publication URL or country/title is shared by different acts")
        except (OSError, ValueError) as exc:
            raise ValueError(f"Entry {index}: {exc}") from exc
        versions.add((act_id, version))
        records.append(record)
    return records


def apply(records, ssh_host=None, *, template="insert.sql"):
    # Only hex digits enter the SQL template; no payload text becomes SQL or psql commands.
    payload = json.dumps(records, ensure_ascii=False).encode().hex()
    sql = (HERE / template).read_text(encoding="utf-8").replace("__HEX__", payload)
    if ssh_host:
        if not re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9._-]*", ssh_host):
            raise ValueError("Invalid SSH host alias")
        command = [
            "ssh", "-o", "BatchMode=yes", "-o", "StrictHostKeyChecking=yes",
            "-o", "ConnectTimeout=15", "--", ssh_host,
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
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--from-dir", type=Path, help="read previously saved originals offline")
    mode.add_argument("--manifest", type=Path, help="validate a local JSON manifest and its UTF-8 text files offline")
    parser.add_argument("--country", type=str.upper, choices=SOURCES,
                        help="select one pinned country instead of all four; incompatible with --manifest")
    parser.add_argument("--save-to", type=Path, help="save originals and extracted texts in a NEW directory")
    parser.add_argument("--ssh-host", help="SSH alias for deployed law-backend database")
    args = parser.parse_args()
    if args.ssh_host and not args.apply:
        parser.error("--ssh-host requires --apply")
    if args.manifest and args.save_to:
        parser.error("--manifest cannot be combined with --save-to")
    if args.manifest and args.country:
        parser.error("--manifest cannot be combined with --country")
    if args.manifest:
        try:
            records = load_manifest(args.manifest)
        except (OSError, ValueError) as exc:
            parser.error(f"{args.manifest}: {exc}")
        for record in records:
            print(record["code"], record["act_id"], record["version"], record["content_sha256"],
                  record["url"], flush=True)
    else:
        records = load_pinned(args, parser)
    if args.apply:
        apply(records, args.ssh_host)
    else:
        print("Проверка завершена. Соединение с БД не открывалось.")


def load_pinned(args, parser):
    records, files = [], {}
    codes = (args.country,) if args.country else SOURCES
    for code in codes:
        source = SOURCES[code]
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
    return records


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
