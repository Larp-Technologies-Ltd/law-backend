using Law.Api.Contracts;
using Law.Api.Middleware;
using Law.Application.AIGateway;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/ai")]
[ServiceFilter(typeof(AiAccessKeyFilter))]
[EnableRateLimiting("ai")]
public sealed class AiController(AIService ai, TimeProvider clock, IConfiguration configuration) : ControllerBase
{
    private static readonly SemaphoreSlim ConcurrentRequests = new(2);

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
        if (!await ConcurrentRequests.WaitAsync(0, cancellationToken))
            return StatusCode(429, new ApiError("Слишком много одновременных AI-запросов.", 429));
        try
        {
            var headerLanguage = Request.GetTypedHeaders().AcceptLanguage
                .Where(language => (language.Quality ?? 1) > 0)
                .OrderByDescending(language => language.Quality ?? 1)
                .Select(language => AIRequest.NormalizeInterfaceLanguage(language.Value.Value))
                .FirstOrDefault(language => language is not null);
            var aiRequest = request.ToApplicationRequest(configuration["AI:DefaultModel"], headerLanguage);
            var result = await ai.AskAsync(aiRequest, cancellationToken);

            if (result is null)
                return NotFound(new ApiError(AiResponseMapper.NoDocuments(aiRequest.InterfaceLanguage), 404));

            return Ok(AiResponseMapper.Map(result, aiRequest, clock.GetUtcNow()));
        }
        finally
        {
            ConcurrentRequests.Release();
        }
    }
}
