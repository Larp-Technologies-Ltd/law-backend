using Law.Application.Library;
using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class ArticleEvidenceReader(AppDbContext context) : IArticleEvidenceReader
{
    public async Task<IReadOnlyDictionary<Guid, string>> GetVerifiedContentsAsync(
        Guid[] documentIds, CancellationToken cancellationToken)
    {
        var documents = await context.LegalDocuments.AsNoTracking()
            .Where(document => documentIds.Contains(document.Id))
            .ToArrayAsync(cancellationToken);

        var contents = new Dictionary<Guid, string>();
        foreach (var document in documents)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (VerifiedPublication.Matches(document))
                contents.Add(document.Id, document.Content!);
        }
        return contents;
    }
}
