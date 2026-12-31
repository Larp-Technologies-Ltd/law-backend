using System.Security.Claims;
using Law.Api.Contracts;
using Law.Application.Bridge;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Law.Api.Controllers;

public sealed record SendBrief(string? Summary, string? Recipient = null, Guid? ThreadId = null);

[ApiController, Route("api/bridge"), Authorize(Policy = "bridge-agent")]
public sealed class BridgeController(BridgeOrchestrator bridge) : ControllerBase
{
    private string Agent => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost("briefs", Name = "SendAgentBrief"), EnableRateLimiting("bridge")]
    [RequestSizeLimit(16384)]
    [ProducesResponseType<Brief>(201)]
    [ProducesResponseType<ApiError>(400)]
    [ProducesResponseType<ApiError>(403)]
    [ProducesResponseType<ApiError>(409)]
    [ProducesResponseType<ApiError>(429)]
    public async Task<ActionResult<Brief>> Send(SendBrief request, CancellationToken ct)
    {
        var result = await bridge.SendAsync(Agent, request.Recipient, request.Summary, request.ThreadId, ct);
        var language = Request.Preferred();
        return result.Status switch
        {
            DeliveryStatus.Sent => StatusCode(201, result.Message),
            DeliveryStatus.Invalid => BadRequest(new ApiError(language.Pick(
                "Provide a summary of 1–2000 characters and omit threadId or use a nonempty UUID.",
                "Вкажіть стислий виклад (1–2000 символів). threadId можна пропустити або вказати ненульовий UUID.",
                "Укажите сводку (1–2000 символов). threadId можно пропустить или указать ненулевой UUID."), 400)),
            DeliveryStatus.Forbidden => StatusCode(403, new ApiError(language.Pick(
                "Route forbidden.", "Маршрут заборонено.", "Маршрут запрещён."), 403)),
            _ => Conflict(new ApiError(language.Pick("Delivery conflict.", "Конфлікт доставки.", "Конфликт доставки."), 409))
        };
    }

    [HttpGet("inbox", Name = "ListAgentBriefs")]
    public Task<IReadOnlyList<Brief>> Inbox(CancellationToken ct) => bridge.InboxAsync(Agent, ct);

    [HttpGet("inbox/{id:guid}", Name = "ReadAgentBrief")]
    public async Task<ActionResult<Brief>> Read(Guid id, CancellationToken ct) =>
        await bridge.FindAsync(Agent, id, ct) is { } brief ? Ok(brief) : NotFound();

    [HttpDelete("inbox/{id:guid}", Name = "AcknowledgeAgentBrief")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Ack(Guid id, CancellationToken ct) =>
        await bridge.AckAsync(Agent, id, ct) ? NoContent() : NotFound();
}
