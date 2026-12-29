using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class LawSourceConfiguration : IEntityTypeConfiguration<LawSource>
{
    public void Configure(EntityTypeBuilder<LawSource> builder)
    {
        builder.HasKey(source => source.Id);
        builder.Property(source => source.Id).ValueGeneratedNever();
        builder.Property(source => source.CreatedAtUtc).IsRequired();
        builder.Property(source => source.Name).IsRequired().HasMaxLength(LawSource.NameMaxLength);
        builder.Property(source => source.Title).IsRequired().HasMaxLength(LawSource.TitleMaxLength);
        builder.Property(source => source.Publisher).HasMaxLength(LawSource.PublisherMaxLength);
        builder.Property(source => source.Url).IsRequired().HasMaxLength(LawSource.UrlMaxLength);
        builder.Property(source => source.Type).IsRequired().HasMaxLength(LawSource.TypeMaxLength);
        builder.Property(source => source.PublishedAt);
        builder.Property(source => source.Description).HasMaxLength(LawSource.DescriptionMaxLength);

        builder.Navigation(source => source.LegalDocuments).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
