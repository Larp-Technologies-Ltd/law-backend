using Law.Domain.Entities;
using Law.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class LegalDocumentConfiguration : IEntityTypeConfiguration<LegalDocument>
{
    public void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        builder.HasKey(document => document.Id);
        builder.Property(document => document.Id).ValueGeneratedNever();
        builder.Property(document => document.CreatedAtUtc).IsRequired();
        builder.Property(document => document.Title)
            .HasConversion(title => title.Value, value => DocumentTitle.Create(value))
            .IsRequired()
            .HasMaxLength(DocumentTitle.MaxLength);
        builder.Property(document => document.Description).HasMaxLength(LegalDocument.DescriptionMaxLength);
        builder.Property(document => document.Content).HasMaxLength(LegalDocument.ContentMaxLength);
        builder.Property(document => document.Type).IsRequired().HasMaxLength(LegalDocument.TypeMaxLength);
        builder.Property(document => document.AdoptedAt);
        builder.Property(document => document.EffectiveFrom);
        builder.Property(document => document.EffectiveTo);
        builder.Property(document => document.ActId);
        builder.Property(document => document.Version).HasDefaultValue(1).HasSentinel(1);
        builder.Property(document => document.ContentSha256).HasMaxLength(LegalDocument.ContentSha256Length);
        builder.Property(document => document.PublicationUrl).HasMaxLength(LawSource.UrlMaxLength);
        builder.Property(document => document.PublishedAt);
        // false is an explicit deselection, not a request for the database default.
        builder.Property(document => document.IsSelected).HasDefaultValue(true).HasSentinel(true);

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_LegalDocuments_LegacyRevision",
                """
                "ActId" IS NOT NULL OR (
                    "Version" = 1 AND "IsSelected"
                    AND "ContentSha256" IS NULL AND "PublicationUrl" IS NULL AND "PublishedAt" IS NULL
                )
                """);
            table.HasCheckConstraint("CK_LegalDocuments_VersionedRevision",
                """
                "ActId" IS NULL OR (
                    "ActId" <> '00000000-0000-0000-0000-000000000000'::uuid
                    AND "Version" > 0
                    AND "Content" IS NOT NULL AND octet_length("Content") > 0
                    AND "ContentSha256" IS NOT NULL
                    AND "ContentSha256" COLLATE "C" = encode(sha256(convert_to("Content", 'UTF8')), 'hex')
                    AND "PublicationUrl" IS NOT NULL
                    AND "PublicationUrl" ~* '^https?://[^/?#[:space:]]+([/?#][^[:space:]]*)?$'
                )
                """);
        });

        builder.HasOne(document => document.Country)
            .WithMany()
            .HasForeignKey(document => document.CountryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(document => document.Topic)
            .WithMany()
            .HasForeignKey(document => document.TopicId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(document => document.LawSources)
            .WithMany(source => source.LegalDocuments)
            .UsingEntity(
                "LegalDocumentLawSources",
                left => left.HasOne(typeof(LawSource))
                    .WithMany()
                    .HasForeignKey("LawSourcesId")
                    .OnDelete(DeleteBehavior.Cascade),
                right => right.HasOne(typeof(LegalDocument))
                    .WithMany()
                    .HasForeignKey("LegalDocumentsId")
                    .OnDelete(DeleteBehavior.Cascade));

        builder.Navigation(document => document.LawSources).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(document => document.CountryId);
        builder.HasIndex(document => document.TopicId);
        builder.HasIndex(document => new { document.ActId, document.Version }).IsUnique();
        builder.HasIndex(document => document.ActId)
            .IsUnique()
            .HasFilter("\"IsSelected\" AND \"ActId\" IS NOT NULL");
    }
}
