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
            RequestValidationException validation => (400,
                new ValidationFailure(validation.Field, validation.Error, validation.Limit).ToApiError(code).Message),
            ArgumentException => (400, code.Pick("Invalid request.", "Некоректний запит.", "Некорректный запрос.")),
            HttpRequestException { StatusCode: System.Net.HttpStatusCode.TooManyRequests } =>
                (429, code.Pick("AI provider request limit reached. Try again later.",
                    "Вичерпано ліміт запитів до ШІ. Спробуйте пізніше.",
                    "Достигнут лимит запросов к ИИ. Попробуйте позже.")),
            HttpRequestException { StatusCode: System.Net.HttpStatusCode.GatewayTimeout } =>
                (504, code.Pick("AI provider timed out.", "Час очікування відповіді ШІ вичерпано.",
                    "Истекло время ожидания ответа ИИ.")),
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
