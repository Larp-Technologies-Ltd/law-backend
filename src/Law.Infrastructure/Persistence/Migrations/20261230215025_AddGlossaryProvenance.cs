using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261230215025_AddGlossaryProvenance : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "SourceReference",
            table: "GlossaryTerms",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SourceUrl",
            table: "GlossaryTerms",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_GlossaryTerms_Source",
            table: "GlossaryTerms",
            sql: "(\"SourceUrl\" IS NULL AND \"SourceReference\" IS NULL) OR (\n    \"SourceUrl\" IS NOT NULL AND \"SourceReference\" IS NOT NULL\n    AND \"CountryId\" IS NOT NULL AND \"Language\" IS NOT NULL\n    AND \"SourceUrl\" ~* '^https?://[^/?#[:space:]]+([/?#][^[:space:]]*)?$'\n    AND \"SourceReference\" ~ '[^[:space:]]'\n)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            LOCK TABLE "GlossaryTerms" IN ACCESS EXCLUSIVE MODE;
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "GlossaryTerms" WHERE "SourceUrl" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Rollback would lose glossary sources; restore a matching backup instead';
                END IF;
            END;
            $$;
            """);

        migrationBuilder.DropCheckConstraint(
            name: "CK_GlossaryTerms_Source",
            table: "GlossaryTerms");

        migrationBuilder.DropColumn(
            name: "SourceReference",
            table: "GlossaryTerms");

        migrationBuilder.DropColumn(
            name: "SourceUrl",
            table: "GlossaryTerms");
    }
}
