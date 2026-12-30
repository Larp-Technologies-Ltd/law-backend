using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api")]
public sealed class CatalogController(CatalogService catalog) : ControllerBase
{
    [HttpGet("countries")]
    public async Task<ActionResult<IReadOnlyList<CountryDto>>> GetCountries(
        CancellationToken cancellationToken = default)
    {
        return Ok(await catalog.GetCountriesAsync(cancellationToken));
    }

    [HttpGet("topics")]
    public async Task<ActionResult<IReadOnlyList<TopicDto>>> GetTopics(
        [FromQuery] string? country = null,
        CancellationToken cancellationToken = default)
    {
        return Ok(await catalog.GetTopicsAsync(country, cancellationToken));
    }
}
