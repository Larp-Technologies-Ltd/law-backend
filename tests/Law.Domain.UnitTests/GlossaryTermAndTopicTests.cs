using Law.Domain.Entities;

namespace Law.Domain.UnitTests;

public class GlossaryTermAndTopicTests
{
    [Fact]
    public void GlossaryTerm_NormalizesAndValidates()
    {
        var term = GlossaryTerm.Create("  Term  ", "  Definition  ");

        Assert.Equal("Term", term.Term);
        Assert.Equal("Definition", term.Definition);

        term.RenameTerm("  New term ");
        term.ChangeDefinition("  New definition ");
        Assert.Equal("New term", term.Term);
        Assert.Equal("New definition", term.Definition);

        Assert.Throws<ArgumentException>(() => GlossaryTerm.Create(" ", "Definition"));
        Assert.Throws<ArgumentException>(() => GlossaryTerm.Create("Term", " "));
        Assert.Throws<ArgumentException>(() => term.RenameTerm(" "));
        Assert.Throws<ArgumentException>(() => term.ChangeDefinition(" "));
    }

    [Fact]
    public void Topic_NormalizesOptionalDescriptionToNull()
    {
        var topic = Topic.Create("  Civil law  ", "   ");

        Assert.Equal("Civil law", topic.Name);
        Assert.Null(topic.Description);

        topic.ChangeDescription("  Contracts  ");
        Assert.Equal("Contracts", topic.Description);

        topic.ChangeDescription(null);
        Assert.Null(topic.Description);

        Assert.Throws<ArgumentException>(() => Topic.Create(" "));
        Assert.Throws<ArgumentException>(() => topic.Rename(" "));
    }
}
