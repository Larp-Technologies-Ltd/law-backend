namespace Law.Application.Library;

public sealed record RelatedArticle(string Slug, string Language, string Title, string Excerpt,
    string SourceUrl, string SourceReference);
