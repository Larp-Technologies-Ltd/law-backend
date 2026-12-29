using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Infrastructure.AI;

public sealed class StubAIGateway : IAIGateway
{
    public const int MaxExcerptLength = 2048;

    public Task<AIGatewayResult> GenerateAsync(
        AIRequest request,
        IReadOnlyList<RetrievedSource> sources,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var citations = sources.Select(source => SourceCitation.Create(source.Excerpt, source.Document)).ToArray();

        var titles = string.Join("; ", sources.Select(source => source.Document.Title.Value));
        var answer = LegalAnswer.Create(
            $"Заглушка AIGateway: найдены документы по выбранным фильтрам в нашей базе: {titles}.",
            citations);

        return Task.FromResult(new AIGatewayResult(answer, AIGatewayProvider.Stub));
    }
}
