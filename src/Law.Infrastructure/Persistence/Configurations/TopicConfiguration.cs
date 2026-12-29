using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class TopicConfiguration : IEntityTypeConfiguration<Topic>
{
    public void Configure(EntityTypeBuilder<Topic> builder)
    {
        builder.HasKey(topic => topic.Id);
        builder.Property(topic => topic.Id).ValueGeneratedNever();
        builder.Property(topic => topic.CreatedAtUtc).IsRequired();
        builder.Property(topic => topic.Name).IsRequired().HasMaxLength(Topic.NameMaxLength);
        builder.Property(topic => topic.Description).HasMaxLength(Topic.DescriptionMaxLength);
        builder.HasIndex(topic => topic.Name).IsUnique();
    }
}
