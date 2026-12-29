using Law.Application.AIGateway;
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
        var reader = new FakeDocumentReader { Sources = [document] };
        var gateway = new RecordingGateway();
        var service = new AIService(reader, gateway);
        var request = AIRequest.Create([new AIMessage("user", "Question")], " ru ", document.TopicId);
        using var cancellation = new CancellationTokenSource();

        var answer = await service.AskAsync(request, cancellation.Token);

        Assert.NotNull(answer);
        Assert.Same(document, Assert.Single(answer.Citations).LegalDocument);
        Assert.Same(request, gateway.Request);
        Assert.Equal("RU", reader.Filter!.Country!.Value);
        Assert.Equal(document.TopicId, reader.Filter.TopicId);
        Assert.Equal(5, reader.SourceLimit);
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

    private sealed class RecordingGateway : IAIGateway
    {
        public int Calls { get; private set; }
        public AIRequest? Request { get; private set; }
        public CancellationToken CancellationToken { get; private set; }

        public Task<LegalAnswer> GenerateAsync(
            AIRequest request, IReadOnlyList<LegalDocument> documents, CancellationToken cancellationToken = default)
        {
            Calls++;
            Request = request;
            CancellationToken = cancellationToken;
            return Task.FromResult(LegalAnswer.Create(
                "Answer", documents.Select(document => SourceCitation.Create("Excerpt", document))));
        }
    }
}
