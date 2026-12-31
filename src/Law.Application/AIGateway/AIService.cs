using Law.Application.Library;

namespace Law.Application.AIGateway;

public sealed class AIService(IDocumentReader documents, IAIGateway gateway, IArticleSearch? articles = null)
{
    public const int MaxSources = 5;

    public async Task<AIGatewayResult?> AskAsync(AIRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var question = request.Messages.Last(message => message.Role == "user").Content;
        var sources = await documents.FindRelevantSourcesAsync(request.Filter, question, MaxSources, cancellationToken);
        IReadOnlyList<RelatedArticle> related = [];
        if (articles is not null && request.Filter.Country?.Value == "UA" && request.Filter.TopicId is null)
        {
            related = await articles.FindAsync(question, request.InterfaceLanguage ?? "en", cancellationToken);
        }

        if (sources.Count == 0)
            return related.Count == 0 ? null :
                new AIGatewayResult(null, AIGatewayProvider.Library) { RelatedArticles = related };

        var result = await gateway.GenerateAsync(request, sources, cancellationToken);
        return result with { RelatedArticles = related };
    }

}
