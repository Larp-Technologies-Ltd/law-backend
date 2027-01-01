namespace Law.Application.Library;

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record CountryDto(Guid Id, string Code, string Name, string? NativeName, string? Flag, string? OfficialLanguage);

public sealed record TopicDto(Guid Id, string Name);

public sealed record LawSourceDto(
    Guid Id,
    string Name,
    string Url,
    string Type,
    DateOnly? PublishedAt,
    string? Description,
    string Title,
    string? Publisher);

public sealed record DocumentListItemDto(
    Guid Id,
    string Title,
    string Type,
    string? Description,
    DateOnly? AdoptedAt,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    CountryDto Country,
    TopicDto Topic)
{
    public string DisplayTitle { get; init; } = Title;

    public Guid ActId { get; init; } = Id;

    public int Version { get; init; } = 1;
}

public sealed record DocumentDetailsDto(
    Guid Id,
    string Title,
    string Type,
    string? Description,
    string? Content,
    DateOnly? AdoptedAt,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo,
    CountryDto Country,
    TopicDto Topic,
    IReadOnlyList<LawSourceDto> LawSources)
{
    public string DisplayTitle { get; init; } = Title;

    public Guid ActId { get; init; } = Id;

    public int Version { get; init; } = 1;

    public string? ContentSha256 { get; init; }

    public string? PublicationUrl { get; init; }

    public DateOnly? PublishedAt { get; init; }

    public bool IsSelected { get; init; } = true;
}
