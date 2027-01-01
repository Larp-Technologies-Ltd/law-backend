using Law.Application.AIGateway;
using Law.Application.Validation;

namespace Law.Application.UnitTests;

public sealed class AIRequestTests
{
    [Fact]
    public void Create_NormalizesAndSnapshotsInput()
    {
        var messages = new List<AIMessage?> { new(" USER ", " Question ") };
        var request = AIRequest.Create(messages, " ru ", model: " test-model ");
        messages.Clear();

        Assert.Equal(new AIMessage("user", " Question "), Assert.Single(request.Messages));
        Assert.Equal("RU", request.Filter.Country!.Value);
        Assert.Equal("test-model", request.Model);
    }

    [Theory]
    [InlineData(null, "Question")]
    [InlineData("invalid", "Question")]
    [InlineData("user", null)]
    [InlineData("user", " ")]
    [InlineData("assistant", "Question")]
    public void Create_RejectsInvalidMessages(string? role, string? content)
    {
        var error = Assert.Throws<RequestValidationException>(() =>
            AIRequest.Create([new AIMessage(role!, content!)]));
        Assert.Equal("messages", error.Field);
    }

    [Fact]
    public void Create_RejectsMissingOrNullMessages()
    {
        Assert.Throws<RequestValidationException>(() => AIRequest.Create(null));
        Assert.Throws<RequestValidationException>(() => AIRequest.Create([]));
        Assert.Throws<RequestValidationException>(() => AIRequest.Create([null]));
    }

    [Fact]
    public void Create_EnforcesMessageAndModelLimits()
    {
        var message = new AIMessage("user", new string('x', AIRequest.MaxMessageContentLength));
        var messages = Enumerable.Repeat<AIMessage?>(new AIMessage("user", "x"), AIRequest.MaxMessages).ToArray();

        var valid = AIRequest.Create(messages, model: new string('m', AIRequest.MaxModelLength));
        Assert.Equal(AIRequest.MaxMessages, valid.Messages.Count);

        Assert.Throws<RequestValidationException>(() => AIRequest.Create([.. messages, message]));
        Assert.Throws<RequestValidationException>(() => AIRequest.Create([message with { Content = message.Content + "x" }]));
        Assert.Throws<RequestValidationException>(() => AIRequest.Create([message, new AIMessage("user", "x")]));
        var modelError = Assert.Throws<RequestValidationException>(() =>
            AIRequest.Create([message], model: new string('m', AIRequest.MaxModelLength + 1)));
        Assert.Equal("model", modelError.Field);
    }

    [Theory]
    [InlineData("bad model")]
    [InlineData("model\nname")]
    [InlineData("модель")]
    [InlineData("-leading")]
    [InlineData("mo*del")]
    [InlineData("model;drop")]
    public void Create_RejectsMalformedModelNames(string model)
    {
        var error = Assert.Throws<RequestValidationException>(() =>
            AIRequest.Create([new AIMessage("user", "Question")], model: model));
        Assert.Equal("model", error.Field);
        Assert.Equal(ValidationError.ModelFormat, error.Error);
    }

    [Theory]
    [InlineData("nvidia/nemotron-3.5-lightning-30b-a3b")]
    [InlineData("openai/gpt-oss-20b")]
    [InlineData("my_model.v2:tag")]
    [InlineData("m1")]
    public void Create_AcceptsProviderModelIdentifiers(string model)
    {
        Assert.Equal(model, AIRequest.Create([new AIMessage("user", "Question")], model: model).Model);
    }
}
