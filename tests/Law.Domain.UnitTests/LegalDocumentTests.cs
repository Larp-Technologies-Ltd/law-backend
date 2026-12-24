using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Domain.UnitTests;

public class LegalDocumentTests
{
    private static Country CreateCountry() => Country.Create("Russia", "RU");

    private static Topic CreateTopic() => Topic.Create("Civil law", "  ");

    [Fact]
    public void Create_NormalizesTitleAndLinksNavigationProperties()
    {
        var country = CreateCountry();
        var topic = CreateTopic();

        var document = LegalDocument.Create("  Civil Code  ", country, topic);

        Assert.Equal("Civil Code", document.Title.Value);
        Assert.Same(country, document.Country);
        Assert.Equal(country.Id, document.CountryId);
        Assert.Same(topic, document.Topic);
        Assert.Equal(topic.Id, document.TopicId);
    }

    [Fact]
    public void Create_ThrowsWhenTitleIsBlank()
    {
        Assert.Throws<ArgumentException>(() => LegalDocument.Create("   ", CreateCountry(), CreateTopic()));
    }

    [Fact]
    public void Create_ThrowsWhenCountryOrTopicIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => LegalDocument.Create("Civil Code", null!, CreateTopic()));
        Assert.Throws<ArgumentNullException>(() => LegalDocument.Create("Civil Code", CreateCountry(), null!));
    }

    [Fact]
    public void ChangeTitle_RejectsBlankTitle()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic());

        Assert.Throws<ArgumentException>(() => document.ChangeTitle(" "));
        Assert.Equal("Civil Code", document.Title.Value);
    }

    [Fact]
    public void ChangeCountry_UpdatesForeignKey()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic());
        var newCountry = Country.Create("Belarus", "BY");

        document.ChangeCountry(newCountry);

        Assert.Same(newCountry, document.Country);
        Assert.Equal(newCountry.Id, document.CountryId);
    }

    [Fact]
    public void ChangeTopic_UpdatesForeignKey()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic());
        var newTopic = Topic.Create("Criminal law");

        document.ChangeTopic(newTopic);

        Assert.Same(newTopic, document.Topic);
        Assert.Equal(newTopic.Id, document.TopicId);
    }

    [Fact]
    public void DocumentTitle_Equality_IsValueBased()
    {
        Assert.Equal(DocumentTitle.Create(" Title "), DocumentTitle.Create("Title"));
    }
}
