"""Validate an offline article manifest. Only --apply opens PostgreSQL."""

import argparse
import json
from pathlib import Path
import re
import subprocess
import sys

from import_glossary import read_text
from import_legal import apply, unique_json_object, validate_publication_url


FIELDS = {
    "slug": 128, "language": 2, "title": 256, "summary": 1024,
    "body": 65536, "sourceUrl": 2048, "sourceReference": 256,
}


def article_record(item):
    if not isinstance(item, dict):
        raise ValueError("Every article entry must be an object")
    if missing := FIELDS.keys() - item.keys():
        raise ValueError(f"Missing fields: {', '.join(sorted(missing))}")
    if unknown := item.keys() - FIELDS.keys():
        raise ValueError(f"Unknown fields: {', '.join(sorted(unknown))}")

    record = {field: read_text(item, field, limit, trim=False) for field, limit in FIELDS.items()}
    if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", record["slug"]):
        raise ValueError("slug must match [a-z0-9]+(-[a-z0-9]+)*")
    record["language"] = record["language"].lower()
    if record["language"] not in {"uk", "ru", "en"}:
        raise ValueError("language must be uk, ru or en")
    try:
        validate_publication_url(record["sourceUrl"])
    except ValueError as exc:
        raise ValueError(f"Invalid sourceUrl: {exc}") from exc
    return record


def load_manifest(path):
    with path.open(encoding="utf-8") as stream:
        items = json.load(stream, object_pairs_hook=unique_json_object)
    if not isinstance(items, list) or not items:
        raise ValueError("Expected a nonempty JSON array")

    keys = set()
    records = []
    for index, item in enumerate(items, 1):
        try:
            record = article_record(item)
            key = (record["slug"], record["language"])
            if key in keys:
                raise ValueError(f"Duplicate slug and language: {key[0]}/{key[1]}")
        except ValueError as exc:
            raise ValueError(f"Entry {index}: {exc}") from exc
        keys.add(key)
        records.append(record)
    return records


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("path", type=Path, help="local JSON article manifest")
    parser.add_argument("--apply", action="store_true", help="import into the Compose database")
    parser.add_argument("--ssh-host", help="SSH alias for deployed law-backend database")
    args = parser.parse_args()
    if args.ssh_host and not args.apply:
        parser.error("--ssh-host requires --apply")
    try:
        records = load_manifest(args.path)
    except (OSError, ValueError) as exc:
        parser.error(f"{args.path}: {exc}")
    if args.apply:
        apply(records, args.ssh_host, template="insert_articles.sql")
    else:
        print(f"Проверено статей: {len(records)}. Соединение с БД не открывалось.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
