using System.Net;
using System.Net.Http.Json;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Law.Api.IntegrationTests;

public sealed class AiAccessTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    [Fact]
    public async Task AiRequiresKey_WhileDocumentsRemainPublic()
    {
        using var scope = fixture.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.UseSetting("Database:AutoMigrate", "false");
            builder.UseSetting("AI:Provider", "stub");
            builder.UseSetting("AI:AccessKey", "test-only-key-with-at-least-32-characters");
        });
        using var client = factory.CreateClient();
        var request = new { messages = new[] { new { role = "user", content = "nonexistentword" } } };

        for (var i = 0; i < 11; i++)
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.PostAsJsonAsync("/api/ai/ask", request)).StatusCode);
        client.DefaultRequestHeaders.Add("X-API-Key", "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/ai/ask", request)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-API-Key");
        client.DefaultRequestHeaders.Add("X-API-Key", "test-only-key-with-at-least-32-characters");
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync("/api/ai/ask", request)).StatusCode);
        client.DefaultRequestHeaders.Remove("X-API-Key");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/documents")).StatusCode);
    }
}
