using System.Security.Claims;
using System.Threading.RateLimiting;
using Law.Api.Contracts;

namespace Law.Api.Configuration;

internal static class RequestLimits
{
    public static IServiceCollection AddRequestLimits(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddKeyedSingleton<SemaphoreSlim>("ai", (_, _) => new SemaphoreSlim(2, 2));
        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("bridge", http => RateLimitPartition.GetFixedWindowLimiter(
                $"bridge:{http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value}",
                _ => Window(environment.IsProduction() ? 120 : 1000)));
            options.AddPolicy("ai", _ => RateLimitPartition.GetFixedWindowLimiter(
                "ai-global", _ => Window(environment.IsProduction() ? 10 : 1000)));
            options.OnRejected = async (context, cancellationToken) =>
            {
                var request = context.HttpContext.Request;
                var language = request.Preferred();
                var message = request.Path.StartsWithSegments("/api/bridge")
                    ? language.Pick("Bridge request limit exceeded.",
                        "Перевищено ліміт запитів до мосту.", "Превышен лимит запросов к мосту.")
                    : language.Pick("AI request limit exceeded.",
                        "Перевищено ліміт AI-запитів.", "Превышен лимит AI-запросов.");
                await context.HttpContext.Response.WriteAsJsonAsync(
                    new ApiError(message, StatusCodes.Status429TooManyRequests), cancellationToken);
            };
        });
    }

    private static FixedWindowRateLimiterOptions Window(int limit) => new()
    {
        PermitLimit = limit,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0
    };
}
