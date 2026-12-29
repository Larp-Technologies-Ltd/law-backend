using Law.Domain.Entities;
using Law.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class CountryConfiguration : IEntityTypeConfiguration<Country>
{
    public void Configure(EntityTypeBuilder<Country> builder)
    {
        builder.HasKey(country => country.Id);
        builder.Property(country => country.Id).ValueGeneratedNever();
        builder.Property(country => country.CreatedAtUtc).IsRequired();
        builder.Property(country => country.Name).IsRequired().HasMaxLength(Country.NameMaxLength);
        builder.Property(country => country.NativeName).HasMaxLength(Country.NameMaxLength);
        builder.Property(country => country.Flag).HasMaxLength(Country.FlagMaxLength);
        builder.Property(country => country.OfficialLanguage).HasMaxLength(Country.NameMaxLength);
        builder.Property(country => country.Code)
            .HasConversion(code => code.Value, value => CountryCode.Create(value))
            .IsRequired()
            .HasMaxLength(2);
        builder.HasIndex(country => country.Code).IsUnique();
    }
}
