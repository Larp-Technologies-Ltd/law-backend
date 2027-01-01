using System.Security.Claims;
using Law.Api.Contracts;
using Law.Application.Bridge;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Law.Api.Controllers;

public sealed record AgentNetworkStatus(string Name, string Status, int AgentCount, string RouterName,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? ErrorMessage);

[ApiController]
public sealed class AgentNetworkController(AgentNetwork network, IConfiguration config) : ControllerBase
{
    [HttpGet("api/agents/status", Name = "GetAgentNetworkStatus"), AllowAnonymous]
    [ProducesResponseType<AgentNetworkStatus>(200)]
    public ActionResult<AgentNetworkStatus> Status(CancellationToken ct)
    {
        if (!config.GetValue<bool>("Bridge:Enabled"))
            return Ok(new AgentNetworkStatus("Meridian", "not-loaded", 0, "orchestrator", null));
        var snapshot = network.Status(ct);
        var status = snapshot.RouterAlive && snapshot.AgentCount > 0 ? "ready"
            : snapshot.Stale ? "error" : "loading";
        var error = status == "error" ? Request.Preferred().Pick("Agent heartbeat expired.",
            "Термін сигналу агента минув.", "Срок сигнала агента истёк.") : null;
        return Ok(new AgentNetworkStatus("Meridian", status, snapshot.AgentCount, "orchestrator", error));
    }

    [HttpPost("api/bridge/heartbeat", Name = "AgentHeartbeat"), Authorize(Policy = "bridge-agent"), EnableRateLimiting("bridge")]
    [ProducesResponseType(204)]
    public IActionResult Heartbeat(CancellationToken ct)
    {
        network.Heartbeat(User.FindFirstValue(ClaimTypes.NameIdentifier)!, ct);
        return NoContent();
    }
}
