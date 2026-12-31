using System.Text.Json.Serialization;
using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Application.Validation;

namespace Law.Api.Contracts;

public sealed record AiChatMessageDto(string Role, string Content);

public sealed record AiAskRequest(
    string? Model,
    IReadOnlyList<AiChatMessageDto?>? Messages,
    string? Country = null,
    Guid? Topic = null)
{
    public string? InterfaceLanguage { get; init; }
    public string? WebSearchQuery { get; init; }

    public ValidationFailure? TryToApplicationRequest(string? defaultModel, string language, out AIRequest? request) =>
        AIRequest.TryCreate(
            Messages?.Select(message => message is null ? null : new AIMessage(message.Role, message.Content)).ToArray(),
            Country,
            Topic,
            string.IsNullOrWhiteSpace(Model) ? defaultModel : Model,
            InterfaceLanguage ?? language,
            out request);
}

public sealed record AiAskResponse(
    string Id,
    string Object,
    long Created,
    string Model,
    IReadOnlyList<AiChoiceDto> Choices,
    IReadOnlyList<AiSourceDto> Sources,
    string Disclaimer,
    DateOnly Date,
    AiUsageDto Usage,
    IReadOnlyList<AiClaimDto> Claims)
{
    public IReadOnlyList<RelatedArticle> RelatedArticles { get; init; } = [];
    public IReadOnlyList<WebReference> ExternalSources { get; init; } = [];
}

public sealed record AiClaimDto(string Text, IReadOnlyList<Guid> CitationIds);

public sealed record AiChoiceDto(
    int Index,
    AiResponseMessageDto Message,
    [property: JsonPropertyName("finish_reason")] string FinishReason);

public sealed record AiUsageDto(int? PromptTokens, int? CompletionTokens, int? TotalTokens, string Source);

public sealed record AiResponseMessageDto(string Role, string Content);

public sealed record AiSourceDto(
    Guid CitationId,
    Guid DocumentId,
    string DocumentTitle,
    string Excerpt,
    string SourceType,
    DateOnly? Date,
    string? DocumentDescription,
    IReadOnlyList<string> SourceUrls)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AiTextRangeDto? TextRange { get; init; }
    public bool VerifiedSnapshot { get; init; }
    public string SourceLabel { get; init; } = "Our library";
    public string? PublicationUrl { get; init; }
}

public sealed record AiTextRangeDto(int Start, int Length);
