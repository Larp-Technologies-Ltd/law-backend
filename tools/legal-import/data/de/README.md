# Deutschland: Offline-Rechtsquellen

Der `manifest.json`-Satz ist lokal und offline prüfbar. Er enthält BSIG und
BDSG als UTF-8-Extraktionen sowie SHA-256 über die exakten Dateibytes.
Validierung (ohne Netzwerk und ohne Datenbank):

```sh
python3 tools/legal-import/import_legal.py \
  --manifest tools/legal-import/data/de/manifest.json
```

## Quellen und Abgrenzung

- **BSIG 2025**: amtliche Verkündung, BGBl. 2025 I Nr. 301,
  ausgefertigt am 02.12.2025, veröffentlicht am 05.12.2025. Die Datei enthält
  Artikel 1 (BSI-Gesetz) einschließlich Anlagen 1 und 2, nicht die späteren
  Änderungen des Änderungsgesetzes. Inkrafttreten laut Artikel 30: 06.12.2025.
  Quelle: [Regelungstext (PDF)](https://www.recht.bund.de/bgbl/1/2025/301/regelungstext.pdf?__blob=publicationFile&v=3).
- **BDSG**: konsolidierter PDF-Text von Gesetze-im-Internet. Der PDF-Kopf
  nennt als Stand die Änderung vom 03.07.2026 (BGBl. 2026 I Nr. 199).
  Quelle: [BDSG (PDF)](https://www.gesetze-im-internet.de/bdsg_2018/BDSG.pdf).
  Dies ist keine Originalverkündung und kein historischer Stand zum 2018-05-25.

Die veröffentlichten PDFs sind maßgebliche Vergleichsquellen. Die `.txt`-Dateien
wurden mit Poppler `pdftotext -layout -enc UTF-8` extrahiert; beim BSIG wurden
nur die Grenzen von Artikel 1 verwendet. Seitenumbrüche und einzelne
Layoutdetails können sich von der PDF-Darstellung unterscheiden. Vor Zitierung
ist der betreffende Wortlaut in der PDF zu kontrollieren. Die Manifest-Prüfung
bestätigt Integrität der lokalen Textbytes und Importierbarkeit, nicht die
rechtliche Aktualität. Änderungen an einem Text erfordern eine erneute
Quellenprüfung und Aktualisierung des SHA-256 im Manifest.

Import in eine Datenbank ist ausdrücklich nicht Teil dieser Offline-Prüfung.
Bei einem späteren Import bleiben die Dokumenttypen `Law`; beide Einträge
werden als eigene Akte mit je Version 1 ausgewählt.
