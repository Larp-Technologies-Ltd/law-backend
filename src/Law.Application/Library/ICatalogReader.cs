using Law.Domain.ValueObjects;

namespace Law.Application.Library;

public interface ICatalogReader
{
    Task<IReadOnlyList<CountryDto>> GetCountriesAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TopicDto>> GetTopicsAsync(
        CountryCode? country,
        CancellationToken cancellationToken = default);
}
