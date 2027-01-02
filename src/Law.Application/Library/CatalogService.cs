namespace Law.Application.Library;

public sealed class CatalogService(ICatalogReader catalog)
{
    public async Task<IReadOnlyList<CountryDto>> GetCountriesAsync(
        string language, CancellationToken cancellationToken = default) =>
        (await catalog.GetCountriesAsync(cancellationToken)).Select(c => c.Localize(language)).ToArray();

    public async Task<IReadOnlyList<TopicDto>> GetTopicsAsync(
        DocumentFilter filter,
        string language,
        CancellationToken cancellationToken = default) =>
        (await catalog.GetTopicsAsync(filter.Country, cancellationToken)).Select(t => t.Localize(language))
            .OrderBy(t => t.Name, StringComparer.Ordinal).ThenBy(t => t.Id).ToArray();
}
