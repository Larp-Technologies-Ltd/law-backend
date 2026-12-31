namespace Law.Application.Library;

public sealed record ArticleListItemDto(string Slug, string Language, string Title, string Summary);

public sealed record ArticleDetailsDto(
    string Slug,
    string Language,
    string Title,
    string Summary,
    string Body,
    string SourceUrl,
    string SourceReference);
