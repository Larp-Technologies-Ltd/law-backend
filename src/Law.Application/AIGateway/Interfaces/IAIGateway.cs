using Law.Application.Library;
using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

/// <summary>Answer generation only. Source selection belongs to the application use case.</summary>
public interface IAIGateway
{
    Task<AIGatewayResult> GenerateAsync(
        AIRequest request,
        IReadOnlyList<RetrievedSource> sources,
        CancellationToken cancellationToken = default);
}
