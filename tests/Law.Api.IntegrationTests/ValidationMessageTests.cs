using System.Net;
using System.Net.Http.Json;
using Law.Api.Contracts;

namespace Law.Api.IntegrationTests;

public sealed class ValidationMessageTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Theory]
    [InlineData("/api/documents?language=uk&page=abc", 400, "Некоректний запит.")]
    [InlineData("/api/articles/missing?language=uk", 404, "Ресурс не знайдено.")]
    public async Task Errors_HonorExplicitLanguage(string path, int status, string message)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.AcceptLanguage.ParseAdd("en");
        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(new ApiError(message, status), await response.Content.ReadFromJsonAsync<ApiError>());
    }

    [Theory]
    [InlineData("/api/documents/00000000-0000-0000-0000-000000000000")]
    [InlineData("/api/articles/missing")]
    [InlineData("/api/glossary/00000000-0000-0000-0000-000000000000?country=UA&language=uk")]
    public async Task MissingItem_ReturnsApiError(string path)
    {
        using var response = await fixture.Client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(new ApiError("Resource not found.", 404), await response.Content.ReadFromJsonAsync<ApiError>());
    }

    [Theory]
    [InlineData(null, "Page must be at least 1.")]
    [InlineData("uk", "Номер сторінки має бути не менше 1.")]
    [InlineData("ru", "Номер страницы должен быть не меньше 1.")]
    public async Task Documents_InvalidPage_ReturnsLocalizedMessage(string? language, string expected)
    {
        await fixture.ResetDatabaseAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/documents?page=0");
        if (language is not null)
            request.Headers.TryAddWithoutValidation("Accept-Language", language);

        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(new ApiError(expected, 400), await response.Content.ReadFromJsonAsync<ApiError>());
    }

    [Fact]
    public async Task Ask_ValidationMessagesDistinguishEmptyMessagesAndInvalidRole()
    {
        await fixture.ResetDatabaseAsync();
        using var empty = await fixture.Client.PostAsJsonAsync("/api/ai/ask", new { messages = Array.Empty<object>() });
        using var invalidRole = await fixture.Client.PostAsJsonAsync("/api/ai/ask", new
        {
            messages = new[] { new { role = "invalid-role", content = "Question" } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidRole.StatusCode);
        var emptyMessage = (await empty.Content.ReadFromJsonAsync<ApiError>())!.Message;
        var roleMessage = (await invalidRole.Content.ReadFromJsonAsync<ApiError>())!.Message;
        Assert.Contains("messages", emptyMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("messages", roleMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("role", roleMessage, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(emptyMessage, roleMessage);
    }

    [Fact]
    public async Task Ask_EmptyMessages_UsesInterfaceLanguageBeforeAcceptLanguage()
    {
        await fixture.ResetDatabaseAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai/ask")
        {
            Content = JsonContent.Create(new { messages = Array.Empty<object>(), interfaceLanguage = "uk" })
        };
        request.Headers.TryAddWithoutValidation("Accept-Language", "en");

        using var response = await fixture.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(new ApiError("Додайте хоча б одне повідомлення.", 400),
            await response.Content.ReadFromJsonAsync<ApiError>());
    }
}
