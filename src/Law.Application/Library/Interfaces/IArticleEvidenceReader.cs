namespace Law.Application.Library;

public interface IArticleEvidenceReader
{
    Task<IReadOnlyDictionary<Guid, string>> GetVerifiedContentsAsync(
        Guid[] documentIds, CancellationToken cancellationToken);
}
