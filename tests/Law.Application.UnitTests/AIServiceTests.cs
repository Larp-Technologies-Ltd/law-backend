using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Application.UnitTests;

public sealed class AIServiceTests
{
    [Fact]
    public async Task NoSources_DoesNotInvokeProvider()
    {
        var gateway = new RecordingGateway();
        var service = new AIService(new FakeDocumentReader(), gateway);

        var answer = await service.AskAsync(AIRequest.Create([new AIMessage("user", "Question")]));

        Assert.Null(answer);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task WithSources_PassesSelectedDocumentsAndCancellationToProvider()
    {
        var document = LegalDocument.Create("Code", Country.Create("Russia", "RU"), Topic.Create("Law"), "Code");
        var reader = new FakeDocumentReader { Sources = [new RetrievedSource(document, "Excerpt")] };
        var gateway = new RecordingGateway();
        var service = new AIService(reader, gateway);
        var request = AIRequest.Create([new AIMessage("user", "Question")], " ru ", document.TopicId);
        using var cancellation = new CancellationTokenSource();

        var result = await service.AskAsync(request, cancellation.Token);

        Assert.NotNull(result);
        Assert.NotNull(result.Answer);
        Assert.Same(document, Assert.Single(result.Answer.Citations).LegalDocument);
        Assert.Equal(AIGatewayProvider.Nvidia, result.Provider);
        Assert.Equal(new AITokenUsage(10, 2, 12), result.ReportedUsage);
        Assert.Same(request, gateway.Request);
        Assert.Equal("RU", reader.Filter!.Country!.Value);
        Assert.Equal(document.TopicId, reader.Filter.TopicId);
        Assert.Equal(5, reader.SourceLimit);
        Assert.Equal("Question", reader.Question);
        Assert.Equal(cancellation.Token, reader.CancellationToken);
        Assert.Equal(cancellation.Token, gateway.CancellationToken);
    }

    [Fact]
    public async Task CancelledRetrieval_DoesNotInvokeProvider()
    {
        var gateway = new RecordingGateway();
        var service = new AIService(new FakeDocumentReader(), gateway);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.AskAsync(AIRequest.Create([new AIMessage("user", "Question")]), cancellation.Token));

        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task Retrieval_UsesLastUserQuestion_NotAssistantMessage()
    {
        var reader = new FakeDocumentReader();
        var service = new AIService(reader, new RecordingGateway());
        var request = AIRequest.Create([
            new AIMessage("user", "First question"),
            new AIMessage("assistant", "Assistant response"),
            new AIMessage("user", "Last question"),
            new AIMessage("assistant", "Unrelated content")
        ]);

        await service.AskAsync(request);
        Assert.Equal("Last question", reader.Question);
    }

    private sealed class RecordingGateway : IAIGateway
    {
        public int Calls { get; private set; }
        public AIRequest? Request { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<AIGatewayResult> GenerateAsync(
            AIRequest request, IReadOnlyList<RetrievedSource> documents, CancellationToken cancellationToken = default)
        {
            Calls++;
            Request = request;
            CancellationToken = cancellationToken;
            var answer = LegalAnswer.Create(
                "Answer", documents.Select(document => SourceCitation.Create(document.Excerpt, document.Document)));
            return Task.FromResult(new AIGatewayResult(answer, AIGatewayProvider.Nvidia, new AITokenUsage(10, 2, 12)));
        }
    }
}
