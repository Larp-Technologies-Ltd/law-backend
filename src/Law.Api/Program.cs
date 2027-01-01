using Law.Api.Middleware;
using Law.Api.Configuration;
using Law.Api.Contracts;
using Law.Application;
using Law.Application.Bridge;
using Law.Infrastructure;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

var accessKey = builder.Configuration["AI:AccessKey"];
if (builder.Environment.IsProduction() && (string.IsNullOrWhiteSpace(accessKey) || accessKey.Length < 32))
    throw new InvalidOperationException("Production requires AI:AccessKey with at least 32 characters.");

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required.");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString,
    builder.Configuration["AI:Provider"] ?? "stub",
    builder.Configuration["AI:Nvidia:ApiKey"]);
builder.Services.AddControllers();
var chatsEnabled = builder.Services.AddAgentFeatures(builder.Configuration);
var bridgeEnabled = builder.Services.AddBridgeFeatures(builder.Configuration);
builder.Services.AddSingleton<AgentNetwork>();
builder.Services.AddControllers(options => options.Conventions.Add(
    new NetworkRoutes(bridgeEnabled, chatsEnabled)));
if (bridgeEnabled)
{
    builder.Services.AddScoped<IBridgeStore, BridgeStore>();
    builder.Services.AddScoped<BridgeOrchestrator>();
    builder.Services.AddHostedService<BridgeCleanup>();
    if (builder.Configuration.GetValue<bool>("Bridge:LocalLawHeartbeat"))
        builder.Services.AddHostedService<LocalLawHeartbeat>();
}
builder.Services.AddOpenApi(options =>
{
    options.AddOperationTransformer((operation, _, _) =>
    {
        if (operation.OperationId == "CompareCyberLaws")
        {
            foreach (var parameter in operation.Parameters ?? [])
                if (parameter is OpenApiParameter { In: ParameterLocation.Query, Name: "first" or "second" } country)
                    country.Required = true;
        }
        if (operation.OperationId is "ListLegalGlossaryTerms" or "GetLegalGlossaryTerm")
        {
            foreach (var parameter in operation.Parameters ?? [])
            {
                if (parameter is OpenApiParameter { In: ParameterLocation.Query, Name: "country" or "language" } glossaryScope)
                    glossaryScope.Required = true;
            }
        }
        return Task.CompletedTask;
    });
    if (bridgeEnabled)
        options.AddDocumentTransformer((document, _, _) =>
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
            foreach (var (route, path) in document.Paths.Where(p => p.Key.StartsWith("/api/bridge", StringComparison.Ordinal)))
                foreach (var operation in path.Operations!.Values)
                    operation.Security = [new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(agentKey, document)] = []
                    }];
            return Task.CompletedTask;
        });
    options.AddDocumentTransformer((document, _, _) =>
    {
        if (document.Paths.TryGetValue("/api/ai/ask", out var path) &&
            path.Operations?.TryGetValue(HttpMethod.Post, out var ask) == true)
        {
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
            if (chatsEnabled)
            {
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
        return Task.CompletedTask;
    });
});
builder.Services.AddKeyedSingleton<SemaphoreSlim>("ai", (_, _) => new SemaphoreSlim(2, 2));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("bridge", http => RateLimitPartition.GetFixedWindowLimiter(
        $"bridge:{http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value}",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Environment.IsProduction() ? 120 : 1000,
            Window = TimeSpan.FromMinutes(1), QueueLimit = 0
        }));
    options.OnRejected = async (context, cancellationToken) =>
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiError(context.HttpContext.Request.Preferred().Pick("AI request limit exceeded.",
                "Перевищено ліміт AI-запитів.", "Превышен лимит AI-запросов."), 429), cancellationToken);
    options.AddPolicy("ai", _ => RateLimitPartition.GetFixedWindowLimiter(
        "ai-global", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Environment.IsProduction() ? 10 : 1000,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        }));
});
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.SuppressMapClientErrors = true;
    options.InvalidModelStateResponseFactory = context =>
    {
        var message = context.HttpContext.Request.Preferred().Pick(
            "Invalid request.", "Некоректний запит.", "Некорректный запрос.");
        return new BadRequestObjectResult(new ApiError(message, StatusCodes.Status400BadRequest));
    };
});
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"])
        .AllowAnyHeader()
        .AllowAnyMethod()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<RequestValidationExceptionHandler>();
builder.Services.TryAddSingleton(TimeProvider.System);

var app = builder.Build();

if (builder.Configuration.GetValue("Database:AutoMigrate", true))
{
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

app.UseExceptionHandler(handler => handler.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new ApiError(context.Request.Preferred().Pick(
        "Internal server error.", "Внутрішня помилка сервера.", "Внутренняя ошибка сервера."), 500));
}));
if (!builder.Environment.IsProduction())
    app.UseHttpsRedirection();
app.UseRouting();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
        context.Response.Headers.AppendCommaSeparatedValues("Vary", "Accept-Language");
    await next();
});
app.UseCors("Frontend");
app.UseStatusCodePages(async context =>
{
    var response = context.HttpContext.Response;
    var code = context.HttpContext.Request.Preferred();
    await response.WriteAsJsonAsync(new ApiError(
        response.StatusCode == 404
            ? code.Pick("Resource not found.", "Ресурс не знайдено.", "Ресурс не найден.")
            : code.Pick("Request failed.", "Помилка запиту.", "Ошибка запроса."),
        response.StatusCode));
});
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/chats") || context.Request.Path.StartsWithSegments("/api/bridge")
        || context.Request.Path.StartsWithSegments("/api/agents"))
        context.Response.Headers.CacheControl = "private, no-store";
    await next();
});
if (chatsEnabled || bridgeEnabled)
{
    app.UseAuthentication();
    app.UseAuthorization();
}
app.UseMiddleware<AiAccessKeyMiddleware>();
app.UseRateLimiter();

app.MapControllers();
app.MapOpenApi().ExcludeFromDescription();
app.MapGet("/health", () => Results.Ok()).WithName("GetHealth");
app.MapGet("/health/ready", async (AppDbContext database, CancellationToken cancellationToken) =>
    await database.Database.CanConnectAsync(cancellationToken)
        ? Results.Ok()
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable)).WithName("GetReadiness");

app.Run();

public partial class Program { }
