using Law.Api.Contracts;
using Law.Api.Middleware;
using Law.Application.AIGateway;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/ai")]
[RequireAiKey]
[EnableRateLimiting("ai")]
public sealed class AiController(AIService ai, TimeProvider clock, IConfiguration configuration,
    [FromKeyedServices("ai")] SemaphoreSlim concurrentRequests) : ControllerBase
{
    [HttpPost("ask", Name = "AskLawWithSources")]
    [ProducesResponseType<AiAskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ApiError>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ApiError>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ApiError>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ApiError>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ApiError>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ApiError>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ApiError>(StatusCodes.Status504GatewayTimeout)]
    public async Task<ActionResult<AiAskResponse>> Ask(
        [FromBody] AiAskRequest request,
        CancellationToken cancellationToken = default)
    {
        var language = AIRequest.NormalizeInterfaceLanguage(request.InterfaceLanguage) ?? Request.Preferred();
        Request.SetInterfaceLanguage(language);
        if (request.TryToApplicationRequest(configuration["AI:DefaultModel"], language, out var aiRequest) is { } failure)
            return BadRequest(failure.ToApiError(language));
        if (request.WebSearchQuery is { } query &&
            (string.IsNullOrWhiteSpace(query) || query.Length > 256 || query.Any(char.IsControl)
             || aiRequest!.Filter.Country?.Value is not (null or "UA") || request.Topic.HasValue))
            return BadRequest(new ApiError(language.Pick(
                "Provide a search query of 1–256 characters without a topic or a non-UA country filter.",
                "Вкажіть пошуковий запит із 1–256 символів без теми та без фільтра іншої країни.",
                "Укажите поисковый запрос из 1–256 символов без темы и без фильтра другой страны."), 400));
        if (!await concurrentRequests.WaitAsync(0, cancellationToken))
            return StatusCode(429, new ApiError(language.Pick("Too many concurrent AI requests.",
                "Забагато одночасних AI-запитів.", "Слишком много одновременных AI-запросов."), 429));
        try
        {
            var result = await ai.AskAsync(aiRequest!, cancellationToken, request.WebSearchQuery?.Trim());

            if (result is null && request.WebSearchQuery is not null && !ai.WebEnabled)
                return StatusCode(503, new ApiError(language.Pick("Web search is disabled.",
                    "Вебпошук вимкнено.", "Веб-поиск отключён."), 503));
            if (result is null)
                return NotFound(new ApiError(AiResponseMapper.NoDocuments(language), 404));

            return Ok(AiResponseMapper.Map(result, aiRequest!, clock.GetUtcNow()));
        }
        finally
        {
            concurrentRequests.Release();
        }
    }
}
