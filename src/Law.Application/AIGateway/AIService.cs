using Law.Application.Library;

namespace Law.Application.AIGateway;

public sealed class AIService(IDocumentReader documents, IAIGateway gateway)
{
    public const int MaxSources = 5;

    public async Task<AIGatewayResult?> AskAsync(AIRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var question = request.Messages.Last(message => message.Role == "user").Content;
        var sources = await documents.FindRelevantSourcesAsync(request.Filter, question, MaxSources, cancellationToken);
        if (sources.Count == 0)
            return null;

        return await gateway.GenerateAsync(request, sources, cancellationToken);
    }
}
