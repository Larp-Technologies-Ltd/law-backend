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
    }
}
