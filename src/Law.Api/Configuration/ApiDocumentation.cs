using Law.Api.Middleware;
using Microsoft.OpenApi;

namespace Law.Api.Configuration;

internal static class ApiDocumentation
{
    public static IServiceCollection AddApiDocumentation(
        this IServiceCollection services, bool bridgeEnabled, bool chatsEnabled) =>
        services.AddOpenApi(options =>
        {
            options.AddOperationTransformer((operation, _, _) =>
            {
                foreach (var parameter in operation.Parameters ?? [])
                {
                    if (parameter is not OpenApiParameter { In: ParameterLocation.Query } query)
                        continue;
                    if (operation.OperationId == "CompareCyberLaws" && query.Name is "first" or "second")
                        query.Required = true;
                    if (operation.OperationId is "ListLegalGlossaryTerms" or "GetLegalGlossaryTerm"
                        && query.Name is "country" or "language")
                        query.Required = true;
                }
                return Task.CompletedTask;
            });
            if (bridgeEnabled)
                options.AddDocumentTransformer((document, _, _) =>
                {
                    AddBridgeSecurity(document);
                    return Task.CompletedTask;
                });
            options.AddDocumentTransformer((document, _, _) =>
            {
                AddAiSecurity(document, chatsEnabled);
                return Task.CompletedTask;
            });
        });

    private static void AddBridgeSecurity(OpenApiDocument document)
    {
        const string agentKey = "AgentKey";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[agentKey] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header,
            Name = BridgeAuthentication.HeaderName,
            Description = "Per-site server credential. Each agent has its own key and allowed recipients."
        };
        foreach (var (_, path) in document.Paths.Where(p => p.Key.StartsWith("/api/bridge", StringComparison.Ordinal)))
            foreach (var operation in path.Operations!.Values)
                operation.Security = [new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(agentKey, document)] = []
                }];
    }

    private static void AddAiSecurity(OpenApiDocument document, bool chatsEnabled)
    {
        if (!document.Paths.TryGetValue("/api/ai/ask", out var path) ||
            path.Operations?.TryGetValue(HttpMethod.Post, out var ask) != true)
            return;

        if (ask is null) return;
        const string scheme = "LawAiKey";
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[scheme] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = AiAccessKeyMiddleware.HeaderName,
            Description = "Server-side key. Required in production; never identify a chat owner with this key."
        };
        ask.Security = [new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference(scheme, document)] = []
        }];
        if (!chatsEnabled)
            return;

        const string bearer = "ChatBearer";
        document.Components.SecuritySchemes[bearer] = new OpenApiSecurityScheme
            { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" };
        if (document.Paths.TryGetValue("/api/bridge/consents", out var create))
            create.Operations![HttpMethod.Post].Security![0][new OpenApiSecuritySchemeReference(bearer, document)] = [];
        foreach (var (route, item) in document.Paths.Where(p => p.Key.StartsWith("/api/chats", StringComparison.Ordinal)
            || p.Key.StartsWith("/api/agents/consents", StringComparison.Ordinal)))
        {
            if (item.Operations is null)
                continue;
            foreach (var operation in item.Operations.Values)
            {
                var requirements = new OpenApiSecurityRequirement
                    { [new OpenApiSecuritySchemeReference(bearer, document)] = [] };
                if (route.EndsWith("/ask", StringComparison.Ordinal))
                    requirements[new OpenApiSecuritySchemeReference(scheme, document)] = [];
                operation.Security = [requirements];
            }
        }
    }
}
