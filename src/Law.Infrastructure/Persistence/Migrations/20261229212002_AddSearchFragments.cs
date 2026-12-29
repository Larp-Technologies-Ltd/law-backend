using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

public partial class _20261229212002_AddSearchFragments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Bounded, overlapping fragments avoid PostgreSQL's full-document tsvector limits.
        migrationBuilder.Sql("""
            CREATE TABLE "DocumentSearchFragments" (
                "DocumentId" uuid NOT NULL REFERENCES "LegalDocuments" ("Id") ON DELETE CASCADE,
                "Ordinal" integer NOT NULL,
                "Text" text NOT NULL,
                "SearchVector" tsvector GENERATED ALWAYS AS (to_tsvector('simple', "Text")) STORED,
                PRIMARY KEY ("DocumentId", "Ordinal")
            );
            CREATE INDEX "IX_DocumentSearchFragments_SearchVector"
                ON "DocumentSearchFragments" USING GIN ("SearchVector");

            CREATE FUNCTION law_refresh_document_fragments() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                DELETE FROM "DocumentSearchFragments" WHERE "DocumentId" = NEW."Id";
                IF NEW."Content" IS NOT NULL AND length(trim(NEW."Content")) > 0 THEN
                    INSERT INTO "DocumentSearchFragments" ("DocumentId", "Ordinal", "Text")
                    SELECT NEW."Id", (position - 1) / 1600,
                           substring(NEW."Content" FROM position FOR 1800)
                    FROM generate_series(1, length(NEW."Content"), 1600) AS position;
                END IF;
                RETURN NEW;
            END;
            $$;
            CREATE TRIGGER "TR_LegalDocuments_SearchFragments"
                AFTER INSERT OR UPDATE OF "Content" ON "LegalDocuments"
                FOR EACH ROW EXECUTE FUNCTION law_refresh_document_fragments();

            INSERT INTO "DocumentSearchFragments" ("DocumentId", "Ordinal", "Text")
            SELECT d."Id", (position - 1) / 1600, substring(d."Content" FROM position FOR 1800)
            FROM "LegalDocuments" d
            CROSS JOIN LATERAL generate_series(1, length(d."Content"), 1600) AS position
            WHERE d."Content" IS NOT NULL AND length(trim(d."Content")) > 0;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER "TR_LegalDocuments_SearchFragments" ON "LegalDocuments";
            DROP FUNCTION law_refresh_document_fragments();
            DROP TABLE "DocumentSearchFragments";
            """);
    }
}
