using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;
using Law.Infrastructure.AI;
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

public sealed class ChatEndpointTests(LawApiFixture fixture) : IClassFixture<LawApiFixture>
{
    private const string Chats = "/api/chats";
    private const string Issuer = "https://issuer.example";
    private const string Audience = "law-test";
    private const string AccessKey = "test-only-key-with-at-least-32-characters";
    private const string Title = "Civil law";
    private readonly SymmetricSecurityKey _key = new(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task OpenApi_RequiresBothCredentialsForChatQuestions()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        var paths = (await GetAsync(client, "/openapi/v1.json")).GetProperty("paths");
        var ask = paths.GetProperty("/api/chats/{id}/ask").GetProperty("post");
        var security = Assert.Single(ask.GetProperty("security").EnumerateArray());
        Assert.True(security.TryGetProperty("ChatBearer", out _));
        Assert.True(security.TryGetProperty("LawAiKey", out _));
    }

    [Fact]
    public async Task DisabledChats_ReturnNotFound()
    {
        using var factory = CreateFactory(enabled: false);
        using var client = CreateUser(factory);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Chats)).StatusCode);
    }

    [Fact]
    public async Task SharedKey_DoesNotIdentifyOwner_AndInvalidTokensAreRejected()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Chats)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync(Chats, new { title = Title })).StatusCode);

        foreach (var token in new[]
        {
            Token(subject: null),
            Token(issuer: "https://other.example"),
            Token(audience: "other-api"),
            Token(audience: Audience + "/"),
            Token(expires: DateTime.UtcNow.AddHours(-1))
        })
        {
            client.DefaultRequestHeaders.Authorization = token;
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Chats)).StatusCode);
        }
    }

    [Fact]
    public async Task Owner_CanCreateListReadAndDeleteChat()
    {
        using var factory = CreateFactory();
        using var owner = CreateUser(factory);
        Assert.Empty(await ListAsync(owner));
        var chat = await CreateChatAsync(owner);
        var id = chat.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal(Title, chat.GetProperty("title").GetString());
        Assert.False(string.IsNullOrWhiteSpace(chat.GetProperty("agentId").GetString()));
        Assert.Equal(0, chat.GetProperty("turnCount").GetInt32());
        Assert.Equal(chat.GetProperty("createdAt").GetDateTimeOffset().AddDays(7),
            chat.GetProperty("expiresAt").GetDateTimeOffset());

        var listed = Assert.Single(await ListAsync(owner));
        Assert.Equal(id, listed.GetProperty("id").GetGuid());
        var path = $"{Chats}/{id}";
        var detail = await GetAsync(owner, path);
        using var checkCache = await owner.GetAsync(path);
        Assert.True(checkCache.Headers.CacheControl?.NoStore);
        Assert.Equal(id, detail.GetProperty("chat").GetProperty("id").GetGuid());
        Assert.Empty(detail.GetProperty("turns").EnumerateArray());

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(path)).StatusCode);
        Assert.Empty(await ListAsync(owner));
    }

    [Fact]
    public async Task Chat_BecomesUnavailableAtExpiration()
    {
        var clock = new TestClock();
        using var factory = CreateFactory(clock: clock);
        using var owner = CreateUser(factory);
        var chat = await CreateChatAsync(owner);
        var path = $"{Chats}/{chat.GetProperty("id").GetGuid()}";
        clock.Now = chat.GetProperty("expiresAt").GetDateTimeOffset().AddSeconds(-1);
        Assert.Single(await ListAsync(owner));
        clock.Now = clock.Now.AddSeconds(1);
        Assert.Empty(await ListAsync(owner));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Ask_RequiresBothCredentials_AndOnlyPersistsMatchedTurnForOwner()
    {
        var document = await SeedCivilCodeAsync();
        using var factory = CreateFactory();
        using var owner = CreateUser(factory);
        var chat = await CreateChatAsync(owner);
        var path = $"{Chats}/{chat.GetProperty("id").GetGuid()}";
        var ask = $"{path}/ask";
        var request = new { question = "What is civil legislation?", country = "UA", interfaceLanguage = "en" };
        Assert.Equal(HttpStatusCode.Unauthorized, (await owner.PostAsJsonAsync(ask, request)).StatusCode);
        using var anonymous = factory.CreateClient();
        anonymous.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(ask, request)).StatusCode);

        owner.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        using var response = await owner.PostAsJsonAsync(ask, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(document.Id, result.GetProperty("sources")[0].GetProperty("documentId").GetGuid());
        Assert.Equal(JsonValueKind.Array, result.GetProperty("claims").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(result.GetProperty("disclaimer").GetString()));
        var answer = result.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        Assert.False(string.IsNullOrWhiteSpace(answer));

        using var other = CreateUser(factory);
        other.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        Assert.Empty(await ListAsync(other));
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(ask, request)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(path)).StatusCode);

        var unmatched = request with { question = "unmatchedwordxyz" };
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PostAsJsonAsync(ask, unmatched)).StatusCode);
        var detail = await GetAsync(owner, path);
        Assert.Equal(1, detail.GetProperty("chat").GetProperty("turnCount").GetInt32());
        Assert.Equal(1, Assert.Single(await ListAsync(owner)).GetProperty("turnCount").GetInt32());
        var turn = Assert.Single(detail.GetProperty("turns").EnumerateArray());
        Assert.Equal(1, turn.GetProperty("number").GetInt32());
        Assert.Equal(request.question, turn.GetProperty("question").GetString());
        Assert.Equal(answer, turn.GetProperty("answer").GetString());
        Assert.True(JsonElement.DeepEquals(result, turn.GetProperty("response")));
        Assert.True(turn.GetProperty("createdAt").GetDateTimeOffset() >=
            detail.GetProperty("chat").GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Read_LegacyTurn_ReturnsExplicitNullResponseAndOriginalAnswer()
    {
        using var factory = CreateFactory();
        using var owner = CreateUser(factory);
        var chat = await CreateChatAsync(owner);
        var id = chat.GetProperty("id").GetGuid();
        await fixture.SeedAsync(db => db.Database.ExecuteSqlAsync($"""
            UPDATE "Chats" SET "TurnCount" = 1 WHERE "Id" = {id};
            INSERT INTO "ChatTurns" ("ChatId", "Number", "Question", "Answer", "CreatedAt")
            SELECT "Id", 1, 'Old question', 'Old answer', "CreatedAt" FROM "Chats" WHERE "Id" = {id};
            """));

        var detail = await GetAsync(owner, $"{Chats}/{id}");
        var turn = Assert.Single(detail.GetProperty("turns").EnumerateArray());
        Assert.Equal("Old question", turn.GetProperty("question").GetString());
        Assert.Equal("Old answer", turn.GetProperty("answer").GetString());
        Assert.Equal(JsonValueKind.Null, turn.GetProperty("response").ValueKind);
    }

    [Fact]
    public async Task Ask_StoresAllPairs_ButOnlySharesLastEightInThisChatOnOptIn()
    {
        await SeedCivilCodeAsync();
        var gateway = new RecordingGateway();
        using var factory = CreateFactory(gateway: gateway);
        using var owner = CreateUser(factory);
        owner.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        using var other = CreateUser(factory);
        other.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        var foreign = await CreateChatAsync(other);
        var foreignPath = $"{Chats}/{foreign.GetProperty("id").GetGuid()}";
        await AskAsync(other, foreignPath, "Civil legislation: private question");
        using var denied = await owner.PostAsJsonAsync($"{foreignPath}/ask",
            new { question = "Civil legislation?", country = "UA", includeHistory = true });
        Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Single(gateway.Calls);

        var chat = await CreateChatAsync(owner);
        var path = $"{Chats}/{chat.GetProperty("id").GetGuid()}";
        var history = new List<AIMessage>();
        for (var i = 1; i <= 10; i++)
        {
            var question = $"What is civil legislation? {i}";
            bool? includeHistory = i switch { 1 or 4 or 10 => true, 3 => false, _ => null };
            var answer = await AskAsync(owner, path, question, includeHistory);
            Assert.Equal(i + 1, gateway.Calls.Count);
            var current = new AIMessage("user", question);
            var previous = includeHistory == true ? history.TakeLast(16) : Enumerable.Empty<AIMessage>();
            Assert.Equal(previous.Append(current), gateway.Calls[^1]);
            history.Add(current);
            history.Add(new AIMessage("assistant", answer));
        }

        var detail = await GetAsync(owner, path);
        Assert.Equal(10, detail.GetProperty("chat").GetProperty("turnCount").GetInt32());
        var turns = detail.GetProperty("turns").EnumerateArray().ToArray();
        Assert.Equal(10, turns.Length);
        for (var i = 0; i < turns.Length; i++)
        {
            Assert.Equal(i + 1, turns[i].GetProperty("number").GetInt32());
            Assert.Equal(history[2 * i].Content, turns[i].GetProperty("question").GetString());
            Assert.Equal(history[2 * i + 1].Content, turns[i].GetProperty("answer").GetString());
            var choice = turns[i].GetProperty("response").GetProperty("choices")[0];
            Assert.Equal(history[2 * i + 1].Content, choice.GetProperty("message").GetProperty("content").GetString());
        }
    }

    [Fact]
    public async Task ChangedAgent_RejectsAskBeforeGeneration_ButKeepsOldChatReadable()
    {
        await SeedCivilCodeAsync();
        var gateway = new RecordingGateway();
        using var factory = CreateFactory(gateway: gateway);
        using var owner = CreateUser(factory);
        owner.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        var chat = await CreateChatAsync(owner);
        var path = $"{Chats}/{chat.GetProperty("id").GetGuid()}";
        const string question = "What is civil legislation?";
        var answer = await AskAsync(owner, path, question);

        using var changed = CreateFactory(gateway: gateway, model: "stub-v2");
        using var client = changed.CreateClient();
        client.DefaultRequestHeaders.Authorization = owner.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Add("X-API-Key", AccessKey);
        var newChat = await CreateChatAsync(client);
        Assert.NotEqual(chat.GetProperty("agentId").GetString(), newChat.GetProperty("agentId").GetString());
        using var response = await client.PostAsJsonAsync($"{path}/ask",
            new { question = "Civil legislation again?", country = "UA", includeHistory = true });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Single(gateway.Calls);

        var detail = await GetAsync(client, path);
        var summary = detail.GetProperty("chat");
        Assert.Equal(chat.GetProperty("agentId").GetString(), summary.GetProperty("agentId").GetString());
        Assert.Equal(1, summary.GetProperty("turnCount").GetInt32());
        var turn = Assert.Single(detail.GetProperty("turns").EnumerateArray());
        Assert.Equal(question, turn.GetProperty("question").GetString());
        Assert.Equal(answer, turn.GetProperty("answer").GetString());
    }

    private static async Task<string> AskAsync(HttpClient client, string path, string question,
        bool? includeHistory = null)
    {
        var request = new Dictionary<string, object> { ["question"] = question, ["country"] = "UA" };
        if (includeHistory.HasValue)
            request["includeHistory"] = includeHistory.Value;
        using var response = await client.PostAsJsonAsync($"{path}/ask", request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        return result.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()!;
    }

    private sealed class RecordingGateway : IAIGateway
    {
        public List<AIMessage[]> Calls { get; } = [];

        public async Task<AIGatewayResult> GenerateAsync(AIRequest request, IReadOnlyList<RetrievedSource> sources,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(request.Messages.ToArray());
            var result = await new StubAIGateway().GenerateAsync(request, sources, cancellationToken);
            return result with { Answer = LegalAnswer.Create($"Answer {Calls.Count}", result.Answer!.Citations) };
        }
    }

    private async Task<LegalDocument> SeedCivilCodeAsync()
    {
        await fixture.ResetDatabaseAsync();
        var document = LegalDocument.Create("Civil Code", Country.Create("Ukraine", "UA"),
            Topic.Create(Title), "Code", content: "Civil legislation is based on equality of participants.");
        await fixture.SeedAsync(db =>
        {
            db.Add(document);
            return Task.CompletedTask;
        });

        return document;
    }

    private static async Task<JsonElement> CreateChatAsync(HttpClient owner)
    {
        using var response = await owner.PostAsJsonAsync(Chats, new { title = Title });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<JsonElement[]> ListAsync(HttpClient client) =>
        (await GetAsync(client, Chats)).EnumerateArray().ToArray();

    private static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private HttpClient CreateUser(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = Token();
        return client;
    }

    private AuthenticationHeaderValue Token(string? subject = "user", string issuer = Issuer,
        string audience = Audience, DateTime? expires = null)
    {
        var token = new JwtSecurityToken(issuer, audience,
            subject is null ? [] : [new Claim("sub", $"{subject}-{Guid.NewGuid():N}")],
            expires: expires ?? DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(_key, SecurityAlgorithms.HmacSha256));
        return new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private WebApplicationFactory<Program> CreateFactory(bool enabled = true, TimeProvider? clock = null,
        IAIGateway? gateway = null, string model = "stub")
    {
        using var scope = fixture.Services.CreateScope();
        var connection = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.UseSetting("Database:AutoMigrate", "false");
            builder.UseSetting("AI:AccessKey", AccessKey);
            builder.UseSetting("AI:Provider", "stub");
            builder.UseSetting("AI:DefaultModel", model);
            if (gateway is not null)
                builder.ConfigureServices(services => services.AddSingleton(gateway));
            builder.UseSetting("Chats:Enabled", enabled.ToString());
            builder.UseSetting("Chats:RetentionDays", "7");
            builder.UseSetting("Chats:Authority", Issuer);
            builder.UseSetting("Chats:Audience", Audience);
            if (clock is not null)
                builder.ConfigureServices(services => services.AddSingleton(clock));
            builder.ConfigureServices(services => services.PostConfigure<JwtBearerOptions>("Bearer", options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(_key);
                options.Configuration = configuration;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            }));
        });
    }
}
