using Law.Application.Library;
using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

public sealed class AIService(IDocumentReader documents, IAIGateway gateway)
{
    public const int MaxSources = 5;

    public async Task<LegalAnswer?> AskAsync(AIRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sources = await documents.GetSourcesAsync(request.Filter, MaxSources, cancellationToken);
        if (sources.Count == 0)
            return null;

        return await gateway.GenerateAsync(request, sources, cancellationToken);
    }
}
