using Law.Api.Contracts;
using Law.Application.Library.Cyber;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/cyber")]
[ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
public sealed class CyberController : ControllerBase
{
    [HttpGet("countries", Name = "ListCyberCountries")]
    [ProducesResponseType<IReadOnlyList<CyberCountry>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<CyberCountry>> GetCountries(
        [FromQuery] string? language = null)
    {
        if (Request.SelectLanguage(language, out var code) is { } error)
            return BadRequest(error.ToApiError(code));

        return Ok(CyberLibrary.Countries(code));
    }

    [HttpGet("comparison", Name = "CompareCyberLaws")]
    [ProducesResponseType<CyberComparison>(StatusCodes.Status200OK)]
    public ActionResult<CyberComparison> Compare(
        [FromQuery] string? first = null,
        [FromQuery] string? second = null,
        [FromQuery] string? language = null)
    {
        if (Request.SelectLanguage(language, out var code) is { } error)
            return BadRequest(error.ToApiError(code));

        var comparison = CyberLibrary.Compare(first, second, code);
        return comparison is null ? BadRequest(new ApiError(
            code.Pick("Invalid or identical countries.", "Невірні або однакові країни.", "Неверные или одинаковые страны."),
            StatusCodes.Status400BadRequest)) : Ok(comparison);
    }

    [HttpGet("materials", Name = "ListCyberMaterials")]
    [ProducesResponseType<IReadOnlyList<CyberMaterial>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<CyberMaterial>> GetMaterials(
        [FromQuery] string? country = null,
        [FromQuery] string? area = null,
        [FromQuery] string? q = null,
        [FromQuery] string? type = null,
        [FromQuery] string? language = null)
    {
        if (Request.SelectLanguage(language, out var code) is { } error)
            return BadRequest(error.ToApiError(code));

        var materials = CyberLibrary.Materials(country, area, q, code, type);
        return materials is null ? BadRequest(new ApiError(
            code.Pick("Invalid material filters.", "Невірні фільтри матеріалів.", "Неверные фильтры материалов."),
            StatusCodes.Status400BadRequest)) : Ok(materials);
    }
}
