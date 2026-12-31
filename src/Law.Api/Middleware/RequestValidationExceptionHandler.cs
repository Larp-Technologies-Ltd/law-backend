using Law.Api.Contracts;
using Law.Application.Validation;
using Microsoft.AspNetCore.Diagnostics;

namespace Law.Api.Middleware;

public sealed class RequestValidationExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var code = httpContext.Request.Preferred();
        var (status, message) = exception switch
        {
            RequestValidationException validation => (400, code.Pick(
                $"Invalid field: {validation.Field}.", $"Некоректне поле: {validation.Field}.", validation.Message)),
            ArgumentException => (400, code.Pick("Invalid request.", "Некоректний запит.", "Некорректный запрос.")),
            HttpRequestException => (502, code.Pick("AI provider error.", "Помилка AI-провайдера.", "Ошибка внешнего AI-провайдера.")),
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
