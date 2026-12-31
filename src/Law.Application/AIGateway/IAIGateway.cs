using Law.Application.Library;
using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

public enum AIGatewayProvider
{
    Stub,
    Nvidia,
    Library
}

public sealed record AITokenUsage(int PromptTokens, int CompletionTokens, int TotalTokens);

public sealed record AIGatewayResult(
    LegalAnswer? Answer,
    AIGatewayProvider Provider,
    AITokenUsage? ReportedUsage = null,
    IReadOnlyList<GroundedClaim>? Claims = null)
{
    public IReadOnlyList<RelatedArticle> RelatedArticles { get; init; } = [];
}

/// <summary>Answer generation only. Source selection belongs to the application use case.</summary>
public interface IAIGateway
{
    Task<AIGatewayResult> GenerateAsync(
        AIRequest request,
        IReadOnlyList<RetrievedSource> sources,
        CancellationToken cancellationToken = default);
}
