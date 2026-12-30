using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261230213734_AddDocumentRevisions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ActId",
            table: "LegalDocuments",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ContentSha256",
            table: "LegalDocuments",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "IsSelected",
            table: "LegalDocuments",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<string>(
            name: "PublicationUrl",
            table: "LegalDocuments",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "PublishedAt",
            table: "LegalDocuments",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Version",
            table: "LegalDocuments",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.CreateIndex(
            name: "IX_LegalDocuments_ActId",
            table: "LegalDocuments",
            column: "ActId",
            unique: true,
            filter: "\"IsSelected\" AND \"ActId\" IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_LegalDocuments_ActId_Version",
            table: "LegalDocuments",
            columns: new[] { "ActId", "Version" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "CK_LegalDocuments_LegacyRevision",
            table: "LegalDocuments",
            sql: "\"ActId\" IS NOT NULL OR (\n    \"Version\" = 1 AND \"IsSelected\"\n    AND \"ContentSha256\" IS NULL AND \"PublicationUrl\" IS NULL AND \"PublishedAt\" IS NULL\n)");

        migrationBuilder.AddCheckConstraint(
            name: "CK_LegalDocuments_VersionedRevision",
            table: "LegalDocuments",
            sql: "\"ActId\" IS NULL OR (\n    \"ActId\" <> '00000000-0000-0000-0000-000000000000'::uuid\n    AND \"Version\" > 0\n    AND \"Content\" IS NOT NULL AND octet_length(\"Content\") > 0\n    AND \"ContentSha256\" IS NOT NULL\n    AND \"ContentSha256\" COLLATE \"C\" = encode(sha256(convert_to(\"Content\", 'UTF8')), 'hex')\n    AND \"PublicationUrl\" IS NOT NULL\n    AND \"PublicationUrl\" ~* '^https?://[^/?#[:space:]]+([/?#][^[:space:]]*)?$'\n)");

        migrationBuilder.Sql("""
            CREATE FUNCTION law_protect_document_revision() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Document revision % is immutable; import a new version', OLD."Id"
                    USING ERRCODE = 'check_violation';
            END;
            $$;
            CREATE TRIGGER "TR_LegalDocuments_ProtectRevision"
                BEFORE UPDATE ON "LegalDocuments"
                FOR EACH ROW WHEN (
                    OLD."ActId" IS NOT NULL AND
                    (OLD."Id", OLD."ActId", OLD."Version", OLD."CountryId", OLD."Content",
                     OLD."ContentSha256", OLD."PublicationUrl", OLD."PublishedAt")
                    IS DISTINCT FROM
                    (NEW."Id", NEW."ActId", NEW."Version", NEW."CountryId", NEW."Content",
                     NEW."ContentSha256", NEW."PublicationUrl", NEW."PublishedAt")
                )
                EXECUTE FUNCTION law_protect_document_revision();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            LOCK TABLE "LegalDocuments" IN ACCESS EXCLUSIVE MODE;
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "LegalDocuments" WHERE "ActId" IS NOT NULL) THEN
                    RAISE EXCEPTION 'Rollback would lose document revision metadata; restore a matching backup instead';
                END IF;
            END;
            $$;
            DROP TRIGGER "TR_LegalDocuments_ProtectRevision" ON "LegalDocuments";
            DROP FUNCTION law_protect_document_revision();
            """);

        migrationBuilder.DropIndex(
            name: "IX_LegalDocuments_ActId",
            table: "LegalDocuments");

        migrationBuilder.DropIndex(
            name: "IX_LegalDocuments_ActId_Version",
            table: "LegalDocuments");

        migrationBuilder.DropCheckConstraint(
            name: "CK_LegalDocuments_LegacyRevision",
            table: "LegalDocuments");

        migrationBuilder.DropCheckConstraint(
            name: "CK_LegalDocuments_VersionedRevision",
            table: "LegalDocuments");

        migrationBuilder.DropColumn(
            name: "ActId",
            table: "LegalDocuments");

        migrationBuilder.DropColumn(
            name: "ContentSha256",
            table: "LegalDocuments");

        migrationBuilder.DropColumn(
            name: "IsSelected",
            table: "LegalDocuments");

        migrationBuilder.DropColumn(
            name: "PublicationUrl",
            table: "LegalDocuments");

        migrationBuilder.DropColumn(
            name: "PublishedAt",
            table: "LegalDocuments");

        migrationBuilder.DropColumn(
            name: "Version",
            table: "LegalDocuments");
    }
}
