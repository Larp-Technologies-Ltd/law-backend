using Law.Application.Library;
using Law.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/glossary")]
public sealed class GlossaryController(GlossaryService glossary) : ControllerBase
{
    [HttpGet("scopes", Name = "ListLegalGlossaryScopes")]
    public async Task<ActionResult<IReadOnlyList<GlossaryScopeDto>>> GetScopes(
        CancellationToken cancellationToken = default)
    {
        return Ok(await glossary.GetScopesAsync(cancellationToken));
    }

    [HttpGet(Name = "ListLegalGlossaryTerms")]
    public async Task<ActionResult<PagedResponse<GlossaryTermDto>>> GetTerms(
        [FromQuery] string? country,
        [FromQuery] string? language,
        [FromQuery] string? q = null,
        [FromQuery] int page = Pagination.DefaultPage,
        [FromQuery] int pageSize = Pagination.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var search = q?.Trim();
        if (GlossaryFilter.TryCreate(country, language, out var filter) is { } invalidScope)
            return BadRequest(invalidScope.ToApiError(Request.Preferred()));
        if ((Pagination.TryCreate(page, pageSize, out var pagination)
             ?? GlossaryService.ValidateSearch(search)) is { } error)
            return BadRequest(error.ToApiError(Request.Preferred()));
        return Ok(await glossary.GetTermsAsync(filter!, search, pagination!, cancellationToken));
    }

    [HttpGet("{id:guid}", Name = "GetLegalGlossaryTerm")]
    public async Task<ActionResult<GlossaryTermDto>> GetTermById(
        Guid id,
        [FromQuery] string? country,
        [FromQuery] string? language,
        CancellationToken cancellationToken = default)
    {
        if (GlossaryFilter.TryCreate(country, language, out var filter) is { } error)
            return BadRequest(error.ToApiError(Request.Preferred()));
        var term = await glossary.GetTermByIdAsync(id, filter!, cancellationToken);
        return term is null ? NotFound() : Ok(term);
    }
}
