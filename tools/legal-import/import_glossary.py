"""Validate an offline glossary manifest. Only --apply opens PostgreSQL."""

import argparse
import json
from pathlib import Path
import re
import subprocess
import sys
from uuid import UUID

from import_legal import apply, unique_json_object, validate_publication_url


FIELDS = {
    "country": 2, "countryName": 256, "language": 2, "term": 256,
    "definition": 8192, "sourceUrl": 2048, "sourceReference": 256,
}


def read_text(item, field, limit, *, trim=True):
    value = item[field]
    if isinstance(value, str):
        if trim:
            value = value.strip()
        try:
            if value.strip() and "\0" not in value and len(value.encode("utf-16-le")) // 2 <= limit:
                return value
        except UnicodeEncodeError as exc:
            raise ValueError(f"{field} contains invalid Unicode") from exc
    raise ValueError(f"{field} must be nonempty text without NUL (limit {limit} UTF-16 units)")


def glossary_record(item):
    if not isinstance(item, dict):
        raise ValueError("Every glossary entry must be an object")
    if missing := FIELDS.keys() - item.keys():
        raise ValueError(f"Missing fields: {', '.join(sorted(missing))}")
    if unknown := item.keys() - FIELDS.keys() - {"legacyId"}:
        raise ValueError(f"Unknown fields: {', '.join(sorted(unknown))}")

    exact_fields = {"term", "definition"} if "legacyId" in item else set()
    record = {
        field: read_text(item, field, limit, trim=field not in exact_fields)
        for field, limit in FIELDS.items()
    }
    for field in ("country", "language"):
        if not re.fullmatch(r"[A-Za-z]{2}", record[field]):
            raise ValueError(f"{field} must be two ASCII letters")
    record["country"] = record["country"].upper()
    record["language"] = record["language"].lower()
    try:
        validate_publication_url(record["sourceUrl"])
    except ValueError as exc:
        raise ValueError(f"Invalid sourceUrl: {exc}") from exc

    if "legacyId" in item:
        value = read_text(item, "legacyId", 36)
        if not re.fullmatch(r"[0-9a-fA-F]{8}-(?:[0-9a-fA-F]{4}-){3}[0-9a-fA-F]{12}", value):
            raise ValueError("legacyId must be a hyphenated UUID")
        legacy_id = UUID(value)
        if legacy_id.int == 0:
            raise ValueError("legacyId must not be the nil UUID")
        record["legacyId"] = str(legacy_id)
    return record


def load_manifest(path):
    with path.open(encoding="utf-8") as stream:
        items = json.load(stream, object_pairs_hook=unique_json_object)
    if not isinstance(items, list) or not items:
        raise ValueError("Expected a nonempty JSON array")

    scopes = set()
    countries = {}
    legacy_ids = set()
    records = []
    for index, item in enumerate(items, 1):
        try:
            record = glossary_record(item)
            country = record["country"]
            scope = (country, record["language"], record["term"])
            if scope in scopes:
                raise ValueError("Duplicate country, language and term")
            if countries.setdefault(country, record["countryName"]) != record["countryName"]:
                raise ValueError(f"Conflicting countryName for {country}")
            legacy_id = record.get("legacyId")
            if legacy_id is not None:
                if legacy_id in legacy_ids:
                    raise ValueError(f"Duplicate legacyId {legacy_id}")
                legacy_ids.add(legacy_id)
        except ValueError as exc:
            raise ValueError(f"Entry {index}: {exc}") from exc
        scopes.add(scope)
        records.append(record)
    return records


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("path", type=Path, help="local JSON glossary manifest")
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
        apply(records, args.ssh_host, template="insert_glossary.sql")
    else:
        print(f"Проверено терминов: {len(records)}. Соединение с БД не открывалось.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, subprocess.SubprocessError) as error:
        sys.exit(str(error))
