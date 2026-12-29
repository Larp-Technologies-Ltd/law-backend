using Law.Application.Library;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class DocumentRepository : IDocumentRepository
{
    private readonly AppDbContext _context;

    public DocumentRepository(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<(IReadOnlyList<LegalDocument> Items, int Total)> GetPagedAsync(
        string? countryCode,
        Guid? topicId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _context.LegalDocuments.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var code = CountryCode.Create(countryCode);
            query = query.Where(document => document.Country.Code == code);
        }

        if (topicId.HasValue)
            query = query.Where(document => document.TopicId == topicId.Value);

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .Include(document => document.Country)
            .Include(document => document.Topic)
            .OrderByDescending(document => document.CreatedAtUtc)
            .ThenBy(document => document.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<LegalDocument?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return _context.LegalDocuments
            .AsNoTracking()
            .Include(document => document.Country)
            .Include(document => document.Topic)
            .Include(document => document.LawSources)
            .FirstOrDefaultAsync(document => document.Id == id, cancellationToken);
    }
}
