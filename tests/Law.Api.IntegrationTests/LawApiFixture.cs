using System.Collections.Concurrent;
using System.Data.Common;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Law.Api.IntegrationTests;

public sealed class LawApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("law_tests")
        .WithUsername("law")
        .WithPassword("law")
        .Build();

    private WebApplicationFactory<Program> _factory = null!;

    public HttpClient Client { get; private set; } = null!;

    public IServiceProvider Services => _factory.Services;

    internal WebApplicationFactory<Program> WithWebHostBuilder(Action<IWebHostBuilder> configure) =>
        _factory.WithWebHostBuilder(configure);

    public ConcurrentQueue<string> SqlStatements { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var connectionString = _postgres.GetConnectionString();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            builder.ConfigureServices(services =>
            {
                var descriptorsToRemove = services
                    .Where(descriptor =>
                        descriptor.ServiceType == typeof(DbContextOptions<AppDbContext>)
                        || descriptor.ServiceType == typeof(AppDbContext)
                        || descriptor.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration`1") == true)
                    .ToList();

                foreach (var descriptor in descriptorsToRemove)
                    services.Remove(descriptor);

                services.AddDbContext<AppDbContext>(options => options
                    .UseNpgsql(connectionString)
                    .AddInterceptors(new QueryRecorder(SqlStatements)));
            });
        });

        Client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
            await _factory.DisposeAsync();

        await _postgres.DisposeAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DO $$
            BEGIN
                IF to_regclass('"AgentBriefs"') IS NOT NULL THEN
                    TRUNCATE TABLE "AgentBriefs";
                END IF;
            END $$;
            TRUNCATE TABLE
                "SourceCitations",
                "LegalDocumentLawSources",
                "LegalDocuments",
                "LawSources",
                "Topics",
                "Countries",
                "GlossaryTerms"
            CASCADE;
            """);
        SqlStatements.Clear();
    }

    public async Task SeedAsync(Func<AppDbContext, Task> seedAction)
    {
        using var scope = _factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await seedAction(dbContext);
        await dbContext.SaveChangesAsync();
    }

    private sealed class QueryRecorder(ConcurrentQueue<string> statements) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            statements.Enqueue(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
