using Law.Application.Library;

namespace Law.Application.AIGateway;

public sealed class AIService(IDocumentReader documents, IAIGateway gateway, IArticleSearch? articles = null,
    IWebSearch? web = null)
{
    public const int MaxSources = 5;

    public bool WebEnabled => web is not null;

    public async Task<AIGatewayResult?> AskAsync(AIRequest request, CancellationToken cancellationToken = default,
        string? webSearchQuery = null)
    {
        ArgumentNullException.ThrowIfNull(request);

        var question = request.Messages.Last(message => message.Role == "user").Content;
        var sources = await documents.FindRelevantSourcesAsync(request.Filter, question, MaxSources, cancellationToken);
        IReadOnlyList<RelatedArticle> related = [];
        var searchUkraine = request.Filter.Country?.Value == "UA" ||
            (request.Filter.Country is null && webSearchQuery is not null);
        if (articles is not null && searchUkraine && request.Filter.TopicId is null)
        {
            related = await articles.FindAsync(question, request.InterfaceLanguage ?? "en", cancellationToken);
        }

        if (sources.Count != 0)
        {
            var result = await gateway.GenerateAsync(request, sources, cancellationToken);
            return result with { RelatedArticles = related };
        }
        if (related.Count != 0)
            return new AIGatewayResult(null, AIGatewayProvider.Library) { RelatedArticles = related };
        if (webSearchQuery is null || web is null)
            return null;

        // Only the explicit search string leaves the library. Never forward chat history.
        var links = await web.SearchAsync(webSearchQuery, request.InterfaceLanguage ?? "en", cancellationToken);
        return links.Count == 0 ? null : new AIGatewayResult(null, AIGatewayProvider.Web) { ExternalSources = links };
    }

}
