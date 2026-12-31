using System.Security.Claims;
using System.Security.Cryptography;
using Law.Api.Controllers;
using Law.Api.Middleware;
using Law.Application.Bridge;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Law.Api.Configuration;

internal static class BridgeFeatures
{
    internal static bool AddBridgeFeatures(this IServiceCollection services, IConfiguration config)
    {
        if (!config.GetValue<bool>("Bridge:Enabled"))
        {
            // An unconfigured disabled bridge must not fall through to the AI credential gate.
            services.AddAuthorizationBuilder().AddPolicy("bridge-agent", p => p.RequireAssertion(_ => false));
            services.AddControllers(o => o.Conventions.Add(new HideBridge()));
            return false;
        }

        var retention = config.GetValue<int>("Bridge:RetentionHours");
        if (retention is < 1 or > 168)
            throw new InvalidOperationException("Bridge:RetentionHours must be between 1 and 168.");

        if (config.GetSection("Bridge:Agents").GetChildren().Any(agent => agent.Key is not null &&
            (!char.IsAsciiLetterLower(agent.Key[0]) || !agent.Key.All(c => char.IsAsciiLetterLower(c)
                || char.IsAsciiDigit(c) || c == '-'))))
            throw new InvalidOperationException("Invalid bridge agent name.");

        var targets = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var hashes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var reserved = new[] { config["AI:AccessKey"], config["AI:Nvidia:ApiKey"], config["WebSearch:ApiKey"] }
            .OfType<string>().Select(BridgeAuthentication.Hash).ToArray();
        foreach (var agent in config.GetSection("Bridge:Agents").GetChildren())
        {
            var id = agent.Key;
            if (id.Length is < 1 or > 32 || !char.IsAsciiLetterLower(id[0])
                || id.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-'))
                throw new InvalidOperationException("Invalid bridge agent name.");

            var key = agent["Key"];
            if (key is null || !BridgeAuthentication.IsValidKey(key))
                throw new InvalidOperationException("Bridge keys require 32–256 visible ASCII characters.");
            var hash = BridgeAuthentication.Hash(key);
            if (string.Equals(key, config["AI:AccessKey"], StringComparison.Ordinal) ||
                string.Equals(key, config["AI:Nvidia:ApiKey"], StringComparison.Ordinal) ||
                string.Equals(key, config["WebSearch:ApiKey"], StringComparison.Ordinal))
                throw new InvalidOperationException("Bridge keys must be unique and separate from service keys.");
            if (reserved.Concat(hashes.Values).Any(other => CryptographicOperations.FixedTimeEquals(hash, other)))
                throw new InvalidOperationException("Bridge keys must be unique and separate from service keys.");

            hashes.Add(id, hash);
            targets.Add(id, (agent["Targets"] ?? "").Split(',', StringSplitOptions.TrimEntries));
        }

        if (targets.Count < 2 || !targets.ContainsKey("orchestrator"))
            throw new InvalidOperationException("Bridge requires orchestrator and at least one other agent.");
        foreach (var (id, destinations) in targets)
            if (destinations.Any(target => target == id || !targets.ContainsKey(target))
                || destinations.Distinct(StringComparer.Ordinal).Count() != destinations.Length)
                throw new InvalidOperationException("Bridge targets must be distinct, configured agents other than self.");

        services.AddSingleton(new BridgePolicy(targets, retention));
        // Without chats, ASP.NET would otherwise promote the sole scheme to the default.
        AppContext.SetSwitch("Microsoft.AspNetCore.Authentication.SuppressAutoDefaultScheme", true);
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, BridgeAuthentication>(
            BridgeAuthentication.SchemeName, _ => { });
        services.AddSingleton(new BridgeAuthentication.Credentials(hashes));
        services.AddAuthorizationBuilder().AddPolicy("bridge-agent", p => p
            .AddAuthenticationSchemes(BridgeAuthentication.SchemeName)
            .RequireAuthenticatedUser().RequireClaim(ClaimTypes.NameIdentifier));
        return true;
    }

    private sealed class HideBridge : IApplicationModelConvention
    {
        public void Apply(ApplicationModel application)
        {
            var controller = application.Controllers.SingleOrDefault(c => c.ControllerType == typeof(BridgeController));
            if (controller is not null)
                application.Controllers.Remove(controller);
        }
    }
}
