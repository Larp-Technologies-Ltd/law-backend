using Law.Application.AIGateway;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.AI;

public sealed class StubAIGateway : IAIGateway
{
    private const int MaxSources = 5;
    private const int MaxExcerptLength = 2048;

    private readonly AppDbContext _context;

    public StubAIGateway(AppDbContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<LegalAnswer?> AskAsync(AIRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        var query = _context.LegalDocuments
            .AsNoTracking()
            .Include(document => document.Country)
            .Include(document => document.Topic)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.CountryCode))
        {
            var code = CountryCode.Create(request.CountryCode);
            query = query.Where(document => document.Country.Code == code);
        }

        if (request.TopicId.HasValue)
            query = query.Where(document => document.TopicId == request.TopicId.Value);

        var documents = await query
            .OrderByDescending(document => document.CreatedAtUtc)
            .ThenBy(document => document.Id)
            .Take(MaxSources)
            .ToListAsync(cancellationToken);

        if (documents.Count == 0)
            return null;

        var citations = documents
            .Select(document =>
            {
                var excerpt = document.Content ?? document.Description ?? document.Title.Value;
                var normalizedExcerpt = excerpt.Trim();

                if (normalizedExcerpt.Length > MaxExcerptLength)
                    normalizedExcerpt = normalizedExcerpt[..MaxExcerptLength];

                return SourceCitation.Create(normalizedExcerpt, document);
            })
            .ToArray();

        var titles = string.Join("; ", documents.Select(document => document.Title.Value));
        var answerText = $"Заглушка AIGateway: найдены релевантные документы в нашей базе: {titles}.";

        return LegalAnswer.Create(answerText, citations);
    }
}
