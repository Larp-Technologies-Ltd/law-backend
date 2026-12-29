using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

/// <summary>Answer generation only. Source selection belongs to the application use case.</summary>
public interface IAIGateway
{
    Task<LegalAnswer> GenerateAsync(
        AIRequest request,
        IReadOnlyList<LegalDocument> documents,
        CancellationToken cancellationToken = default);
}
