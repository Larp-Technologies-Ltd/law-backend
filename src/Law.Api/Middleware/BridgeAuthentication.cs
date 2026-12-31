using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Law.Api.Middleware;

internal sealed class BridgeAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    BridgeAuthentication.Credentials credentials)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "AgentKey";
    internal const string HeaderName = "X-Agent-Key";
    internal sealed record Credentials(IReadOnlyDictionary<string, byte[]> Hashes);

    internal static bool IsValidKey(string key) =>
        key.Length is >= 32 and <= 256 && key.All(c => c is >= '!' and <= '~');

    internal static byte[] Hash(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var values = Request.Headers[HeaderName];
        if (values.Count != 1 || values[0] is not { } key || !IsValidKey(key))
            return Task.FromResult(AuthenticateResult.NoResult());

        var hash = Hash(key);
        string? agent = null;
        foreach (var (id, expected) in credentials.Hashes)
            if (CryptographicOperations.FixedTimeEquals(hash, expected))
                agent = id;

        if (agent is null)
            return Task.FromResult(AuthenticateResult.NoResult());

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, agent)], Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
