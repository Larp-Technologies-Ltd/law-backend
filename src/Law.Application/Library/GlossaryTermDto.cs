namespace Law.Application.Library;

public sealed record GlossaryTermDto(Guid Id, string Term, string Definition, string Country, string Language)
{
    public string? SourceUrl { get; init; }
    public string? SourceReference { get; init; }
}
