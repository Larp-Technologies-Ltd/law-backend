using System.Net;
using System.Text;
using Law.Application.AIGateway;
using Law.Infrastructure.AI;
using Microsoft.AspNetCore.WebUtilities;

namespace Law.Api.IntegrationTests;

public sealed class BraveWebSearchTests
{
    private const string Query = "реєстр & q=other + #1";
    private const string Token = "test-subscription-token";

    [Fact]
    public async Task CallerCancellation_IsNotAProviderFailure()
    {
        var handler = new BraveHandler("{}");
        using var client = new HttpClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new BraveWebSearch(client, Token).SearchAsync(Query, "uk", new CancellationToken(true)));
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task StalledBody_IsBoundedByProviderDeadline()
    {
        using var client = new HttpClient(new StalledHandler());
        var failure = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new BraveWebSearch(client, Token).SearchAsync(Query, "uk", default).WaitAsync(TimeSpan.FromSeconds(15)));
        Assert.IsAssignableFrom<OperationCanceledException>(failure.InnerException);
    }

    private sealed class StalledHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage { Content = new StreamContent(new StalledStream()) });
    }

    private sealed class StalledStream : MemoryStream
    {
        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
            Task.Delay(Timeout.Infinite, cancellationToken);
    }

    [Fact]
    public async Task Search_OnlyRequestsBraveAndKeepsFirstThreeDistinctSafeResults()
    {
        var handler = new BraveHandler("""
            {"web":{"results":[
              {"title":"HTTP","url":"http://example.org/a"},
              {"title":"IPv4","url":"https://192.0.2.1/a"},
              {"title":"IPv6","url":"https://[::1]/a"},
              {"title":"Local","url":"https://localhost/a"},
              {"title":"Credentials","url":"https://user:pass@example.org/a"},
              {"title":"First","url":"https://example.org/one"},
              {"title":"Duplicate","url":"https://example.org/one"},
              {"title":"Second","url":"https://example.org/two"},
              {"title":"Third","url":"https://example.org/three"},
              {"title":"Fourth","url":"https://example.org/four"}
            ]}}
            """);
        using var client = new HttpClient(handler);
        var results = await new BraveWebSearch(client, Token).SearchAsync(Query, "uk", CancellationToken.None);

        Assert.Equal(1, handler.Calls);
        Assert.Collection(results,
            item => Assert.Equal(new WebReference("First", "https://example.org/one"), item),
            item => Assert.Equal(new WebReference("Second", "https://example.org/two"), item),
            item => Assert.Equal(new WebReference("Third", "https://example.org/three"), item));
    }

    [Fact]
    public async Task Search_EmptyResultsReturnEmptyList()
    {
        using var client = new HttpClient(new BraveHandler("""{"web":{"results":[]}}"""));
        var search = new BraveWebSearch(client, Token);
        Assert.Empty(await search.SearchAsync(Query, "uk", CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "rate limited")]
    [InlineData(HttpStatusCode.OK, "{")]
    public async Task Search_DoesNotTreatProviderErrorsAsEmptyResults(HttpStatusCode status, string body)
    {
        using var client = new HttpClient(new BraveHandler(body, status));
        var search = new BraveWebSearch(client, Token);
        await Assert.ThrowsAsync<HttpRequestException>(() => search.SearchAsync(Query, "uk", CancellationToken.None));
    }

    private sealed class BraveHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Null(request.Content);
            var uri = Assert.IsType<Uri>(request.RequestUri);
            Assert.Equal("https://api.search.brave.com/res/v1/web/search", uri.GetLeftPart(UriPartial.Path));
            Assert.Equal(Token, Assert.Single(request.Headers.GetValues("X-Subscription-Token")));
            var parameters = QueryHelpers.ParseQuery(uri.Query);
            Assert.Equal(4, parameters.Count);
            Assert.Equal(Query, parameters["q"].ToString());
            Assert.Equal("uk", parameters["search_lang"].ToString());
            Assert.Equal("5", parameters["count"].ToString());
            Assert.Equal("strict", parameters["safesearch"].ToString());
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
