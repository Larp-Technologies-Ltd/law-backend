using Law.Domain.Entities;

namespace Law.Domain.UnitTests;

public class GlossaryTermAndTopicTests
{
    [Fact]
    public void GlossaryTerm_NormalizesAndValidates()
    {
        var country = Country.Create("Ukraine", "UA");
        var term = GlossaryTerm.Create("  Term  ", "  Definition  ", country, " Uk ");

        Assert.Equal(country.Id, term.CountryId);
        Assert.Same(country, term.Country);
        Assert.Equal("uk", term.Language);

        Assert.Equal("Term", term.Term);
        Assert.Equal("Definition", term.Definition);

        term.RenameTerm("  New term ");
        term.ChangeDefinition("  New definition ");
        Assert.Equal("New term", term.Term);
        Assert.Equal("New definition", term.Definition);

        Assert.Throws<ArgumentException>(() => GlossaryTerm.Create(" ", "Definition", country, "uk"));
        Assert.Throws<ArgumentException>(() => GlossaryTerm.Create("Term", " ", country, "uk"));
        Assert.Throws<ArgumentException>(() => GlossaryTerm.Create("Term", "Definition", country, "ук"));
        Assert.Throws<ArgumentNullException>(() => GlossaryTerm.Create("Term", "Definition", null!, "uk"));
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
