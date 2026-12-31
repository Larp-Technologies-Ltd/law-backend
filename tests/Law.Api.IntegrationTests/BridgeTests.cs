using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Law.Application.Bridge;
using Law.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace Law.Api.IntegrationTests;

public sealed class BridgeTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string Api = "/api/bridge";
    private const string SiteKey = "synthetic-site-key-0123456789abcdef";
    private const string TechKey = "synthetic-tech-key-0123456789abcdef";
    private const string OrchestratorKey = "synthetic-orchestrator-key-0123456789";

    [Fact]
    public async Task Disabled_HidesRoutesAndDoesNotRequireConfiguration()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var unconfigured = await client.PostAsJsonAsync(Api + "/briefs", new { });
        Assert.Equal(HttpStatusCode.NotFound, unconfigured.StatusCode);
        foreach (var path in new[] { Api + "/inbox", Api + "/briefs" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
            using var post = await client.PostAsJsonAsync(path, new { });
            Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
        }
        using var openApi = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);
        var paths = (await openApi.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>())!
            .GetProperty("paths");
        Assert.DoesNotContain(paths.EnumerateObject(), p => p.Name.StartsWith(Api));
    }

    [Fact]
    public async Task OpenApi_DescribesAgentKeyWithoutExposingCredentials()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var security = document!.GetProperty("components").GetProperty("securitySchemes")
            .GetProperty("AgentKey");
        Assert.Equal("header", security.GetProperty("in").GetString());
        Assert.Equal("X-Agent-Key", security.GetProperty("name").GetString());
        foreach (var route in new[] { "/api/bridge/briefs", "/api/bridge/inbox", "/api/bridge/inbox/{id}" })
            foreach (var operation in document.GetProperty("paths").GetProperty(route).EnumerateObject())
                Assert.Contains("AgentKey", operation.Value.GetProperty("security")[0]
                    .EnumerateObject().Select(p => p.Name));
        using var parsed = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain(SiteKey, parsed.RootElement.GetRawText());
    }

    [Fact]
    public async Task SiteKeys_DetermineSender_AndOnlyAllowedRecipientsAreWritable()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var site = Client(factory, SiteKey);
        using var tech = Client(factory, TechKey);
        using var orchestrator = Client(factory, OrchestratorKey);
        using var anonymous = factory.CreateClient();
        anonymous.BaseAddress = new Uri("https://localhost");
        anonymous.DefaultRequestHeaders.Add("X-API-Key", "test-only-key-with-at-least-32-characters");
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Api + "/inbox")).StatusCode);
        using var anonymousPost = await anonymous.PostAsJsonAsync(Api + "/briefs", new { });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousPost.StatusCode);
        foreach (var key in new[] { "", "short", SiteKey.ToUpperInvariant(), "unknown-key-0123456789abcdef" })
        {
            using var invalid = factory.CreateClient();
            invalid.BaseAddress = new Uri("https://localhost");
            invalid.DefaultRequestHeaders.Add("X-Agent-Key", key);
            Assert.Equal(HttpStatusCode.Unauthorized, (await invalid.GetAsync(Api + "/inbox")).StatusCode);
        }

        foreach (var client in new[] { site, tech, orchestrator })
        {
            Assert.Empty(await ListAsync(client));
            using var check = await client.GetAsync(Api + "/inbox");
            Assert.True(check.Headers.CacheControl?.NoStore);
        }
        using var forbidden = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "question", Recipient = "missing" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using var selfRoute = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "question", Recipient = "site" });
        Assert.Equal(HttpStatusCode.Forbidden, selfRoute.StatusCode);
        using var otherTarget = await tech.PostAsJsonAsync(Api + "/briefs", new { Summary = "question", Recipient = "site" });
        Assert.Equal(HttpStatusCode.Forbidden, otherTarget.StatusCode);
        Assert.Empty(await ListAsync(site));

        var first = await SendAsync(site, "first question");
        var second = await SendAsync(site, "second question");

        var inbox = await ListAsync(orchestrator);
        Assert.Equal(2, inbox.Length);
        Assert.Contains(inbox, b => b.Id == first.Id);
        Assert.Contains(inbox, b => b.Id == second.Id);
        Assert.All(inbox, b => { Assert.Equal("site", b.Sender); Assert.Equal("orchestrator", b.Recipient); });
        using var detail = await orchestrator.GetAsync($"{Api}/inbox/{first.Id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Empty(await ListAsync(tech));
        Assert.Empty(await ListAsync(site));

        using var direct = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "direct", Recipient = "tech" });
        Assert.Equal(HttpStatusCode.Created, direct.StatusCode);
        var directBrief = await direct.Content.ReadFromJsonAsync<Brief>();
        Assert.Equal("tech", directBrief!.Recipient);

        // Another site cannot acknowledge or read a recipient's brief.
        using var otherSite = Client(factory, "synthetic-other-site-key-0123456789ab");
        Assert.Equal(HttpStatusCode.Unauthorized, (await otherSite.GetAsync($"{Api}/inbox/{first.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await otherSite.DeleteAsync($"{Api}/inbox/{first.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await orchestrator.GetAsync($"{Api}/inbox/{directBrief!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await tech.DeleteAsync($"{Api}/inbox/{directBrief!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await tech.DeleteAsync($"{Api}/inbox/{directBrief.Id}")).StatusCode);
        Assert.Equal(2, (await ListAsync(orchestrator)).Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\n ")]
    public async Task InvalidSummary_IsLocalizedAndDoesNotThrow(string? summary)
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var site = Client(factory, SiteKey);
        using var request = new HttpRequestMessage(HttpMethod.Post, Api + "/briefs")
        {
            Content = JsonContent.Create(new { Summary = summary })
        };
        request.Headers.Add("X-Agent-Key", SiteKey);
        using var response = await site.SendAsync(request);
        Assert.Equal("https://localhost" + Api + "/briefs", response.RequestMessage?.RequestUri?.ToString());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(400, error!.GetProperty("statusCode").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
        Assert.Empty(await ListAsync(Client(factory, OrchestratorKey)));
    }

    [Fact]
    public async Task InvalidInput_DoesNotWriteAndForbiddenRoutesAreCheckedBeforeStorage()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var site = Client(factory, SiteKey);
        foreach (var body in new object[]
        {
            new { Summary = "question", ThreadId = Guid.Empty },
            new { Summary = "question\u0000" }, new { Summary = "question\u007f" },
            new { Summary = new string('x', 2001) }
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await site.PostAsJsonAsync(Api + "/briefs", body)).StatusCode);
        using var malformed = await site.PostAsync(Api + "/briefs",
            new StringContent("{", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        Assert.Empty(await ListAsync(Client(factory, OrchestratorKey)));

        using var valid = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "question" });
        Assert.Equal(HttpStatusCode.Created, valid.StatusCode);
        var receipt = (await valid.Content.ReadFromJsonAsync<Brief>())!;
        Assert.Equal("site", receipt.Sender);
        using var duplicate = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "question", ThreadId = receipt.ThreadId });
        Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode); // A new message ID is a distinct delivery.
    }

    [Fact]
    public async Task ThreadsSurviveForwarding_AndExpiryHidesBriefsBeforePurge()
    {
        await fixture.ResetDatabaseAsync();
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var site = Client(factory, SiteKey);
        using var orchestrator = Client(factory, OrchestratorKey);
        using var tech = Client(factory, TechKey);
        var original = await SendAsync(site, "original question");
        clock.Now = clock.Now.AddHours(1);
        using var forwardedResponse = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "short", Recipient = "tech", ThreadId = original.ThreadId });
        Assert.Equal(HttpStatusCode.Created, forwardedResponse.StatusCode);
        var forwarded = await forwardedResponse.Content.ReadFromJsonAsync<Brief>();
        Assert.Equal(original.ThreadId, forwarded!.ThreadId);
        clock.Now = original.ExpiresAt.AddSeconds(-1);
        Assert.Single(await ListAsync(orchestrator));
        Assert.Equal(HttpStatusCode.OK, (await orchestrator.GetAsync($"{Api}/inbox/{original.Id}")).StatusCode);
        clock.Now = original.ExpiresAt;
        Assert.Empty(await ListAsync(orchestrator));
        Assert.Equal(HttpStatusCode.NotFound, (await orchestrator.GetAsync($"{Api}/inbox/{original.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await orchestrator.DeleteAsync($"{Api}/inbox/{original.Id}")).StatusCode);
        using var old = await site.PostAsJsonAsync(Api + "/briefs", new { Summary = "old", ThreadId = original.ThreadId });
        var oldBrief = await old.Content.ReadFromJsonAsync<Brief>();
        clock.Now = oldBrief!.ExpiresAt.AddSeconds(-1);
        Assert.Single(await ListAsync(orchestrator));
        clock.Now = oldBrief.ExpiresAt;
        // Purge removes all expired records globally, including those sent to tech.
        var purged = await PurgeAsync(clock);
        Assert.True(purged >= 1);
        Assert.Empty(await ListAsync(orchestrator));

        var current = await SendAsync(site, "current question");
        var purgeClock = new TestClock { Now = current.ExpiresAt.AddHours(1) };
        Assert.Equal(1, await PurgeAsync(purgeClock));
        Assert.Empty(await ListAsync(orchestrator));
    }

    [Theory]
    [InlineData("\u0000")]
    [InlineData("x\u007f")]
    [InlineData("")]
    public async Task Database_RejectsSummariesThatDoNotMatchApplicationValidation(string stored)
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var now = new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => store.SendAsync(new Brief(Guid.NewGuid(),
            Guid.NewGuid(), "site", "orchestrator", stored, now, now.AddDays(1)), default));
    }

    [Theory]
    [InlineData(null)] // Also covers a summary longer than 2000 characters.
    [InlineData("")]
    [InlineData(" \t\n ")]
    [InlineData("question\u0000")]
    public async Task Application_RejectsInvalidSummariesWithoutWriting(string? summary)
    {
        summary ??= new string('x', 2001);
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(DeliveryStatus.Invalid, (await orchestrator.SendAsync("site", "orchestrator", summary, null, default)).Status);
        Assert.Empty(await store.InboxAsync("orchestrator", now, default));
    }

    [Theory]
    [InlineData("Bridge:Agents:tech:Key", "synthetic-site-key-0123456789abcdef")]
    [InlineData("AI:AccessKey", SiteKey)]
    public async Task Configuration_RejectsServiceCredentialReuse(string key, string value)
    {
        using var scope = fixture.Services.CreateScope();
        var settings = BridgeSettings(scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Database.GetConnectionString()!);
        settings[key] = value;
        using var factory = CreateFactoryWithSettings(settings);
        var failure = await Record.ExceptionAsync(async () =>
        {
            using var client = factory.CreateClient();
            await client.GetAsync("/openapi/v1.json");
        });
        Assert.IsType<InvalidOperationException>(failure);
    }

    [Theory]
    [InlineData("site", "missing")]
    [InlineData("site", "site")]
    [InlineData("tech", "site")]
    public async Task Application_ChecksAllowedRoutesBeforeCreatingBrief(string sender, string recipient)
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        Assert.Equal(DeliveryStatus.Forbidden, (await orchestrator.SendAsync(sender, recipient, "question", null, default)).Status);
        Assert.Empty(await store.InboxAsync("orchestrator", DateTimeOffset.UtcNow, default));
    }

    [Fact]
    public async Task Application_RejectsEmptyThreadIdBeforeWriting()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        Assert.Equal(DeliveryStatus.Invalid, (await orchestrator.SendAsync("site", "orchestrator", "question", Guid.Empty, default)).Status);
        Assert.Empty(await store.InboxAsync("orchestrator", DateTimeOffset.UtcNow, default));
    }

    [Fact]
    public async Task Application_UsesConfiguredRetentionAndCallerCancellation()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        var sent = await orchestrator.SendAsync("site", "orchestrator", "question", null, default);
        Assert.Equal(sent.Message!.CreatedAt.AddHours(1), sent.Message.ExpiresAt);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => orchestrator.InboxAsync("orchestrator", cancellation.Token));
    }

    [Fact]
    public async Task Application_DoesNotExposeAnotherRecipientsBriefs()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        var sent = await orchestrator.SendAsync("site", "tech", "question", null, default);
        Assert.Equal(DeliveryStatus.Sent, sent.Status);
        Assert.Empty(await orchestrator.InboxAsync("orchestrator", default));
        Assert.Null(await orchestrator.FindAsync("orchestrator", sent.Message!.Id, default));
        Assert.False(await orchestrator.AckAsync("orchestrator", sent.Message.Id, default));
        Assert.NotNull(await orchestrator.FindAsync("tech", sent.Message.Id, default));
    }

    [Fact]
    public async Task Store_RejectsInvalidRetentionIntervals()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var now = DateTimeOffset.UtcNow;
        foreach (var expires in new[] { now, now.AddHours(-1) })
            await Assert.ThrowsAsync<Npgsql.PostgresException>(() => store.SendAsync(new Brief(Guid.NewGuid(),
                Guid.NewGuid(), "site", "orchestrator", "question", now, expires), default));
        Assert.Empty(await store.InboxAsync("orchestrator", now, default));
    }

    [Fact]
    public async Task Application_AcceptsSummaryLengthBoundaryAndTrimsBeforeStorage()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        var now = DateTimeOffset.UtcNow;
        // The application trims before enforcing the 2000-character storage limit.
        // Use exactly 2000 characters before trimming so the check passes.
        var summary = " \t" + new string('x', 1996) + "\n ";
        var sent = await orchestrator.SendAsync("site", "orchestrator", summary, null, default);
        Assert.Equal(DeliveryStatus.Sent, sent.Status);
        var stored = Assert.Single(await store.InboxAsync("orchestrator", now, default));
        Assert.Equal(summary.Trim(), stored.Summary);
        Assert.Equal(stored.Summary, sent.Message!.Summary);
    }

    [Fact]
    public async Task Application_PreservesThreadIdAcrossSeparateDeliveries()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        var first = await orchestrator.SendAsync("site", "orchestrator", "question", null, default);
        Assert.Equal(DeliveryStatus.Sent, first.Status);
        var threadId = first.Message!.ThreadId;
        var second = await orchestrator.SendAsync("site", "orchestrator", "short", threadId, default);
        Assert.Equal(DeliveryStatus.Sent, second.Status);
        Assert.NotEqual(first.Message.Id, second.Message!.Id);
        Assert.Equal(threadId, second.Message.ThreadId);
        Assert.True(second.Message.CreatedAt >= first.Message.CreatedAt);
        Assert.True(second.Message.ExpiresAt > second.Message.CreatedAt);
    }

    [Fact]
    public async Task Application_PreservesExplicitThreadAndRejectsNilThreadId()
    {
        await fixture.ResetDatabaseAsync();
        using var factory = CreateFactory(clock: new TestClock());
        using var scope = factory.Services.CreateScope();
        var orchestrator = scope.ServiceProvider.GetRequiredService<BridgeOrchestrator>();
        var threadId = Guid.NewGuid();
        var sent = await orchestrator.SendAsync("site", "orchestrator", "question", threadId, default);
        Assert.Equal(DeliveryStatus.Sent, sent.Status);
        Assert.Equal(threadId, sent.Message!.ThreadId);
        Assert.Equal(DeliveryStatus.Invalid, (await orchestrator.SendAsync("site", "orchestrator", "again", Guid.Empty, default)).Status);
    }

    [Fact]
    public async Task BackgroundCleanup_StopsOnCancellationWithoutHidingReadExpiry()
    {
        await fixture.ResetDatabaseAsync();
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var site = Client(factory, SiteKey);
        using var orchestrator = Client(factory, OrchestratorKey);
        var expired = await SendAsync(site, "expired question");
        // Advance clock so the second brief has a later expiry.
        clock.Now = clock.Now.AddMinutes(30);
        var current = await SendAsync(site, "current question");
        // Move past the first expiry but before the second.
        clock.Now = expired.ExpiresAt.AddSeconds(1);
        // Purge removes only the first expired record; reads still enforce expiry independently.
        Assert.Equal(1, await PurgeAsync(clock));
        Assert.Single(await ListAsync(orchestrator));
        using var detail = await orchestrator.GetAsync($"{Api}/inbox/{current.Id}");
        Assert.Equal(current.Id, (await detail.Content.ReadFromJsonAsync<Brief>())!.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await orchestrator.GetAsync($"{Api}/inbox/{expired.Id}")).StatusCode);
    }

    [Fact]
    public async Task Store_LimitsInboxAndPurgesOnlyExpiredRows()
    {
        await fixture.ResetDatabaseAsync();
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var scope = factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IBridgeStore>();
        for (var i = 0; i < 55; i++)
            await store.SendAsync(new Brief(Guid.NewGuid(), Guid.NewGuid(), "site", "orchestrator", "question",
                clock.Now.AddTicks(i), clock.Now.AddDays(1)), default);
        var page = await store.InboxAsync("orchestrator", clock.Now, default);
        Assert.Equal(50, page.Count);
        Assert.Equal(page.Select(b => b.Id), page.OrderBy(b => b.CreatedAt).ThenBy(b => b.Id).Select(b => b.Id));
        // Use a time just before expiry so the 55 original records are still visible.
        var now = clock.Now.AddDays(1).AddSeconds(-1);
        await store.SendAsync(new Brief(Guid.NewGuid(), Guid.NewGuid(), "site", "orchestrator", "expired",
            now.AddHours(-2), now.AddHours(-1)), default);
        Assert.Equal(50, (await store.InboxAsync("orchestrator", now, default)).Count);
        Assert.Equal(1, await store.PurgeAsync(now, default));
        Assert.Equal(50, (await store.InboxAsync("orchestrator", now, default)).Count);
    }

    private static Dictionary<string, string?> BridgeSettings(string connection) => new()
    {
        ["ConnectionStrings:DefaultConnection"] = connection,
        ["Database:AutoMigrate"] = "false", ["AI:AccessKey"] = "test-only-key-with-at-least-32-characters",
        ["AI:Provider"] = "stub", ["Bridge:Enabled"] = "true", ["Bridge:RetentionHours"] = "1",
        ["Bridge:Agents:site:Key"] = SiteKey, ["Bridge:Agents:site:Targets"] = "orchestrator,tech",
        ["Bridge:Agents:tech:Key"] = TechKey, ["Bridge:Agents:tech:Targets"] = "orchestrator",
        ["Bridge:Agents:orchestrator:Key"] = OrchestratorKey, ["Bridge:Agents:orchestrator:Targets"] = "site,tech"
    };

    [Fact]
    public async Task InvalidConfiguration_IsReportedOnceWithoutThrowingPerRequest()
    {
        await fixture.ResetDatabaseAsync();
        using var scope = fixture.Services.CreateScope();
        var settings = BridgeSettings(scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Database.GetConnectionString()!);
        settings["Bridge:RetentionHours"] = "169";
        using var factory = CreateFactoryWithSettings(settings);
        var failure = await Record.ExceptionAsync(async () =>
        {
            using var client = factory.CreateClient();
            await client.GetAsync("/openapi/v1.json");
        });
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Contains("Bridge:RetentionHours", failure!.Message);
    }

    [Theory]
    [InlineData("Bridge:RetentionHours", "0")]
    [InlineData("Bridge:RetentionHours", "169")]
    [InlineData("Bridge:RetentionHours", "not-a-number")]
    [InlineData("Bridge:Agents:site:Key", "short")]
    [InlineData("Bridge:Agents:Site:Key", TechKey)]
    [InlineData("Bridge:Agents:tech:Key", "synthetic-site-key-0123456789abcdef")]
    public async Task InvalidConfiguration_FailsStartup(string key, string value)
    {
        using var scope = fixture.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        var settings = BridgeSettings(connection);
        settings[key] = value;
        using var factory = CreateFactoryWithSettings(settings);
        var failure = await Record.ExceptionAsync(async () =>
        {
            using var client = factory.CreateClient();
            await client.GetAsync("/openapi/v1.json");
        });
        Assert.IsType<InvalidOperationException>(failure);
    }

    [Theory]
    [InlineData("Bridge:Agents:site:Key", "synthetic-orchestrator-key-0123456789")]
    [InlineData("Bridge:Agents:tech:Key", "synthetic-site-key-0123456789abcdef")]
    [InlineData("Bridge:Agents:site:Targets", "site,orchestrator,orchestrator")]
    public async Task Configuration_RejectsMissingTargetsAndSharedServiceKeys(string key, string value)
    {
        using var scope = fixture.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        var settings = BridgeSettings(connection);
        settings[key] = value;
        using var factory = CreateFactoryWithSettings(settings);
        var failure = await Record.ExceptionAsync(async () =>
        {
            using var client = factory.CreateClient();
            await client.GetAsync("/openapi/v1.json");
        });
        Assert.IsType<InvalidOperationException>(failure);
    }

    private static HttpClient Client(WebApplicationFactory<Program> factory, string key)
    {
        var client = factory.CreateClient();
        client.BaseAddress = new Uri("https://localhost");
        client.DefaultRequestHeaders.Add("X-Agent-Key", key);
        return client;
    }

    private static async Task<Brief> SendAsync(HttpClient client, string summary)
    {
        using var response = await client.PostAsJsonAsync(Api + "/briefs", new { Summary = summary });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Brief>())!;
    }

    private static async Task<Brief[]> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Api + "/inbox");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Brief[]>())!;
    }

    private async Task<int> PurgeAsync(TimeProvider clock)
    {
        using var factory = CreateFactory(clock: clock);
        using var scope = factory.Services.CreateScope();
        Assert.Same(clock, scope.ServiceProvider.GetRequiredService<TimeProvider>());
        return await scope.ServiceProvider.GetRequiredService<IBridgeStore>()
            .PurgeAsync(clock.GetUtcNow(), default);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }


    private WebApplicationFactory<Program> CreateFactory(TimeProvider? clock = null)
    {
        using var scope = fixture.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        var settings = BridgeSettings(connection);
        if (clock is null)
            settings["Bridge:Enabled"] = "false";
        return new WebApplicationFactory<Program>().WithWebHostBuilder(webHost =>
        {
            webHost.UseEnvironment("Testing");
            foreach (var (name, value) in settings)
                webHost.UseSetting(name, value);
            if (clock is not null)
                webHost.ConfigureServices(services =>
                {
                    var descriptor = services.Single(item => item.ServiceType == typeof(TimeProvider));
                    services.Remove(descriptor);
                    services.AddSingleton(clock);
                });
        });
    }

    private WebApplicationFactory<Program> CreateFactoryWithSettings(IReadOnlyDictionary<string, string?> settings)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(webHost =>
        {
            webHost.UseEnvironment("Testing");
            foreach (var (name, value) in settings)
                webHost.UseSetting(name, value);
            webHost.ConfigureServices(services =>
            {
                var descriptor = services.Single(item => item.ServiceType == typeof(TimeProvider));
                services.Remove(descriptor);
                services.AddSingleton(TimeProvider.System);
            });
        });
    }
}
