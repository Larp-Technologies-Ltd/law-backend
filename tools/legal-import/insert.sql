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
    existing_document "LegalDocuments"%ROWTYPE;
    country_id uuid;
    topic_id uuid;
    topic_name text;
    selected_act_id uuid;
    touched_acts uuid[] := '{}';
    unselected_act_id uuid;
    inserted integer := 0;
    upgraded integer := 0;
BEGIN
    IF current_database() <> 'law' THEN
        RAISE EXCEPTION 'Expected database law';
    END IF;
    FOR item IN
        SELECT * FROM jsonb_to_recordset(convert_from(decode('__HEX__', 'hex'), 'UTF8')::jsonb)
        AS r(code text, country text, title text, publisher text, url text,
             description text, content text, document_type text, doc_id uuid, source_id uuid,
             act_id uuid, version integer, content_sha256 text, published_at date,
             adopted_at date, effective_from date, effective_to date, is_selected boolean,
             allow_legacy boolean, requires_baseline boolean)
        ORDER BY act_id, version
    LOOP
        IF item.content_sha256 IS DISTINCT FROM encode(sha256(convert_to(item.content, 'UTF8')), 'hex') THEN
            RAISE EXCEPTION '% v%: content does not match SHA-256', item.act_id, item.version;
        END IF;
        CASE item.document_type
            WHEN 'Constitution' THEN topic_name := 'Конституционное право';
            WHEN 'Law' THEN topic_name := 'Информационное право';
            ELSE RAISE EXCEPTION 'Invalid documentType: %', item.document_type;
        END CASE;
        IF (item.allow_legacy OR item.requires_baseline) AND item.document_type <> 'Constitution' THEN
            RAISE EXCEPTION '%: pinned act requires documentType Constitution', item.act_id;
        END IF;
        INSERT INTO "Topics" ("Id", "Name", "CreatedAtUtc")
        VALUES (gen_random_uuid(), topic_name, now()) ON CONFLICT ("Name") DO NOTHING;
        SELECT "Id" INTO STRICT topic_id FROM "Topics" WHERE "Name" = topic_name;

        INSERT INTO "Countries" ("Id", "Code", "Name", "CreatedAtUtc")
        VALUES (gen_random_uuid(), item.code, item.country, now())
        ON CONFLICT ("Code") DO NOTHING;
        SELECT "Id" INTO STRICT country_id FROM "Countries" WHERE "Code" = item.code;

        IF EXISTS (
            SELECT FROM "LegalDocuments"
            WHERE "ActId" = item.act_id AND "CountryId" <> country_id
        ) THEN
            RAISE EXCEPTION '% v%: country differs from the act', item.act_id, item.version;
        END IF;
        IF EXISTS (
            SELECT FROM "LegalDocuments"
            WHERE "ActId" = item.act_id AND "Type" IS DISTINCT FROM item.document_type
        ) THEN
            RAISE EXCEPTION '% v%: documentType differs from the act', item.act_id, item.version;
        END IF;
        IF NOT item.allow_legacy AND EXISTS (
            SELECT FROM "LegalDocuments" WHERE "Id" = item.act_id AND "ActId" IS NULL
        ) THEN
            RAISE EXCEPTION '%: an unversioned document already uses this act ID; migrate it explicitly', item.act_id;
        END IF;
        IF item.requires_baseline AND NOT EXISTS (
            SELECT FROM "LegalDocuments"
            WHERE "Id" = item.act_id AND "ActId" = item.act_id AND "Version" = 1
        ) THEN
            RAISE EXCEPTION '%: import the pinned version 1 first', item.act_id;
        END IF;
        IF EXISTS (
            SELECT FROM "LegalDocuments"
            WHERE "ActId" = item.act_id AND "Version" = item.version AND "Id" <> item.doc_id
        ) THEN
            RAISE EXCEPTION '% v%: revision exists with another ID', item.act_id, item.version;
        END IF;

        -- The same publication URL or country/title can identify revisions of one act only.
        -- An orphan source or unrelated legacy document is not evidence of that identity.
        IF EXISTS (
            SELECT FROM "LawSources" s
            LEFT JOIN "LegalDocumentLawSources" l ON l."LawSourcesId" = s."Id"
            LEFT JOIN "LegalDocuments" d ON d."Id" = l."LegalDocumentsId"
            WHERE s."Url" = item.url AND s."Id" <> item.source_id
              AND d."ActId" IS DISTINCT FROM item.act_id
        ) OR EXISTS (
            SELECT FROM "LegalDocuments" d
            WHERE d."Id" <> item.doc_id AND d."ActId" IS DISTINCT FROM item.act_id
              AND (d."PublicationUrl" = item.url OR (d."CountryId" = country_id AND d."Title" = item.title))
        ) THEN
            RAISE EXCEPTION '% v%: publication URL or country/title belongs to another act or an unlinked source',
                item.act_id, item.version;
        END IF;

        SELECT * INTO existing_document FROM "LegalDocuments" WHERE "Id" = item.doc_id;
        IF existing_document."Id" IS NOT NULL
            OR EXISTS (SELECT FROM "LawSources" WHERE "Id" = item.source_id)
        THEN
            IF NOT EXISTS (
                SELECT FROM "LegalDocuments" d
                JOIN "LegalDocumentLawSources" l ON l."LegalDocumentsId" = d."Id"
                JOIN "LawSources" s ON s."Id" = l."LawSourcesId"
                WHERE d."Id" = item.doc_id AND s."Id" = item.source_id
                  AND d."CountryId" = country_id AND d."TopicId" = topic_id
                  AND d."Title" = item.title AND d."Content" = item.content
                  AND d."Description" = item.description AND d."Type" = item.document_type
                  AND d."AdoptedAt" IS NOT DISTINCT FROM item.adopted_at
                  AND d."EffectiveFrom" IS NOT DISTINCT FROM item.effective_from
                  AND d."EffectiveTo" IS NOT DISTINCT FROM item.effective_to
                  AND s."Url" = item.url AND s."Title" = item.title AND s."Name" = item.title
                  AND s."Publisher" = item.publisher AND s."Description" = item.description
                  AND s."Type" = 'OfficialPublication' AND s."PublishedAt" IS NOT DISTINCT FROM item.published_at
            ) OR EXISTS (
                SELECT FROM "LegalDocumentLawSources"
                WHERE ("LegalDocumentsId" = item.doc_id AND "LawSourcesId" <> item.source_id)
                   OR ("LawSourcesId" = item.source_id AND "LegalDocumentsId" <> item.doc_id)
            ) THEN
                RAISE EXCEPTION '% v%: incomplete or modified record; inspect manually', item.act_id, item.version;
            END IF;

            IF item.allow_legacy AND existing_document."ActId" IS NULL
                AND existing_document."Version" = 1
                AND existing_document."ContentSha256" IS NULL
                AND existing_document."PublicationUrl" IS NULL
                AND existing_document."PublishedAt" IS NULL
            THEN
                UPDATE "LegalDocuments"
                SET "ActId" = item.act_id, "Version" = item.version,
                    "ContentSha256" = item.content_sha256, "PublicationUrl" = item.url,
                    "PublishedAt" = item.published_at
                WHERE "Id" = item.doc_id;
                upgraded := upgraded + 1;
            ELSIF existing_document."ActId" IS DISTINCT FROM item.act_id
                OR existing_document."Version" IS DISTINCT FROM item.version
                OR existing_document."ContentSha256" IS DISTINCT FROM item.content_sha256
                OR existing_document."PublicationUrl" IS DISTINCT FROM item.url
                OR existing_document."PublishedAt" IS DISTINCT FROM item.published_at
            THEN
                RAISE EXCEPTION '% v%: conflicting revision metadata; inspect manually', item.act_id, item.version;
            END IF;
            -- IsSelected may have changed since the first import; replay never changes it.
        ELSE
            IF item.allow_legacy AND EXISTS (SELECT FROM "LegalDocuments" WHERE "ActId" = item.act_id) THEN
                RAISE EXCEPTION '%: the pinned version 1 is missing from an existing act; inspect manually',
                    item.act_id;
            END IF;
            IF item.is_selected THEN
                IF selected_act_id = item.act_id THEN
                    RAISE EXCEPTION '%: multiple new revisions request selection', item.act_id;
                END IF;
                UPDATE "LegalDocuments" SET "IsSelected" = false
                WHERE "ActId" = item.act_id AND "IsSelected";
                selected_act_id := item.act_id;
            END IF;
            INSERT INTO "LawSources"
                ("Id", "Name", "Title", "Url", "Publisher", "Type", "Description", "PublishedAt", "CreatedAtUtc")
            VALUES (item.source_id, item.title, item.title, item.url, item.publisher,
                    'OfficialPublication', item.description, item.published_at, now());
            INSERT INTO "LegalDocuments"
                ("Id", "Title", "Description", "Content", "Type", "CountryId", "TopicId", "CreatedAtUtc",
                 "AdoptedAt", "EffectiveFrom", "EffectiveTo", "ActId", "Version", "ContentSha256",
                 "PublicationUrl", "PublishedAt", "IsSelected")
            VALUES (item.doc_id, item.title, item.description, item.content,
                    item.document_type, country_id, topic_id, now(), item.adopted_at, item.effective_from,
                    item.effective_to, item.act_id, item.version, item.content_sha256, item.url,
                    item.published_at, item.is_selected);
            INSERT INTO "LegalDocumentLawSources" ("LawSourcesId", "LegalDocumentsId")
            VALUES (item.source_id, item.doc_id);
            IF touched_acts[cardinality(touched_acts)] IS DISTINCT FROM item.act_id THEN
                touched_acts := array_append(touched_acts, item.act_id);
            END IF;
            inserted := inserted + 1;
        END IF;

        IF NOT EXISTS (SELECT FROM "DocumentSearchFragments"
                        WHERE "DocumentId" = item.doc_id AND "SearchVector" <> ''::tsvector) THEN
            RAISE EXCEPTION '%: missing search fragments; check migrations', item.code;
        END IF;
        IF EXISTS (
            -- Check the same overlapping ranges as law_refresh_document_fragments().
            WITH expected AS (
                SELECT (position - 1) / 1600 AS ordinal, substring(item.content FROM position FOR 1800) AS text
                FROM generate_series(1, length(item.content), 1600) AS position
            ), actual AS (
                SELECT "Ordinal" AS ordinal, "Text" AS text
                FROM "DocumentSearchFragments" WHERE "DocumentId" = item.doc_id
            )
            SELECT FROM expected FULL JOIN actual USING (ordinal)
            WHERE expected.text IS DISTINCT FROM actual.text
        ) THEN
            RAISE EXCEPTION '% v%: incomplete or modified search fragments', item.act_id, item.version;
        END IF;
    END LOOP;

    SELECT touched.act_id INTO unselected_act_id
    FROM unnest(touched_acts) AS touched(act_id)
    WHERE NOT EXISTS (
        SELECT FROM "LegalDocuments" d WHERE d."ActId" = touched.act_id AND d."IsSelected"
    )
    LIMIT 1;
    IF FOUND THEN
        RAISE EXCEPTION '%: select a revision for the act in this import', unselected_act_id;
    END IF;
    RAISE NOTICE 'New documents: %', inserted;
    RAISE NOTICE 'Upgraded legacy documents: %', upgraded;
END;
$import$;
COMMIT;
