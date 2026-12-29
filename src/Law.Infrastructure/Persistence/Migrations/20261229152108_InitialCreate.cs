using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Law.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261229152108_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Countries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Countries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GlossaryTerms",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Term = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Definition = table.Column<string>(type: "character varying(8192)", maxLength: 8192, nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GlossaryTerms", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LawSources",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                Type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                PublishedAt = table.Column<DateOnly>(type: "date", nullable: true),
                Description = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LawSources", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Topics",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                Description = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Topics", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "LegalDocuments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                Description = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: true),
                Content = table.Column<string>(type: "character varying(1048576)", maxLength: 1048576, nullable: true),
                Type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                AdoptedAt = table.Column<DateOnly>(type: "date", nullable: true),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: true),
                EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                CountryId = table.Column<Guid>(type: "uuid", nullable: false),
                TopicId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LegalDocuments", x => x.Id);
                table.ForeignKey(
                    name: "FK_LegalDocuments_Countries_CountryId",
                    column: x => x.CountryId,
                    principalTable: "Countries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_LegalDocuments_Topics_TopicId",
                    column: x => x.TopicId,
                    principalTable: "Topics",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "LegalDocumentLawSources",
            columns: table => new
            {
                LawSourcesId = table.Column<Guid>(type: "uuid", nullable: false),
                LegalDocumentsId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LegalDocumentLawSources", x => new { x.LawSourcesId, x.LegalDocumentsId });
                table.ForeignKey(
                    name: "FK_LegalDocumentLawSources_LawSources_LawSourcesId",
                    column: x => x.LawSourcesId,
                    principalTable: "LawSources",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_LegalDocumentLawSources_LegalDocuments_LegalDocumentsId",
                    column: x => x.LegalDocumentsId,
                    principalTable: "LegalDocuments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SourceCitations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Excerpt = table.Column<string>(type: "character varying(8192)", maxLength: 8192, nullable: false),
                LegalDocumentId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SourceCitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_SourceCitations_LegalDocuments_LegalDocumentId",
                    column: x => x.LegalDocumentId,
                    principalTable: "LegalDocuments",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Countries_Code",
            table: "Countries",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GlossaryTerms_Term",
            table: "GlossaryTerms",
            column: "Term",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LegalDocumentLawSources_LegalDocumentsId",
            table: "LegalDocumentLawSources",
            column: "LegalDocumentsId");

        migrationBuilder.CreateIndex(
            name: "IX_LegalDocuments_CountryId",
            table: "LegalDocuments",
            column: "CountryId");

        migrationBuilder.CreateIndex(
            name: "IX_LegalDocuments_TopicId",
            table: "LegalDocuments",
            column: "TopicId");

        migrationBuilder.CreateIndex(
            name: "IX_SourceCitations_LegalDocumentId",
            table: "SourceCitations",
            column: "LegalDocumentId");

        migrationBuilder.CreateIndex(
            name: "IX_Topics_Name",
            table: "Topics",
            column: "Name",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GlossaryTerms");

        migrationBuilder.DropTable(
            name: "LegalDocumentLawSources");

        migrationBuilder.DropTable(
            name: "SourceCitations");

        migrationBuilder.DropTable(
            name: "LawSources");

        migrationBuilder.DropTable(
            name: "LegalDocuments");

        migrationBuilder.DropTable(
            name: "Countries");

        migrationBuilder.DropTable(
            name: "Topics");
    }
}
