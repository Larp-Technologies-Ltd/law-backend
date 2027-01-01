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

var builder = WebApplication.CreateBuilder(args);
builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromSeconds(115));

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
// A feature toggle must not extend retention of already issued requests.
builder.Services.AddScoped<IConsentStore, ConsentStore>();
builder.Services.AddHostedService<ConsentCleanup>();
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
builder.Services.AddApiDocumentation(bridgeEnabled, chatsEnabled);
builder.Services.AddRequestLimits(builder.Environment);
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
