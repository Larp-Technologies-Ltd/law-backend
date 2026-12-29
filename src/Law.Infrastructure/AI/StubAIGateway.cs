using Law.Application.AIGateway;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Infrastructure.AI;

public sealed class StubAIGateway : IAIGateway
{
    public const int MaxExcerptLength = 2048;

    public Task<LegalAnswer> GenerateAsync(
        AIRequest request,
        IReadOnlyList<LegalDocument> documents,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var citations = documents.Select(document =>
        {
            var excerpt = (document.Content ?? document.Description ?? document.Title.Value).Trim();
            if (excerpt.Length > MaxExcerptLength)
                excerpt = excerpt[..MaxExcerptLength];

            return SourceCitation.Create(excerpt, document);
        }).ToArray();

        var titles = string.Join("; ", documents.Select(document => document.Title.Value));
        var answer = LegalAnswer.Create(
            $"Заглушка AIGateway: найдены документы по выбранным фильтрам в нашей базе: {titles}.",
            citations);

        return Task.FromResult(answer);
    }
}
