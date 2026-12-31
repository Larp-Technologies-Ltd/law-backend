using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Law.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261231180000_IndexArticleSearch")]
public sealed class IndexArticleSearch : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE "Articles"
                ADD COLUMN "SearchVector" tsvector GENERATED ALWAYS AS (
                    setweight(to_tsvector(
                        CASE WHEN "Language" = 'en' THEN 'english'::regconfig ELSE 'russian'::regconfig END,
                        regexp_replace("Title", '(https?://|www\.)\S+', ' ', 'gi')), 'A') ||
                    setweight(to_tsvector(
                        CASE WHEN "Language" = 'en' THEN 'english'::regconfig ELSE 'russian'::regconfig END,
                        regexp_replace("Summary", '(https?://|www\.)\S+', ' ', 'gi')), 'B') ||
                    setweight(to_tsvector(
                        CASE WHEN "Language" = 'en' THEN 'english'::regconfig ELSE 'russian'::regconfig END,
                        regexp_replace("Body", '(https?://|www\.)\S+', ' ', 'gi')), 'C')
                ) STORED;
            CREATE INDEX "IX_Articles_SearchVector" ON "Articles" USING GIN ("SearchVector");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX "IX_Articles_SearchVector";
            ALTER TABLE "Articles" DROP COLUMN "SearchVector";
            """);
    }
}
