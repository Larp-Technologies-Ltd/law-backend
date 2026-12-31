using System.Net;
using System.Text.Json;
using Law.Application.AIGateway;

namespace Law.Infrastructure.AI;

public sealed class BraveWebSearch(HttpClient client, string apiKey) : IWebSearch
{
    private const string Endpoint = "https://api.search.brave.com/res/v1/web/search";
    private const int MaxResponseBytes = 256 * 1024;

    public async Task<IReadOnlyList<WebReference>> SearchAsync(
        string query, string language, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            return await FetchAsync(query, language, deadline.Token);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("Search provider timed out.", ex);
        }
    }

    private async Task<IReadOnlyList<WebReference>> FetchAsync(
        string query, string language, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(query) || language is not ("uk" or "en" or "ru"))
            throw new HttpRequestException("Invalid web search parameters.");

        var url = $"{Endpoint}?q={Uri.EscapeDataString(query)}&search_lang={language}&count=5&safesearch=strict";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Add("X-Subscription-Token", apiKey);

        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Brave returned HTTP {(int)response.StatusCode}.", null, response.StatusCode);

        try
        {
            if (response.Content.Headers.ContentLength > MaxResponseBytes)
                throw new HttpRequestException("Brave response too large.");
            await response.Content.LoadIntoBufferAsync(MaxResponseBytes, cancellationToken);
            using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancellationToken));
            return ReadReferences(json.RootElement, cancellationToken);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or IOException)
        {
            throw new HttpRequestException("Invalid Brave response.");
        }
    }

    private static IReadOnlyList<WebReference> ReadReferences(JsonElement root, CancellationToken cancellationToken)
    {
        if (root.ValueKind != JsonValueKind.Object)
            throw new HttpRequestException("Invalid Brave response.");
        if (!root.TryGetProperty("web", out var web) || web.ValueKind == JsonValueKind.Null)
            return [];
        if (web.ValueKind != JsonValueKind.Object || !web.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array)
            throw new HttpRequestException("Invalid Brave results.");

        var references = new List<WebReference>(3);
        var seen = new HashSet<Uri>();
        foreach (var item in results.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.ValueKind != JsonValueKind.Object
                || !item.TryGetProperty("title", out var title) || title.ValueKind != JsonValueKind.String
                || !item.TryGetProperty("url", out var url) || url.ValueKind != JsonValueKind.String)
                continue;

            var text = title.GetString()!;
            var link = url.GetString()!;
            if (string.IsNullOrWhiteSpace(text) || text.Length > 300 || text.Any(char.IsControl)
                || text.Contains('<') || text.Contains('>')
                || link.Length > 2048 || link.Any(char.IsWhiteSpace) || link.Any(char.IsControl)
                || !Uri.TryCreate(link, UriKind.Absolute, out var uri) || !uri.IsWellFormedOriginalString()
                || uri.Scheme != Uri.UriSchemeHttps || uri.HostNameType != UriHostNameType.Dns
                || uri.UserInfo.Length != 0 || link.StartsWith("https://@", StringComparison.OrdinalIgnoreCase))
                continue;

            var host = uri.IdnHost.TrimEnd('.');
            if (!host.Contains('.') || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
                || IPAddress.TryParse(host, out _) || !seen.Add(uri))
                continue;

            references.Add(new WebReference(text.Trim(), uri.AbsoluteUri));
            if (references.Count == 3)
                break;
        }
        return references;
    }
}
