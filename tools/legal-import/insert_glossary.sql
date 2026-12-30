-- Template for import_glossary.py. Requires the glossary provenance migration.
BEGIN;
SET LOCAL search_path = pg_catalog, public;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '60s';

LOCK TABLE public."Countries", public."GlossaryTerms" IN SHARE ROW EXCLUSIVE MODE;

DO $import$
DECLARE
    item record;
    existing_term "GlossaryTerms"%ROWTYPE;
    country_id uuid;
    inserted integer := 0;
    promoted integer := 0;
    unchanged integer := 0;
BEGIN
    IF current_database() <> 'law' THEN
        RAISE EXCEPTION 'Expected database law';
    END IF;

    FOR item IN
        SELECT * FROM jsonb_to_recordset(convert_from(decode('__HEX__', 'hex'), 'UTF8')::jsonb)
        AS r(country text, "countryName" text, language text, term text, definition text,
             "sourceUrl" text, "sourceReference" text, "legacyId" uuid)
    LOOP
        INSERT INTO "Countries" ("Id", "Code", "Name", "CreatedAtUtc")
        VALUES (gen_random_uuid(), item.country, item."countryName", now())
        ON CONFLICT ("Code") DO NOTHING;
        SELECT "Id" INTO STRICT country_id FROM "Countries" WHERE "Code" = item.country;

        SELECT * INTO existing_term FROM "GlossaryTerms"
        WHERE "CountryId" = country_id AND "Language" = item.language AND "Term" = item.term;
        IF FOUND THEN
            IF existing_term."Term" COLLATE "C" IS DISTINCT FROM item.term
                OR existing_term."Definition" COLLATE "C" IS DISTINCT FROM item.definition
                OR existing_term."SourceUrl" COLLATE "C" IS DISTINCT FROM item."sourceUrl"
                OR existing_term."SourceReference" COLLATE "C" IS DISTINCT FROM item."sourceReference"
                OR (item."legacyId" IS NOT NULL AND existing_term."Id" <> item."legacyId")
            THEN
                RAISE EXCEPTION '%/%: conflicting glossary term %', item.country, item.language, item.term;
            END IF;
            unchanged := unchanged + 1;
        ELSIF item."legacyId" IS NOT NULL THEN
            UPDATE "GlossaryTerms"
            SET "CountryId" = country_id, "Language" = item.language,
                "SourceUrl" = item."sourceUrl", "SourceReference" = item."sourceReference"
            WHERE "Id" = item."legacyId" AND "CountryId" IS NULL AND "Language" IS NULL
                AND "Term" COLLATE "C" = item.term AND "Definition" COLLATE "C" = item.definition
                AND "SourceUrl" IS NULL AND "SourceReference" IS NULL;
            IF NOT FOUND THEN
                RAISE EXCEPTION 'Legacy glossary term % does not exist or does not match an unscoped term without provenance',
                    item."legacyId";
            END IF;
            promoted := promoted + 1;
        ELSE
            INSERT INTO "GlossaryTerms"
                ("Id", "Term", "Definition", "CountryId", "Language", "SourceUrl", "SourceReference", "CreatedAtUtc")
            VALUES (gen_random_uuid(), item.term, item.definition, country_id, item.language,
                    item."sourceUrl", item."sourceReference", now());
            inserted := inserted + 1;
        END IF;
    END LOOP;

    RAISE NOTICE 'Glossary terms: % inserted, % promoted, % unchanged', inserted, promoted, unchanged;
END;
$import$;
COMMIT;
