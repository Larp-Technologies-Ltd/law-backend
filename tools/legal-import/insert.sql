-- Template for import_legal.py. Requires the migrated Compose database.
BEGIN;
SET LOCAL search_path = pg_catalog, public;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '60s';

-- Serialize with writers: URL and (country, title) have no unique indexes.
LOCK TABLE public."Countries", public."Topics", public."LawSources",
           public."LegalDocuments", public."LegalDocumentLawSources"
    IN SHARE ROW EXCLUSIVE MODE;

DO $import$
DECLARE
    item record;
    country_id uuid;
    topic_id uuid;
    topic_name CONSTANT text := 'Конституционное право';
    inserted integer := 0;
BEGIN
    IF current_database() <> 'law' THEN
        RAISE EXCEPTION 'Expected database law';
    END IF;
    INSERT INTO "Topics" ("Id", "Name", "CreatedAtUtc")
    VALUES (gen_random_uuid(), topic_name, now()) ON CONFLICT ("Name") DO NOTHING;
    SELECT "Id" INTO STRICT topic_id FROM "Topics" WHERE "Name" = topic_name;

    FOR item IN
        SELECT * FROM jsonb_to_recordset(convert_from(decode('__HEX__', 'hex'), 'UTF8')::jsonb)
        AS r(code text, country text, title text, publisher text, url text,
             description text, content text, doc_id uuid, source_id uuid)
    LOOP
        INSERT INTO "Countries" ("Id", "Code", "Name", "CreatedAtUtc")
        VALUES (gen_random_uuid(), item.code, item.country, now())
        ON CONFLICT ("Code") DO NOTHING;
        SELECT "Id" INTO STRICT country_id FROM "Countries" WHERE "Code" = item.code;

        IF EXISTS (SELECT FROM "LawSources" WHERE "Url" = item.url AND "Id" <> item.source_id)
           OR EXISTS (SELECT FROM "LegalDocuments"
                      WHERE "CountryId" = country_id AND "Title" = item.title AND "Id" <> item.doc_id)
        THEN
            RAISE EXCEPTION '%: existing URL or title with another ID', item.code;
        END IF;

        IF EXISTS (SELECT FROM "LegalDocuments" WHERE "Id" = item.doc_id)
           OR EXISTS (SELECT FROM "LawSources" WHERE "Id" = item.source_id)
        THEN
            IF NOT EXISTS (
                SELECT FROM "LegalDocuments" d
                JOIN "LegalDocumentLawSources" l ON l."LegalDocumentsId" = d."Id"
                JOIN "LawSources" s ON s."Id" = l."LawSourcesId"
                WHERE d."Id" = item.doc_id AND s."Id" = item.source_id
                  AND d."CountryId" = country_id AND d."TopicId" = topic_id
                  AND d."Title" = item.title AND d."Content" = item.content
                  AND d."Description" = item.description AND d."Type" = 'Constitution'
                  AND d."AdoptedAt" IS NULL AND d."EffectiveFrom" IS NULL AND d."EffectiveTo" IS NULL
                  AND s."Url" = item.url AND s."Title" = item.title AND s."Name" = item.title
                  AND s."Publisher" = item.publisher AND s."Description" = item.description
                  AND s."Type" = 'OfficialPublication' AND s."PublishedAt" IS NULL
            ) THEN
                RAISE EXCEPTION '%: incomplete or modified record; inspect manually', item.code;
            END IF;
        ELSE
            INSERT INTO "LawSources"
                ("Id", "Name", "Title", "Url", "Publisher", "Type", "Description", "CreatedAtUtc")
            VALUES (item.source_id, item.title, item.title, item.url, item.publisher,
                    'OfficialPublication', item.description, now());
            INSERT INTO "LegalDocuments"
                ("Id", "Title", "Description", "Content", "Type", "CountryId", "TopicId", "CreatedAtUtc")
            VALUES (item.doc_id, item.title, item.description, item.content,
                    'Constitution', country_id, topic_id, now());
            INSERT INTO "LegalDocumentLawSources" ("LawSourcesId", "LegalDocumentsId")
            VALUES (item.source_id, item.doc_id);
            inserted := inserted + 1;
        END IF;

        IF NOT EXISTS (SELECT FROM "DocumentSearchFragments"
                       WHERE "DocumentId" = item.doc_id AND "SearchVector" <> ''::tsvector) THEN
            RAISE EXCEPTION '%: missing search fragments; check migrations', item.code;
        END IF;
    END LOOP;
    RAISE NOTICE 'New documents: %', inserted;
END;
$import$;
COMMIT;
