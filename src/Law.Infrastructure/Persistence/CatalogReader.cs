using Law.Application.Library;
using Law.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class CatalogReader(AppDbContext context) : ICatalogReader
{
    public async Task<IReadOnlyList<CountryDto>> GetCountriesAsync(CancellationToken cancellationToken = default)
    {
        return await context.Countries
            .AsNoTracking()
            .Where(country => context.LegalDocuments.Any(document =>
                document.IsSelected && document.CountryId == country.Id))
            .OrderBy(country => country.Code)
            .Select(country => new CountryDto(country.Id, country.Code.Value, country.Name,
                country.NativeName, country.Flag, country.OfficialLanguage))
            .ToArrayAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TopicDto>> GetTopicsAsync(
        CountryCode? country,
        CancellationToken cancellationToken = default)
    {
        var documents = context.LegalDocuments.AsNoTracking().Where(document => document.IsSelected);
        if (country is not null)
            documents = documents.Where(document => document.Country.Code == country);

        return await context.Topics
            .AsNoTracking()
            .Where(topic => documents.Any(document => document.TopicId == topic.Id))
            .OrderBy(topic => topic.Name)
            .ThenBy(topic => topic.Id)
            .Select(topic => new TopicDto(topic.Id, topic.Name))
            .ToArrayAsync(cancellationToken);
    }
}
