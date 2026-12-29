using Law.Api.Contracts;
using Law.Application.AIGateway;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/ai")]
public sealed class AiController(AIService ai, TimeProvider clock, IConfiguration configuration) : ControllerBase
{
    [HttpPost("ask")]
    public async Task<ActionResult<AiAskResponse>> Ask(
        [FromBody] AiAskRequest request,
        CancellationToken cancellationToken = default)
    {
        var aiRequest = request.ToApplicationRequest(configuration["AI:DefaultModel"]);
        var answer = await ai.AskAsync(aiRequest, cancellationToken);

        if (answer is null)
        {
            return NotFound(new ApiError("В базе не найдено документов, подходящих под запрос и фильтры.", 404));
        }

        return Ok(AiResponseMapper.Map(answer, aiRequest, clock.GetUtcNow(),
            string.Equals(configuration["AI:Provider"], "nvidia", StringComparison.OrdinalIgnoreCase)));
    }
}
