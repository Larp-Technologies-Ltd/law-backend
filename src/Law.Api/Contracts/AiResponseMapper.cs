using Law.Application.AIGateway;
using Law.Domain.Entities;

namespace Law.Api.Contracts;

internal static class AiResponseMapper
{
    public static string NoDocuments(string? language) => language switch
    {
        "uk" => "У базі не знайдено документів, що відповідають запиту й фільтрам.",
        "en" => "No documents in the library matched the question and filters.",
        _ => "В базе не найдено документов, подходящих под запрос и фильтры."
    };

    public static AiAskResponse Map(AIGatewayResult result, AIRequest request, DateTimeOffset createdAt)
    {
        var answer = result.Answer;
        var language = request.InterfaceLanguage ?? "en";
        var answerText = answer?.Text ?? (language switch
        {
            "uk" => "У знайдених джерелах недостатньо відомостей для відповіді.",
            "en" => "The sources found do not provide enough information to answer.",
            _ => "Недостаточно сведений в найденных источниках для ответа."
        });
        if (answer is null && result.RelatedArticles.FirstOrDefault() is { } article)
        {
            var heading = language switch
            {
                "uk" => "Редакційне пояснення",
                "en" => "Editorial guidance",
                _ => "Редакционное пояснение"
            };
            answerText += $"\n\n{heading}: {article.Title}\n\n{article.Excerpt}";
        }
        if (result.ExternalSources.Count != 0)
            answerText = language.Pick(
                "No supporting library sources. Review the external links before relying on them.",
                "У бібліотеці бракує підтверджень. Перевірте зовнішні посилання.",
                "В библиотеке недостаточно подтверждений. Проверьте внешние ссылки.");
        var disclaimer = language switch
        {
            "uk" => "Відповідь має інформаційний характер і не є юридичною консультацією. Перевіряйте актуальність джерел.",
            "en" => "This response is informational and is not legal advice. Check whether the sources are current.",
            _ => "Ответ носит информационный характер и не является юридической консультацией. Проверяйте актуальность источников."
        };
        var provider = result.Provider.ToString().ToLowerInvariant();

        return new AiAskResponse(
            $"chatcmpl-{provider}-{Guid.NewGuid():N}",
            "chat.completion",
            createdAt.ToUnixTimeSeconds(),
            result.Provider is AIGatewayProvider.Library or AIGatewayProvider.Web ? provider : request.Model,
            [new AiChoiceDto(0, new AiResponseMessageDto("assistant", answerText), "stop")],
            (answer?.Citations ?? []).Select(citation => new AiSourceDto(
                citation.Id,
                citation.LegalDocumentId,
                citation.LegalDocument.Title.Value,
                citation.Excerpt,
                "наша база",
                citation.LegalDocument.AdoptedAt,
                DocumentDescriptions.Localize(citation.LegalDocument.Description, language),
                citation.LegalDocument.LawSources.Select(source => source.Url)
                    .Distinct(StringComparer.Ordinal).OrderBy(url => url, StringComparer.Ordinal).ToArray())
                {
                    VerifiedSnapshot = VerifiedPublication.Matches(citation.LegalDocument),
                    SourceLabel = language.Pick("Our library", "Наша бібліотека", "Наша библиотека"),
                    PublicationUrl = citation.LegalDocument.PublicationUrl,
                    TextRange = citation.ExcerptStart is int start
                        ? new AiTextRangeDto(start, citation.Excerpt.Length)
                        : null
                }).ToArray(),
            disclaimer,
            DateOnly.FromDateTime(createdAt.UtcDateTime),
            MapUsage(result, request),
            result.Claims?.Select(claim =>
                new AiClaimDto(claim.Text, claim.Citations.Select(citation => citation.Id).ToArray())).ToArray()
                ?? []) { RelatedArticles = result.RelatedArticles, ExternalSources = result.ExternalSources };
    }

    private static AiUsageDto MapUsage(AIGatewayResult result, AIRequest request)
    {
        if (result.ReportedUsage is { } usage)
            return new AiUsageDto(usage.PromptTokens, usage.CompletionTokens, usage.TotalTokens, "provider");

        if (result.Provider != AIGatewayProvider.Stub)
            return new AiUsageDto(null, null, null, "unavailable");

        var promptTokens = request.Messages.Sum(message => EstimateTokens(message.Content));
        var completionTokens = EstimateTokens(result.Answer?.Text ?? "");
        return new AiUsageDto(promptTokens, completionTokens, promptTokens + completionTokens, "estimated");
    }

    // The stub has no tokenizer: these counts are estimates, not provider billing data.
    private static int EstimateTokens(string text) => Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));
}
