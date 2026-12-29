using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Law.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261229220000_AddSlavicSearchVector")]
public sealed class AddSlavicSearchVector : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // PostgreSQL has no built-in Ukrainian stemmer. Russian Snowball is an
        // imperfect approximation, kept separate from language-neutral search.
        migrationBuilder.Sql("""
            ALTER TABLE "DocumentSearchFragments"
                ADD COLUMN "SearchVectorSlavic" tsvector
                GENERATED ALWAYS AS (to_tsvector('russian', "Text")) STORED;
            CREATE INDEX "IX_DocumentSearchFragments_SearchVectorSlavic"
                ON "DocumentSearchFragments" USING GIN ("SearchVectorSlavic");
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP INDEX "IX_DocumentSearchFragments_SearchVectorSlavic";
            ALTER TABLE "DocumentSearchFragments" DROP COLUMN "SearchVectorSlavic";
            """);
    }
}
