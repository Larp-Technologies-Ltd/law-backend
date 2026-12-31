using System.Security.Cryptography;
using System.Text;
using Law.Api.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Law.Api.Middleware;

/// <summary>Protects paid AI calls independently of public document endpoints.</summary>
public sealed class AiAccessKeyFilter(IConfiguration configuration) : IAuthorizationFilter
{
    internal const string HeaderName = "X-API-Key";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var expected = configuration["AI:AccessKey"];
        if (string.IsNullOrEmpty(expected))
            return; // Startup forbids this in Production.

        var headers = context.HttpContext.Request.Headers[HeaderName];
        var candidate = headers.Count == 1 ? headers[0] : null;
        if (candidate is not null && candidate.Length <= 512 &&
            CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
                SHA256.HashData(Encoding.UTF8.GetBytes(candidate))))
            return;

        context.Result = new UnauthorizedObjectResult(new ApiError(context.HttpContext.Request.Preferred().Pick(
            "Invalid API key.", "Недійсний ключ API.", "Недействительный API-ключ."), 401));
    }
}
