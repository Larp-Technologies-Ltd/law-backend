using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class GlossaryTermConfiguration : IEntityTypeConfiguration<GlossaryTerm>
{
    public void Configure(EntityTypeBuilder<GlossaryTerm> builder)
    {
        builder.HasKey(term => term.Id);
        builder.Property(term => term.Id).ValueGeneratedNever();
        builder.Property(term => term.CreatedAtUtc).IsRequired();
        builder.Property(term => term.Term).IsRequired().HasMaxLength(GlossaryTerm.TermMaxLength);
        builder.Property(term => term.Definition).IsRequired().HasMaxLength(GlossaryTerm.DefinitionMaxLength);
        builder.Property(term => term.SourceUrl).HasMaxLength(GlossaryTerm.SourceUrlMaxLength);
        builder.Property(term => term.SourceReference).HasMaxLength(GlossaryTerm.SourceReferenceMaxLength);
        builder.Property(term => term.Language).HasMaxLength(2);
        builder.HasOne(term => term.Country).WithMany().HasForeignKey(term => term.CountryId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(term => new { term.CountryId, term.Language, term.Term }).IsUnique();
        builder.ToTable(table =>
        {
            table.HasCheckConstraint("CK_GlossaryTerms_Scope",
                """
                ("CountryId" IS NULL AND "Language" IS NULL) OR
                ("CountryId" IS NOT NULL AND "Language" IS NOT NULL AND "Language" ~ '^[a-z]{2}$')
                """);
            table.HasCheckConstraint("CK_GlossaryTerms_Source",
                """
                ("SourceUrl" IS NULL AND "SourceReference" IS NULL) OR (
                    "SourceUrl" IS NOT NULL AND "SourceReference" IS NOT NULL
                    AND "CountryId" IS NOT NULL AND "Language" IS NOT NULL
                    AND "SourceUrl" ~* '^https?://[^/?#[:space:]]+([/?#][^[:space:]]*)?$'
                    AND "SourceReference" ~ '[^[:space:]]'
                )
                """);
        });
    }
}
