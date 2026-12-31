using Law.Application.Library;
using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

public sealed record AIGatewayResult(
    LegalAnswer? Answer,
    AIGatewayProvider Provider,
    AITokenUsage? ReportedUsage = null,
    IReadOnlyList<GroundedClaim>? Claims = null)
{
    public IReadOnlyList<RelatedArticle> RelatedArticles { get; init; } = [];
    public IReadOnlyList<WebReference> ExternalSources { get; init; } = [];
}
