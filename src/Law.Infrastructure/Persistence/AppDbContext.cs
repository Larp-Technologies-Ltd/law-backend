using Law.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Law.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options) { }

    public DbSet<Country> Countries => Set<Country>();

    public DbSet<Topic> Topics => Set<Topic>();

    public DbSet<GlossaryTerm> GlossaryTerms => Set<GlossaryTerm>();

    public DbSet<Article> Articles => Set<Article>();

    public DbSet<LegalDocument> LegalDocuments => Set<LegalDocument>();

    public DbSet<LawSource> LawSources => Set<LawSource>();

    public DbSet<SourceCitation> SourceCitations => Set<SourceCitation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
