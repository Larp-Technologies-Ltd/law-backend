using Law.Application.AIGateway;
using Law.Application.Library;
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

        var citations = sources.Select(source => source.TryCreateCitation(source.Excerpt)
            ?? throw new InvalidDataException("AI вернул некорректный ответ с источниками.")).ToArray();

        var titles = string.Join("; ", sources.Select(source => source.Document.Title.Value));
        var text = request.InterfaceLanguage switch
        {
            "uk" => $"Тестова відповідь: за вибраними фільтрами знайдено документи: {titles}.",
            "en" => $"Test answer: documents found using the selected filters: {titles}.",
            _ => $"Заглушка AIGateway: найдены документы по выбранным фильтрам в нашей базе: {titles}."
        };
        var answer = LegalAnswer.Create(text, citations);

        return Task.FromResult(new AIGatewayResult(answer, AIGatewayProvider.Stub));
    }
}
