using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Application.Library;

public sealed class DocumentService : IDocumentService
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    private readonly IDocumentRepository _repository;

    public DocumentService(IDocumentRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<PagedResponse<DocumentListItemDto>> GetDocumentsAsync(
        string? countryCode,
        Guid? topicId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (page < 1)
            throw new ArgumentOutOfRangeException(nameof(page), "Номер страницы должен быть не меньше 1.");

        if (pageSize < 1 || pageSize > MaxPageSize)
            throw new ArgumentOutOfRangeException(nameof(pageSize), $"Размер страницы должен быть от 1 до {MaxPageSize}.");

        var offset = ((long)page - 1) * pageSize;

        if (offset > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(page), "Номер страницы слишком велик.");

        string? normalizedCountryCode = null;

        if (!string.IsNullOrWhiteSpace(countryCode))
            normalizedCountryCode = CountryCode.Create(countryCode).Value;

        var (items, total) = await _repository.GetPagedAsync(
            normalizedCountryCode,
            topicId,
            page,
            pageSize,
            cancellationToken);

        return new PagedResponse<DocumentListItemDto>(
            items.Select(ToListItemDto).ToArray(),
            total,
            page,
            pageSize);
    }

    public async Task<DocumentDetailsDto?> GetDocumentByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            return null;

        var document = await _repository.GetByIdAsync(id, cancellationToken);

        return document is null ? null : ToDetailsDto(document);
    }

    private static DocumentListItemDto ToListItemDto(LegalDocument document)
    {
        return new DocumentListItemDto(
            document.Id,
            document.Title.Value,
            document.Type,
            document.Description,
            document.AdoptedAt,
            document.EffectiveFrom,
            document.EffectiveTo,
            new CountryDto(document.Country.Id, document.Country.Code.Value, document.Country.Name),
            new TopicDto(document.Topic.Id, document.Topic.Name));
    }

    private static DocumentDetailsDto ToDetailsDto(LegalDocument document)
    {
        return new DocumentDetailsDto(
            document.Id,
            document.Title.Value,
            document.Type,
            document.Description,
            document.Content,
            document.AdoptedAt,
            document.EffectiveFrom,
            document.EffectiveTo,
            new CountryDto(document.Country.Id, document.Country.Code.Value, document.Country.Name),
            new TopicDto(document.Topic.Id, document.Topic.Name),
            document.LawSources
                .OrderBy(source => source.Name)
                .Select(source => new LawSourceDto(
                    source.Id,
                    source.Name,
                    source.Url,
                    source.Type,
                    source.PublishedAt,
                    source.Description))
                .ToArray());
    }
}
