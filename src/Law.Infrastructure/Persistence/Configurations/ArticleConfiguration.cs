using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Law.Infrastructure.Persistence.Configurations;

public sealed class ArticleConfiguration : IEntityTypeConfiguration<Article>
{
    public void Configure(EntityTypeBuilder<Article> builder)
    {
        builder.HasKey(article => article.Id);
        builder.Property(article => article.Id).ValueGeneratedNever();
        builder.Property(article => article.CreatedAtUtc).IsRequired();
        builder.Property(article => article.Slug).IsRequired().HasMaxLength(Article.SlugMaxLength).UseCollation("C");
        builder.Property(article => article.Language).IsRequired().HasMaxLength(Article.LanguageMaxLength).UseCollation("C");
        builder.Property(article => article.Title).IsRequired().HasMaxLength(Article.TitleMaxLength);
        builder.Property(article => article.Summary).IsRequired().HasMaxLength(Article.SummaryMaxLength);
        builder.Property(article => article.Body).IsRequired().HasMaxLength(Article.BodyMaxLength);
        builder.Property(article => article.SourceUrl).IsRequired().HasMaxLength(Article.SourceUrlMaxLength);
        builder.Property(article => article.SourceReference).IsRequired().HasMaxLength(Article.SourceReferenceMaxLength);

        builder.HasIndex(article => new { article.Slug, article.Language }).IsUnique();
        builder.HasIndex(article => new { article.Language, article.Slug });

        builder.ToTable("Articles", table =>
        {
            table.HasCheckConstraint("CK_Articles_Slug", """ "Slug" ~ '^[a-z0-9]+(-[a-z0-9]+)*$' """);
            table.HasCheckConstraint("CK_Articles_Language", """ "Language" IN ('uk', 'ru', 'en') """);
        });
    }
}
