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
        builder.HasIndex(term => term.Term).IsUnique();
    }
}
