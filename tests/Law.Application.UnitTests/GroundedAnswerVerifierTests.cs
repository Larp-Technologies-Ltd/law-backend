using System.Text.Json;
using Law.Application.AIGateway;
using Law.Application.Library;
using Law.Domain.Entities;

namespace Law.Application.UnitTests;

public sealed class GroundedAnswerVerifierTests
{
    private static (RetrievedSource Source, string ValidJson) Fixture()
    {
        var doc = LegalDocument.Create("Law", Country.Create("Ukraine", "UA"), Topic.Create("Topic"), "Law");
        var source = new RetrievedSource(doc, "The law says ten units.");
        return (source, JsonSerializer.Serialize(new
        {
            claims = new[] { new { text = "A claim", evidence = new[] { new { documentId = doc.Id, quote = "ten units" } } } }
        }));
    }

    [Fact]
    public void Verify_UsesOnlyExactQuotesFromSuppliedExcerpt()
    {
        var (source, json) = Fixture();
        var result = GroundedAnswerVerifier.Verify(json, [source]);

        Assert.NotNull(result);
        Assert.Equal("A claim", result.Answer.Text);
        var citation = Assert.Single(result.Answer.Citations);
        Assert.Equal("ten units", citation.Excerpt);
        Assert.Same(citation, Assert.Single(Assert.Single(result.Claims).Citations));
    }

    [Fact]
    public void Verify_RejectsFakeOrWrongDocumentQuotes()
    {
        var (source, json) = Fixture();
        Assert.Throws<InvalidDataException>(() =>
            GroundedAnswerVerifier.Verify(json.Replace("ten units", "eleven units"), [source]));
        Assert.Throws<InvalidDataException>(() =>
            GroundedAnswerVerifier.Verify(json.Replace("ten units", "ten"), [source]));
        Assert.Throws<InvalidDataException>(() =>
            GroundedAnswerVerifier.Verify(json.Replace(source.Document.Id.ToString(), Guid.NewGuid().ToString()), [source]));
        Assert.Null(GroundedAnswerVerifier.Verify("""{"claims":[]}""", [source]));
        Assert.Throws<InvalidDataException>(() =>
            GroundedAnswerVerifier.Verify("not json", [source]));
    }

    [Fact]
    public void Verify_RejectsClaimContainingNulAsInvalidAnswer()
    {
        var (source, json) = Fixture();
        var invalid = json.Replace("A claim", @"A\u0000claim");

        var exception = Assert.Throws<InvalidDataException>(() =>
            GroundedAnswerVerifier.Verify(invalid, [source]));
        Assert.Equal(GroundedAnswerVerifier.InvalidAnswer().Message, exception.Message);
    }
}
