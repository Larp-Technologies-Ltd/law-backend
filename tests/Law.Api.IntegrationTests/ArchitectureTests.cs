using Law.Api.Controllers;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Infrastructure.Persistence;

namespace Law.Api.IntegrationTests;

public sealed class ArchitectureTests
{
    [Fact]
    public void InnerLayers_DoNotDependOnTransportOrPersistence()
    {
        var domainReferences = typeof(LegalDocument).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(domainReferences, reference =>
            reference.Name!.StartsWith("Law.") ||
            reference.Name.StartsWith("Microsoft.EntityFrameworkCore") ||
            reference.Name.StartsWith("Microsoft.AspNetCore"));

        var applicationReferences = typeof(DocumentService).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(applicationReferences, reference =>
            reference.Name is "Law.Api" or "Law.Infrastructure" ||
            reference.Name!.StartsWith("Microsoft.EntityFrameworkCore") ||
            reference.Name.StartsWith("Microsoft.AspNetCore"));

        Assert.DoesNotContain(typeof(AppDbContext).Assembly.GetReferencedAssemblies(),
            reference => reference.Name == "Law.Api");
    }

    [Fact]
    public void Controllers_DoNotAccessInfrastructure()
    {
        var infrastructure = typeof(AppDbContext).Assembly;
        var controllers = typeof(DocumentsController).Assembly.GetTypes()
            .Where(type => type.Namespace == typeof(DocumentsController).Namespace);

        foreach (var controller in controllers)
        {
            Assert.DoesNotContain(controller.GetConstructors().SelectMany(constructor => constructor.GetParameters()),
                parameter => parameter.ParameterType.Assembly == infrastructure);
        }
    }
}
