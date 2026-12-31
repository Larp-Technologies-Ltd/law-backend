using Law.Api.Middleware;
using Law.Api.Contracts;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Law.Api.IntegrationTests;

public sealed class RequestValidationExceptionHandlerTests
{
    [Fact]
    public async Task ProviderFailure_UsesChosenInterfaceLanguage()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = "en";
        context.Request.SetInterfaceLanguage("uk");
        using var body = new MemoryStream();
        context.Response.Body = body;
        var handled = await new RequestValidationExceptionHandler().TryHandleAsync(
            context, new HttpRequestException(), CancellationToken.None);
        Assert.True(handled);
        Assert.Equal(502, context.Response.StatusCode);
        using var json = JsonDocument.Parse(body.ToArray());
        Assert.Equal("Помилка AI-провайдера.", json.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task ProgrammingError_IsNotConvertedToBadRequest()
    {
        var handler = new RequestValidationExceptionHandler();
        var context = new DefaultHttpContext();

        var handled = await handler.TryHandleAsync(
            context, new InvalidOperationException("Internal provider error"), CancellationToken.None);

        Assert.False(handled);
        Assert.False(context.Response.HasStarted);
    }

}
