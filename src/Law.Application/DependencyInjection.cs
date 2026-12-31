using Law.Application.AIGateway;
using Law.Application.Library;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<DocumentService>();
        services.AddScoped<CatalogService>();
        services.AddScoped<GlossaryService>();
        services.AddScoped<ArticleService>();
        services.AddScoped<ArticleEvidenceService>();
        services.AddScoped<AIService>();

        return services;
    }
}
