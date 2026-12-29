using Law.Application.Library;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IDocumentService, DocumentService>();

        return services;
    }
}
