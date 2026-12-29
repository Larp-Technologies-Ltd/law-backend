using Law.Api.Contracts;
using Law.Application.Validation;
using Microsoft.AspNetCore.Diagnostics;

namespace Law.Api.Middleware;

public sealed class RequestValidationExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, message) = exception switch
        {
            RequestValidationException or ArgumentException => (400, exception.Message),
            HttpRequestException => (502, "Ошибка внешнего AI-провайдера."),
            _ => (0, "")
        };
        if (status == 0)
            return false;

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(
            new ApiError(message, status), cancellationToken);
        return true;
    }
}
