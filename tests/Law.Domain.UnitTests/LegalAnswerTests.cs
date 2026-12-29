using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Domain.UnitTests;

public class LegalAnswerTests
{
    private static LegalDocument CreateDocument() =>
        LegalDocument.Create("Civil Code", Country.Create("Russia", "RU"), Topic.Create("Civil law"), "Code");

    private static SourceCitation CreateCitation(LegalDocument? document = null) =>
        SourceCitation.Create("  Article 1  ", document ?? CreateDocument());

    [Fact]
    public void Create_NormalizesTextAndSnapshotsCitations()
    {
        var citation = CreateCitation();
        var source = new List<SourceCitation> { citation };

        var answer = LegalAnswer.Create("  Answer text  ", source);
        source.Add(CreateCitation());

        Assert.Equal("Answer text", answer.Text);
        Assert.Equal(new[] { citation }, answer.Citations);
    }

    [Fact]
    public void Create_ThrowsWhenTextIsBlank()
    {
        Assert.Throws<ArgumentException>(() => LegalAnswer.Create("   ", new[] { CreateCitation() }));
    }

    [Fact]
    public void Create_ThrowsWhenCitationsIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => LegalAnswer.Create("Answer", null!));
    }

    [Fact]
    public void Create_ThrowsWhenCitationsIsEmpty()
    {
        Assert.Throws<ArgumentException>(() => LegalAnswer.Create("Answer", Array.Empty<SourceCitation>()));
    }

    [Fact]
    public void Create_ThrowsWhenCitationsContainNull()
    {
        Assert.Throws<ArgumentException>(() => LegalAnswer.Create("Answer", new SourceCitation[] { null! }));
    }

    [Fact]
    public void Equality_IsValueBasedAndOrderSensitive()
    {
        var citation = CreateCitation();
        var first = LegalAnswer.Create("Answer", new[] { citation });
        var second = LegalAnswer.Create(" Answer ", new[] { citation });

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());

        var differentOrder = LegalAnswer.Create("Answer", new[] { CreateCitation(), citation });
        Assert.NotEqual(first, differentOrder);
    }

    [Fact]
    public void SourceCitation_NormalizesExcerptAndRejectsBlank()
    {
        var document = CreateDocument();
        var citation = SourceCitation.Create("  excerpt  ", document);

        Assert.Equal("excerpt", citation.Excerpt);
        Assert.Equal(document.Id, citation.LegalDocumentId);
        Assert.Throws<ArgumentException>(() => SourceCitation.Create("   ", document));
        Assert.Throws<ArgumentNullException>(() => SourceCitation.Create("excerpt", null!));

        citation.ChangeExcerpt(" updated ");
        Assert.Equal("updated", citation.Excerpt);
        Assert.Throws<ArgumentException>(() => citation.ChangeExcerpt(" "));
    }
}
