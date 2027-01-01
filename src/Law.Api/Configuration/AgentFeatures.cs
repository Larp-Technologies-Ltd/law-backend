using System.Security.Cryptography;
using System.Text.Json;
using Law.Api.Controllers;
using Law.Application.AIGateway;
using Law.Application.Chats;
using Law.Infrastructure.AI;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Law.Api.Configuration;

internal static class AgentFeatures
{
    public static bool AddAgentFeatures(this IServiceCollection services, IConfiguration config)
    {
        if (config.GetValue<bool>("WebSearch:Enabled"))
        {
            var key = config["WebSearch:ApiKey"];
            if (string.IsNullOrWhiteSpace(key) || key.Any(char.IsControl))
                throw new InvalidOperationException("WebSearch:ApiKey is required for Brave Search.");
            services.AddKeyedSingleton<HttpClient>("web-search", (_, _) => new HttpClient(
                new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5) }));
            services.AddSingleton<IWebSearch>(sp =>
                new BraveWebSearch(sp.GetRequiredKeyedService<HttpClient>("web-search"), key));
        }

        // Expiry commitments still apply if an operator later turns the chat API off.
        services.AddHostedService<ChatCleanup>();
        if (!config.GetValue<bool>("Chats:Enabled"))
        {
            services.AddControllers(o => o.Conventions.Add(new HideChats()));
            return false;
        }

        var authority = config["Chats:Authority"];
        var audience = config["Chats:Audience"];
        var retention = config.GetValue<int>("Chats:RetentionDays");
        if (!Uri.TryCreate(authority, UriKind.Absolute, out var uri) || uri.Scheme != "https"
            || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0
            || string.IsNullOrWhiteSpace(audience) || retention is < 1 or > 365)
            throw new InvalidOperationException("Chats require an HTTPS authority, audience and retention of 1–365 days.");

        void ConfigureOwner(JwtBearerOptions options)
        {
            options.Authority = authority;
            options.Audience = audience;
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.SaveToken = false;
            options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
            options.TokenValidationParameters.IgnoreTrailingSlashWhenValidatingAudience = false;
            options.Events.OnTokenValidated = context =>
            {
                foreach (var claim in new[] { "iss", "sub" })
                {
                    var values = context.Principal!.FindAll(claim).ToArray();
                    if (values.Length != 1 || string.IsNullOrWhiteSpace(values[0].Value)
                        || values[0].Value.Any(char.IsControl))
                        context.Fail("Missing or invalid owner identity.");
                }
                return Task.CompletedTask;
            };
        }

        var authentication = services.AddAuthentication("Bearer").AddJwtBearer(ConfigureOwner);
        var consentAudience = config["Bridge:ConsentAudience"];
        if (!string.IsNullOrEmpty(consentAudience))
        {
            if (consentAudience == audience || consentAudience.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)))
                throw new InvalidOperationException("Configure a separate Bridge:ConsentAudience.");
            authentication.AddJwtBearer("ConsentBearer", options =>
            {
                ConfigureOwner(options);
                options.TokenValidationParameters.ValidAudiences = [audience, consentAudience];
            });
        }
        else
        {
            authentication.AddPolicyScheme("ConsentBearer", null, o => o.ForwardDefault = "Bearer");
        }
        services.AddAuthorizationBuilder()
            .AddPolicy("chat-owner", p => p.RequireAuthenticatedUser().RequireClaim("iss").RequireClaim("sub"))
            .AddPolicy("consent-owner", p => p.AddAuthenticationSchemes("ConsentBearer")
                .RequireAuthenticatedUser().RequireClaim("iss").RequireClaim("sub"));

        var provider = config["AI:Provider"] ?? "stub";
        var model = config["AI:DefaultModel"] ?? AIRequest.DefaultModel;
        if (string.IsNullOrWhiteSpace(model) || model.Length > AIRequest.MaxModelLength || model.Any(char.IsControl))
            throw new InvalidOperationException("Invalid default chat model.");
        const string tools = "documents,articles";
        var id = Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new { provider, model, tools, policyVersion = 1 })));
        services.AddSingleton(new ChatPolicy(new AgentVersion(id, provider, model, tools), retention));
        services.AddScoped<ChatService>();
        return true;
    }

    private sealed class HideChats : IApplicationModelConvention
    {
        public void Apply(ApplicationModel application)
        {
            var controller = application.Controllers.SingleOrDefault(c => c.ControllerType == typeof(ChatsController));
            if (controller is not null)
                application.Controllers.Remove(controller);
        }
    }
}
