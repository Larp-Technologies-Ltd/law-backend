using Law.Application.Bridge;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

public sealed record ConsentDecision(string? Decision);

[ApiController, Route("api/agents/consents"), Authorize(Policy = "consent-owner")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UserConsentController(IConsentStore store) : ControllerBase
{
    private string Owner => BridgeConsentController.OwnerKey(User.FindFirst("iss")!.Value, User.FindFirst("sub")!.Value);

    [HttpGet(Name = "ListPendingAgentConsents")]
    [ProducesResponseType<IReadOnlyList<ConsentRequest>>(200)]
    public async Task<ActionResult<IReadOnlyList<ConsentRequest>>> List(CancellationToken ct) =>
        Ok(await store.PendingAsync(Owner, ct));

    [HttpPost("{id:guid}/decision", Name = "DecideAgentConsent")]
    [ProducesResponseType(204)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Decide(Guid id, ConsentDecision input, CancellationToken ct)
    {
        if (input.Decision is not ("approved" or "rejected")) return BadRequest();
        return (await store.DecideAsync(Owner, id, input.Decision, ct)) switch
        {
            ConsentResult.Success => NoContent(),
            ConsentResult.Conflict => Conflict(),
            _ => NotFound()
        };
    }
}
