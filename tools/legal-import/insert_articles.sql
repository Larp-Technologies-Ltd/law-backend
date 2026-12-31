-- Template for import_articles.py. Requires the articles migration.
BEGIN ISOLATION LEVEL READ COMMITTED;
SET LOCAL search_path = pg_catalog, public;
SET LOCAL lock_timeout = '5s';
SET LOCAL statement_timeout = '60s';

DO $import$
DECLARE
    item record;
    existing_article public."Articles"%ROWTYPE;
    inserted integer := 0;
    unchanged integer := 0;
BEGIN
    IF current_database() <> 'law' THEN
        RAISE EXCEPTION 'Expected database law';
    END IF;

    LOCK TABLE public."Articles" IN SHARE ROW EXCLUSIVE MODE;
    FOR item IN
        SELECT * FROM jsonb_to_recordset(convert_from(decode('__HEX__', 'hex'), 'UTF8')::jsonb)
        AS r(slug text, language text, title text, summary text, body text,
             "sourceUrl" text, "sourceReference" text)
    LOOP
        SELECT * INTO existing_article FROM public."Articles"
        WHERE "Slug" = item.slug AND "Language" = item.language;
        IF FOUND THEN
            IF existing_article."Slug" COLLATE "C" IS DISTINCT FROM item.slug
                OR existing_article."Language" COLLATE "C" IS DISTINCT FROM item.language
                OR existing_article."Title" COLLATE "C" IS DISTINCT FROM item.title
                OR existing_article."Summary" COLLATE "C" IS DISTINCT FROM item.summary
                OR existing_article."Body" COLLATE "C" IS DISTINCT FROM item.body
                OR existing_article."SourceUrl" COLLATE "C" IS DISTINCT FROM item."sourceUrl"
                OR existing_article."SourceReference" COLLATE "C" IS DISTINCT FROM item."sourceReference"
            THEN
                RAISE EXCEPTION '%/%: conflicting article', item.slug, item.language;
            END IF;
            unchanged := unchanged + 1;
        ELSE
            INSERT INTO public."Articles"
                ("Id", "CreatedAtUtc", "Slug", "Language", "Title", "Summary", "Body",
                 "SourceUrl", "SourceReference")
            VALUES (gen_random_uuid(), now(), item.slug, item.language, item.title, item.summary, item.body,
                    item."sourceUrl", item."sourceReference");
            inserted := inserted + 1;
        END IF;
    END LOOP;

    RAISE NOTICE 'Articles: % inserted, % unchanged', inserted, unchanged;
END;
$import$;
COMMIT;
