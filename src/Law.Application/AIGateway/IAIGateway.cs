using Law.Domain.ValueObjects;

namespace Law.Application.AIGateway;

public sealed record AIMessage(string Role, string Content);

public sealed record AIRequest(
    IReadOnlyList<AIMessage> Messages,
    string? CountryCode = null,
    Guid? TopicId = null,
    string? Model = null);

public interface IAIGateway
{
    Task<LegalAnswer?> AskAsync(AIRequest request, CancellationToken cancellationToken = default);
}
