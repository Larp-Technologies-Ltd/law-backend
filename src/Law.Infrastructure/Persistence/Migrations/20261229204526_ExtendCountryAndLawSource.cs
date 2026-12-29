using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261229204526_ExtendCountryAndLawSource : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Publisher",
            table: "LawSources",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Title",
            table: "LawSources",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.Sql("""UPDATE "LawSources" SET "Title" = "Name";""");

        migrationBuilder.AlterColumn<string>(
            name: "Title",
            table: "LawSources",
            type: "character varying(256)",
            maxLength: 256,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(256)",
            oldMaxLength: 256,
            oldNullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Flag",
            table: "Countries",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "NativeName",
            table: "Countries",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OfficialLanguage",
            table: "Countries",
            type: "character varying(256)",
            maxLength: 256,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Publisher",
            table: "LawSources");

        migrationBuilder.DropColumn(
            name: "Title",
            table: "LawSources");

        migrationBuilder.DropColumn(
            name: "Flag",
            table: "Countries");

        migrationBuilder.DropColumn(
            name: "NativeName",
            table: "Countries");

        migrationBuilder.DropColumn(
            name: "OfficialLanguage",
            table: "Countries");
    }
}
