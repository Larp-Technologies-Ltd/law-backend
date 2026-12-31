using System.Security.Cryptography;
using System.Text;
using Law.Api.Contracts;

namespace Law.Api.Middleware;

/// <summary>Protects paid AI calls independently of public document endpoints.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireAiKeyAttribute : Attribute;

public sealed class AiAccessKeyMiddleware(RequestDelegate next, IConfiguration configuration)
{
    internal const string HeaderName = "X-API-Key";

    public Task InvokeAsync(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<RequireAiKeyAttribute>() is null)
            return next(context);
        var expected = configuration["AI:AccessKey"];
        if (string.IsNullOrEmpty(expected))
            return next(context); // Startup forbids this in Production.

        var headers = context.Request.Headers[HeaderName];
        var candidate = headers.Count == 1 ? headers[0] : null;
        if (candidate is not null && candidate.Length <= 512 &&
            CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
                SHA256.HashData(Encoding.UTF8.GetBytes(candidate))))
            return next(context);

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return context.Response.WriteAsJsonAsync(new ApiError(context.Request.Preferred().Pick(
            "Invalid API key.", "Недійсний ключ API.", "Недействительный API-ключ."), 401));
    }
}
