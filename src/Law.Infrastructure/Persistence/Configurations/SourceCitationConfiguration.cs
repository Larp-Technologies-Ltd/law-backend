using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class SourceCitationConfiguration : IEntityTypeConfiguration<SourceCitation>
{
    public void Configure(EntityTypeBuilder<SourceCitation> builder)
    {
        builder.HasKey(citation => citation.Id);
        builder.Property(citation => citation.Id).ValueGeneratedNever();
        builder.Property(citation => citation.CreatedAtUtc).IsRequired();
        builder.Property(citation => citation.Excerpt).IsRequired().HasMaxLength(SourceCitation.ExcerptMaxLength);
        builder.Ignore(citation => citation.ExcerptStart);

        builder.HasOne(citation => citation.LegalDocument)
            .WithMany()
            .HasForeignKey(citation => citation.LegalDocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(citation => citation.LegalDocumentId);
    }
}
