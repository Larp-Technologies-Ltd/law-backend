using Law.Application.AIGateway;
using Law.Domain.ValueObjects;

namespace Law.Api.Contracts;

internal static class AiResponseMapper
{
    private const string Disclaimer =
        "Ответ носит информационный характер и не является юридической консультацией. Проверяйте актуальность источников.";

    public static AiAskResponse Map(LegalAnswer answer, AIRequest request, DateTimeOffset createdAt, bool isNvidia = false)
    {
        var promptTokens = request.Messages.Sum(message => EstimateTokens(message.Content));
        var completionTokens = EstimateTokens(answer.Text);

        return new AiAskResponse(
            $"chatcmpl-{(isNvidia ? "nvidia" : "stub")}-{Guid.NewGuid():N}",
            "chat.completion",
            createdAt.ToUnixTimeSeconds(),
            request.Model,
            [new AiChoiceDto(0, new AiResponseMessageDto("assistant", answer.Text), "stop")],
            answer.Citations.Select(citation => new AiSourceDto(
                citation.Id,
                citation.LegalDocumentId,
                citation.LegalDocument.Title.Value,
                citation.Excerpt,
                "наша база",
                citation.LegalDocument.AdoptedAt)).ToArray(),
            Disclaimer,
            DateOnly.FromDateTime(createdAt.UtcDateTime),
            new AiUsageDto(promptTokens, completionTokens, promptTokens + completionTokens));
    }

    // The stub has no tokenizer: these counts are estimates, not provider billing data.
    private static int EstimateTokens(string text) => Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));
}
