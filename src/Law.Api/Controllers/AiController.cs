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
    public async Task<ActionResult<AiAskResponse>> Ask(
        [FromBody] AiAskRequest request,
        CancellationToken cancellationToken = default)
    {
        var language = AIRequest.NormalizeInterfaceLanguage(request.InterfaceLanguage) ?? Request.Preferred();
        Request.SetInterfaceLanguage(language);
        if (request.TryToApplicationRequest(configuration["AI:DefaultModel"], language, out var aiRequest) is { } failure)
            return BadRequest(failure.ToApiError(language));
        if (!await concurrentRequests.WaitAsync(0, cancellationToken))
            return StatusCode(429, new ApiError(language.Pick("Too many concurrent AI requests.",
                "Забагато одночасних AI-запитів.", "Слишком много одновременных AI-запросов."), 429));
        try
        {
            var result = await ai.AskAsync(aiRequest!, cancellationToken);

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
