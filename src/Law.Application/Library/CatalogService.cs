namespace Law.Application.Library;

public sealed class CatalogService(ICatalogReader catalog)
{
    public Task<IReadOnlyList<CountryDto>> GetCountriesAsync(CancellationToken cancellationToken = default)
    {
        return catalog.GetCountriesAsync(cancellationToken);
    }

    public Task<IReadOnlyList<TopicDto>> GetTopicsAsync(
        string? countryCode,
        CancellationToken cancellationToken = default)
    {
        var filter = DocumentFilter.Create(countryCode, topicId: null);
        return catalog.GetTopicsAsync(filter.Country, cancellationToken);
    }
}
