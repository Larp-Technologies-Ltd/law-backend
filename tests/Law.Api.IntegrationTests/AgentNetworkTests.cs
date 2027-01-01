using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Law.Api.IntegrationTests;

public sealed class AgentNetworkTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string AgentKey = "synthetic-orchestrator-key-0123456789";
    private const string SiteKey = "synthetic-site-key-0123456789abcdef";
    private const string Issuer = "https://issuer.example";
    private const string Audience = "law-test";
    private readonly SymmetricSecurityKey _key = new(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task Status_IsPublicAndNotLoadedWithoutBridge()
    {
        using var factory = CreateFactory(bridge: false);
        using var client = factory.CreateClient();
        var status = await StatusAsync(client);
        Assert.Equal("Meridian", status.GetProperty("name").GetString());
        Assert.Equal("not-loaded", status.GetProperty("status").GetString());
        Assert.Equal(0, status.GetProperty("agentCount").GetInt32());
        Assert.Equal("orchestrator", status.GetProperty("routerName").GetString());
    }

    [Fact]
    public async Task Heartbeats_TrackDistinctAgentsAndExpireAtBoundary()
    {
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var anonymous = factory.CreateClient();
        using var router = Agent(factory, AgentKey);
        using var site = Agent(factory, SiteKey);
        Assert.Equal("loading", (await StatusAsync(anonymous)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/bridge/heartbeat", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await router.PostAsync("/api/bridge/heartbeat", null)).StatusCode);
        Assert.Equal("loading", (await StatusAsync(anonymous)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await site.PostAsync("/api/bridge/heartbeat", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await site.PostAsync("/api/bridge/heartbeat", null)).StatusCode);
        var ready = await StatusAsync(anonymous);
        Assert.Equal("ready", ready.GetProperty("status").GetString());
        Assert.Equal(1, ready.GetProperty("agentCount").GetInt32());
        clock.Now = clock.Now.AddSeconds(89);
        Assert.Equal("ready", (await StatusAsync(anonymous)).GetProperty("status").GetString());
        clock.Now = clock.Now.AddSeconds(1);
        var expired = await StatusAsync(anonymous);
        Assert.Equal("error", expired.GetProperty("status").GetString());
        Assert.Equal(0, expired.GetProperty("agentCount").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(expired.GetProperty("errorMessage").GetString()));
        Assert.Equal(HttpStatusCode.NoContent, (await router.PostAsync("/api/bridge/heartbeat", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await site.PostAsync("/api/bridge/heartbeat", null)).StatusCode);
        Assert.Equal("ready", (await StatusAsync(anonymous)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Consent_RequiresBothCredentialsAndValidInput()
    {
        using var factory = CreateFactory();
        using var anonymous = factory.CreateClient();
        using var agent = Agent(factory, AgentKey);
        using var owner = User(factory, "owner");
        using var both = Agent(factory, AgentKey, "validation-owner");
        var valid = new { action = "share", description = "test", type = "data_write" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/agents/consents")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/bridge/consents", valid)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.PostAsJsonAsync("/api/bridge/consents", valid)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.PostAsJsonAsync("/api/bridge/consents", valid)).StatusCode);
        foreach (var body in new object[]
        {
            new { action = "", description = "test", type = "data_write" },
            new { action = new string('x', 257), description = "test", type = "data_write" },
            new { action = "share", description = " ", type = "data_write" },
            new { action = "share", description = new string('x', 2001), type = "data_write" },
            new { action = "share", description = "test", type = "unknown" },
            new { action = "share", description = "test", type = "data_write", origin = "https://example.com" },
            new { action = "share", description = "test", type = "external_origin" },
            new { action = "share", description = "test", type = "external_origin", origin = "http://example.com" },
            new { action = "share", description = "test", type = "external_origin", origin = "https://example.com/path" }
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await both.PostAsJsonAsync("/api/bridge/consents", body)).StatusCode);
        using var accepted = await both.PostAsJsonAsync("/api/bridge/consents",
            new { action = new string('x', 256), description = new string('y', 2000), type = "external_origin", origin = "https://example.com" });
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
    }

    [Theory]
    [InlineData("approved")]
    [InlineData("rejected")]
    public async Task Consent_OwnerDecisionAndAgentConsumptionAreIsolated(string decision)
    {
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var owner = User(factory, "owner");
        using var other = User(factory, "other");
        using var creator = Agent(factory, AgentKey, "owner");
        using var agent = Agent(factory, AgentKey);
        using var site = Agent(factory, SiteKey);
        Assert.Empty(await PendingAsync(owner));
        var request = await CreateConsentAsync(creator);
        var id = request.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal("write", request.GetProperty("action").GetString());
        Assert.Equal("Write data", request.GetProperty("description").GetString());
        Assert.Equal("data_write", request.GetProperty("type").GetString());
        Assert.Equal("orchestrator", request.GetProperty("agent").GetString());
        Assert.Equal(clock.Now.AddMinutes(5), request.GetProperty("expiresAt").GetDateTimeOffset());
        Assert.Equal(id, Assert.Single(await PendingAsync(owner)).GetProperty("id").GetGuid());
        Assert.Empty(await PendingAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.PostAsync($"/api/bridge/consents/{id}/consume", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await agent.PostAsync($"/api/bridge/consents/{id}/consume", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision = "maybe" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision })).StatusCode);
        Assert.Empty(await PendingAsync(owner));
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision = decision == "approved" ? "rejected" : "approved" })).StatusCode);
        using var consumed = await agent.PostAsync($"/api/bridge/consents/{id}/consume", null);
        Assert.Equal(HttpStatusCode.OK, consumed.StatusCode);
        var receipt = await consumed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(decision, receipt.GetProperty("decision").GetString());
        Assert.Equal(id, receipt.GetProperty("request").GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, (await agent.PostAsync($"/api/bridge/consents/{id}/consume", null)).StatusCode);
    }

    [Fact]
    public async Task Consent_ExpiresExactlyAtFiveMinutes()
    {
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var owner = User(factory, "owner");
        using var creator = Agent(factory, AgentKey, "owner");
        using var agent = Agent(factory, AgentKey);
        var id = (await CreateConsentAsync(creator)).GetProperty("id").GetGuid();
        clock.Now = clock.Now.AddMinutes(5).AddTicks(-1);
        Assert.Single(await PendingAsync(owner));
        clock.Now = clock.Now.AddTicks(1);
        Assert.Empty(await PendingAsync(owner));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision = "approved" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await agent.PostAsync($"/api/bridge/consents/{id}/consume", null)).StatusCode);
    }

    [Fact]
    public async Task ConcurrentConsume_OnlyOneReceivesReceipt()
    {
        using var factory = CreateFactory();
        using var creator = Agent(factory, AgentKey, "owner");
        using var owner = User(factory, "owner");
        using var agent = Agent(factory, AgentKey);
        var id = (await CreateConsentAsync(creator)).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync($"/api/agents/consents/{id}/decision", new { decision = "approved" })).StatusCode);
        var responses = await Task.WhenAll(Enumerable.Range(0, 12)
            .Select(_ => agent.PostAsync($"http://localhost/api/bridge/consents/{id}/consume", null)));
        try
        {
            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.Equal(11, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
            var receipt = await responses.Single(r => r.StatusCode == HttpStatusCode.OK).Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("approved", receipt.GetProperty("decision").GetString());
            Assert.Equal(id, receipt.GetProperty("request").GetProperty("id").GetGuid());
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    private static async Task<JsonElement> StatusAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/agents/status");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement[]> PendingAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/api/agents/consents");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToArray();
    }

    private static async Task<JsonElement> CreateConsentAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/bridge/consents",
            new { action = " write ", description = " Write data ", type = "data_write" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private HttpClient User(WebApplicationFactory<Program> factory, string subject, string audience = Audience)
    {
        var client = factory.CreateClient();
        var token = new JwtSecurityToken(Issuer, audience, [new Claim("sub", subject)],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(_key, SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    private HttpClient Agent(WebApplicationFactory<Program> factory, string key, string? subject = null)
    {
        var client = subject is null ? factory.CreateClient() : User(factory, subject);
        client.DefaultRequestHeaders.Add("X-Agent-Key", key);
        return client;
    }

    [Fact]
    public void StaleOptionalAgent_DoesNotTurnPendingRouterIntoAnError()
    {
        var clock = new TestClock();
        var network = new Law.Application.Bridge.AgentNetwork(clock);
        network.Heartbeat("tech", default);
        clock.Now = clock.Now.AddSeconds(91);
        network.Heartbeat("law", default);
        var status = network.Status(default);
        Assert.False(status.RouterAlive);
        Assert.False(status.Stale);
        Assert.Equal(1, status.AgentCount);
    }

    [Fact]
    public async Task ConsentAudience_IsLimitedToConsents_AndDecisionSurvivesRestart()
    {
        const string shared = "meridian-consents";
        Guid id;
        using (var first = CreateFactory(consentAudience: shared))
        using (var creator = User(first, "cross-site", shared))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await creator.GetAsync("/api/chats")).StatusCode);
            creator.DefaultRequestHeaders.Add("X-Agent-Key", SiteKey);
            id = (await CreateConsentAsync(creator)).GetProperty("id").GetGuid();
        }

        using var second = CreateFactory(consentAudience: shared);
        using var third = CreateFactory(consentAudience: shared);
        using var tech = User(second, "cross-site", shared);
        using var law = User(third, "cross-site");
        Assert.Equal(id, Assert.Single(await PendingAsync(tech)).GetProperty("id").GetGuid());
        Assert.Equal(id, Assert.Single(await PendingAsync(law)).GetProperty("id").GetGuid());
        var route = $"/api/agents/consents/{id}/decision";
        var decisions = await Task.WhenAll(tech.PostAsJsonAsync(route, new { decision = "approved" }),
            law.PostAsJsonAsync(route, new { decision = "rejected" }));
        Assert.Single(decisions, r => r.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(decisions, r => r.StatusCode == HttpStatusCode.Conflict);
        using var a = Agent(second, SiteKey);
        using var b = Agent(third, SiteKey);
        var consume = $"/api/bridge/consents/{id}/consume";
        var receipts = await Task.WhenAll(a.PostAsync(consume, null), b.PostAsync(consume, null));
        var winner = Assert.Single(receipts, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(receipts, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(decisions[0].IsSuccessStatusCode ? "approved" : "rejected",
            (await winner.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("decision").GetString());
        foreach (var response in decisions.Concat(receipts)) response.Dispose();
    }

    [Theory]
    [InlineData("", "meridian-consents")]
    [InlineData("meridian-consents", "tech-api")]
    [InlineData("meridian-consents", "hygiene-api")]
    [InlineData("meridian-consents", "meridian-consents/")]
    public async Task ConsentAudience_RejectsUnconfiguredToken(string configured, string token)
    {
        using var factory = CreateFactory(consentAudience: configured);
        using var client = User(factory, "denied", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/agents/consents")).StatusCode);
        client.DefaultRequestHeaders.Add("X-Agent-Key", SiteKey);
        var create = await client.PostAsJsonAsync("/api/bridge/consents",
            new { action = "save", description = "draft", type = "data_write" });
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private WebApplicationFactory<Program> CreateFactory(bool bridge = true, TimeProvider? clock = null,
        string consentAudience = "")
    {
        using var scope = fixture.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.UseSetting("Database:AutoMigrate", "false");
            builder.UseSetting("AI:Provider", "stub");
            builder.UseSetting("AI:AccessKey", "test-only-key-with-at-least-32-characters");
            builder.UseSetting("Bridge:Enabled", bridge.ToString());
            builder.UseSetting("Bridge:ConsentAudience", consentAudience);
            builder.UseSetting("Bridge:RetentionHours", "1");
            builder.UseSetting("Bridge:Agents:orchestrator:Key", AgentKey);
            builder.UseSetting("Bridge:Agents:orchestrator:Targets", "site");
            builder.UseSetting("Bridge:Agents:site:Key", SiteKey);
            builder.UseSetting("Bridge:Agents:site:Targets", "orchestrator");
            builder.UseSetting("Chats:Enabled", "true");
            builder.UseSetting("Chats:RetentionDays", "7");
            builder.UseSetting("Chats:Authority", Issuer);
            builder.UseSetting("Chats:Audience", Audience);
            if (clock is not null)
                builder.ConfigureServices(services => services.AddSingleton(clock));
            builder.ConfigureServices(services => services.PostConfigureAll<JwtBearerOptions>(options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(_key);
                options.Configuration = configuration;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            }));
        });
    }
}
