using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261230222758_AddLocalizedArticles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Articles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Slug = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "C"),
                Language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false, collation: "C"),
                Title = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Summary = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                Body = table.Column<string>(type: "character varying(65536)", maxLength: 65536, nullable: false),
                SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                SourceReference = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Articles", x => x.Id);
                table.CheckConstraint("CK_Articles_Language", " \"Language\" IN ('uk', 'ru', 'en') ");
                table.CheckConstraint("CK_Articles_Slug", " \"Slug\" ~ '^[a-z0-9]+(-[a-z0-9]+)*$' ");
            });

        migrationBuilder.CreateIndex(
            name: "IX_Articles_Language_Slug",
            table: "Articles",
            columns: new[] { "Language", "Slug" });

        migrationBuilder.CreateIndex(
            name: "IX_Articles_Slug_Language",
            table: "Articles",
            columns: new[] { "Slug", "Language" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            LOCK TABLE "Articles" IN ACCESS EXCLUSIVE MODE;
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "Articles") THEN
                    RAISE EXCEPTION 'Rollback would remove published articles; restore a matching backup instead';
                END IF;
            END;
            $$;
            """);

        migrationBuilder.DropTable(
            name: "Articles");
    }
}
