using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Infrastructure.AI;
using Law.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, string aiProvider = "stub", string? nvidiaApiKey = null)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new ArgumentException("Строка подключения к базе данных не может быть пустой.", nameof(connectionString));

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IDocumentReader, DocumentReader>();
        services.AddScoped<ICatalogReader, CatalogReader>();
        services.AddScoped<IGlossaryReader, GlossaryReader>();
        services.AddScoped<IArticleReader, ArticleReader>();
        services.AddScoped<IArticleSearch, ArticleReader>();
        if (string.Equals(aiProvider, "stub", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IAIGateway, StubAIGateway>();
        }
        else if (string.Equals(aiProvider, "nvidia", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(nvidiaApiKey))
                throw new InvalidOperationException("Для NVIDIA необходимо настроить AI:Nvidia:ApiKey.");

            services.AddSingleton(new HttpClient
            {
                BaseAddress = new Uri("https://integrate.api.nvidia.com/v1/"),
                Timeout = TimeSpan.FromSeconds(120)
            });
            services.AddScoped<IAIGateway>(provider =>
                new NvidiaAIGateway(provider.GetRequiredService<HttpClient>(), nvidiaApiKey));
        }
        else
        {
            throw new InvalidOperationException($"Неизвестный AI-провайдер: {aiProvider}.");
        }

        return services;
    }
}
