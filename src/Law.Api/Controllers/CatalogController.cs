using Law.Application.Library;
using Law.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class CatalogController(CatalogService catalog) : ControllerBase
{
    [HttpGet("countries", Name = "ListLawCountries")]
    public async Task<ActionResult<IReadOnlyList<CountryDto>>> GetCountries(
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        var code = Request.SelectLanguage(language);
        return Ok((await catalog.GetCountriesAsync(cancellationToken)).Select(c => c.Localize(code)).ToArray());
    }

    [HttpGet("topics", Name = "ListLawTopics")]
    public async Task<ActionResult<IReadOnlyList<TopicDto>>> GetTopics(
        [FromQuery] string? country = null,
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        var code = Request.SelectLanguage(language);
        return Ok((await catalog.GetTopicsAsync(country, cancellationToken))
            .Select(t => t.Localize(code)).OrderBy(t => t.Name, StringComparer.Ordinal).ThenBy(t => t.Id).ToArray());
    }
}
