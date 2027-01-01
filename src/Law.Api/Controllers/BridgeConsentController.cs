using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Law.Api.Contracts;
using Law.Application.Bridge;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Law.Api.Controllers;

public sealed record CreateConsent(string? Action, string? Description, string? Type, string? Origin = null);

[ApiController, Route("api/bridge/consents"), Authorize(Policy = "bridge-agent"), EnableRateLimiting("bridge")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BridgeConsentController(IConsentStore store) : ControllerBase
{
    [HttpPost(Name = "CreateAgentConsent"), RequestSizeLimit(16384)]
    [ProducesResponseType<ConsentRequest>(201)]
    [ProducesResponseType<ApiError>(400)]
    [ProducesResponseType(401)]
    [ProducesResponseType(503)]
    public async Task<IActionResult> Create(CreateConsent input, CancellationToken ct)
    {
        var auth = await HttpContext.AuthenticateAsync("ConsentBearer");
        var issuer = auth.Principal?.FindFirst("iss")?.Value;
        var subject = auth.Principal?.FindFirst("sub")?.Value;
        if (!auth.Succeeded || string.IsNullOrEmpty(issuer) || string.IsNullOrEmpty(subject))
            return Unauthorized();
        if (!ValidText(input.Action, 256) || !ValidText(input.Description, 2000) ||
            input.Type is not ("external_origin" or "data_write" or "irreversible") ||
            (input.Type == "external_origin" ? !ValidOrigin(input.Origin) : input.Origin is not null))
            return BadRequest(new ApiError(Request.Preferred().Pick("Invalid consent request.",
                "Некоректний запит на згоду.", "Некорректный запрос согласия."), 400));
        var owner = OwnerKey(issuer, subject);
        var result = await store.CreateAsync(owner, User.FindFirstValue(ClaimTypes.NameIdentifier)!,
            input.Action!.Trim(), input.Description!.Trim(), input.Type!, input.Origin, ct);
        if (result.Result == ConsentResult.Full) return StatusCode(503);
        return StatusCode(201, result.Request);
    }

    [HttpPost("{id:guid}/consume", Name = "ConsumeAgentConsent")]
    [ProducesResponseType<ConsentReceipt>(200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(409)]
    public async Task<IActionResult> Consume(Guid id, CancellationToken ct)
    {
        var result = await store.ConsumeAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, id, ct);
        return result.Result switch
        {
            ConsentResult.Success => Ok(result.Receipt),
            ConsentResult.Conflict => Conflict(),
            _ => NotFound()
        };
    }

    internal static string OwnerKey(string issuer, string subject) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(issuer + "\0" + subject)));

    private static bool ValidText(string? value, int max) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= max && !value.Any(char.IsControl);

    private static bool ValidOrigin(string? value) =>
        value is not null && value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host) &&
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) &&
        string.IsNullOrEmpty(uri.Fragment) && uri.AbsolutePath == "/" &&
        value.IndexOfAny(['?', '#', '\\']) < 0 &&
        !value[("https://".Length)..].Contains('/');
}
