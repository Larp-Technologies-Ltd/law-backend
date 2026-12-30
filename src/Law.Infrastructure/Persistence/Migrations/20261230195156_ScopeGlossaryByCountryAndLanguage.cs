using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261230195156_ScopeGlossaryByCountryAndLanguage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_GlossaryTerms_Term",
            table: "GlossaryTerms");

        migrationBuilder.AddColumn<Guid>(
            name: "CountryId",
            table: "GlossaryTerms",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Language",
            table: "GlossaryTerms",
            type: "character varying(2)",
            maxLength: 2,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_GlossaryTerms_CountryId_Language_Term",
            table: "GlossaryTerms",
            columns: new[] { "CountryId", "Language", "Term" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_GlossaryTerms_Scope",
            table: "GlossaryTerms",
            sql: "(\"CountryId\" IS NULL AND \"Language\" IS NULL) OR\n(\"CountryId\" IS NOT NULL AND \"Language\" IS NOT NULL AND \"Language\" ~ '^[a-z]{2}$')");

        migrationBuilder.AddForeignKey(
            name: "FK_GlossaryTerms_Countries_CountryId",
            table: "GlossaryTerms",
            column: "CountryId",
            principalTable: "Countries",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                LOCK TABLE "GlossaryTerms" IN ACCESS EXCLUSIVE MODE;
                IF EXISTS (SELECT 1 FROM "GlossaryTerms" WHERE "CountryId" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Rollback would lose glossary country and language. Export and remove scoped entries first.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropForeignKey(
            name: "FK_GlossaryTerms_Countries_CountryId",
            table: "GlossaryTerms");

        migrationBuilder.DropIndex(
            name: "IX_GlossaryTerms_CountryId_Language_Term",
            table: "GlossaryTerms");

        migrationBuilder.DropCheckConstraint(
            name: "CK_GlossaryTerms_Scope",
            table: "GlossaryTerms");

        migrationBuilder.DropColumn(
            name: "CountryId",
            table: "GlossaryTerms");

        migrationBuilder.DropColumn(
            name: "Language",
            table: "GlossaryTerms");

        migrationBuilder.CreateIndex(
            name: "IX_GlossaryTerms_Term",
            table: "GlossaryTerms",
            column: "Term",
            unique: true);
    }
}
