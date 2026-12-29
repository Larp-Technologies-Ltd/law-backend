using Law.Api.Middleware;
using Microsoft.AspNetCore.Http;

namespace Law.Api.IntegrationTests;

public sealed class RequestValidationExceptionHandlerTests
{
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
