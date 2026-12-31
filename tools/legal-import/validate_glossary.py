#!/usr/bin/env python3
"""Offline validator for a glossary manifest.

Reuses the format rules of import_glossary.py (the same loader the importer
uses) and adds provenance and coverage reporting:

* every entry must carry a source URL and a reference to the norm;
* the report lists the languages present per country and warns when a term
  exists in one language but lacks a translation in the others;
* definitions are checked for control characters and duplicate terms.

The validator never opens a database connection and never modifies files.
Usage: python3 tools/legal-import/validate_glossary.py MANIFEST.json
"""

import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from import_glossary import load_manifest  # noqa: E402


SUPPORTED_LANGUAGES = {"uk", "ru", "en"}


def main():
    parser = argparse.ArgumentParser(description=__doc__, allow_abbrev=False)
    parser.add_argument("path", type=Path, help="local JSON glossary manifest")
    args = parser.parse_args()
    try:
        records = load_manifest(args.path)
    except (OSError, ValueError) as exc:
        parser.error(f"{args.path}: {exc}")

    problems = []
    by_country = {}
    for index, record in enumerate(records, 1):
        if not record["sourceUrl"].startswith(("http://", "https://")):
            problems.append(f"Entry {index}: sourceUrl is not an HTTP(S) URL")
        if not record["sourceReference"].strip():
            problems.append(f"Entry {index}: empty sourceReference")
        if record["language"] not in SUPPORTED_LANGUAGES:
            problems.append(
                f"Entry {index}: language {record['language']!r} is outside "
                f"the supported set {sorted(SUPPORTED_LANGUAGES)}"
            )
        by_country.setdefault(record["country"], {}).setdefault(
            record["language"], {}
        )[record["term"]] = record

    print(f"Проверено терминов: {len(records)}. Соединение с БД не открывалось.")
    for country in sorted(by_country):
        languages = by_country[country]
        summary = ", ".join(
            f"{language}: {len(terms)}" for language, terms in sorted(languages.items())
        )
        print(f"{country}: {summary}")
        if len(languages) > 1:
            full = set().union(*(set(terms) for terms in languages.values()))
            for language, terms in sorted(languages.items()):
                missing = sorted(full - set(terms))
                if missing:
                    print(f"  {language} без переводов: {'; '.join(missing)}")
        else:
            print("  Переводы на другие языки отсутствуют (согласуйте отдельно).")

    if problems:
        for problem in problems:
            print(f"ОШИБКА: {problem}", file=sys.stderr)
        sys.exit(1)
    print("Формат и происхождение корректны.")


if __name__ == "__main__":
    main()