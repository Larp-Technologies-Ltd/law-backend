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

        var document = LegalDocument.Create("  Civil Code  ", country, topic, "  Code ");

        Assert.Equal("Civil Code", document.Title.Value);
        Assert.Equal("Code", document.Type);
        Assert.Same(country, document.Country);
        Assert.Equal(country.Id, document.CountryId);
        Assert.Same(topic, document.Topic);
        Assert.Equal(topic.Id, document.TopicId);
        Assert.Empty(document.LawSources);
    }

    [Fact]
    public void Create_StoresOptionalDetailsAndDates()
    {
        var document = LegalDocument.Create(
            "Civil Code",
            CreateCountry(),
            CreateTopic(),
            "Code",
            "  Description  ",
            "  Content  ",
            new DateOnly(2020, 1, 1),
            new DateOnly(2020, 2, 1),
            new DateOnly(2021, 2, 1));

        Assert.Equal("Description", document.Description);
        Assert.Equal("Content", document.Content);
        Assert.Equal(new DateOnly(2020, 1, 1), document.AdoptedAt);
        Assert.Equal(new DateOnly(2020, 2, 1), document.EffectiveFrom);
        Assert.Equal(new DateOnly(2021, 2, 1), document.EffectiveTo);
    }

    [Fact]
    public void Create_NormalizesBlankOptionalFieldsToNull()
    {
        var document = LegalDocument.Create(
            "Civil Code",
            CreateCountry(),
            CreateTopic(),
            "Code",
            "   ",
            "   ");

        Assert.Null(document.Description);
        Assert.Null(document.Content);
    }

    [Fact]
    public void Create_ThrowsWhenTitleIsBlank()
    {
        Assert.Throws<ArgumentException>(() => LegalDocument.Create("   ", CreateCountry(), CreateTopic(), "Code"));
    }

    [Fact]
    public void Create_ThrowsWhenTypeIsBlank()
    {
        Assert.Throws<ArgumentException>(() => LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic(), "   "));
    }

    [Fact]
    public void Create_ThrowsWhenCountryOrTopicIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => LegalDocument.Create("Civil Code", null!, CreateTopic(), "Code"));
        Assert.Throws<ArgumentNullException>(() => LegalDocument.Create("Civil Code", CreateCountry(), null!, "Code"));
    }

    [Fact]
    public void Create_ValidatesLengthLimitsAndDateRange()
    {
        Assert.Throws<ArgumentException>(() => LegalDocument.Create(
            "Civil Code",
            CreateCountry(),
            CreateTopic(),
            "Code",
            new string('a', LegalDocument.DescriptionMaxLength + 1)));

        Assert.Throws<ArgumentException>(() => LegalDocument.Create(
            "Civil Code",
            CreateCountry(),
            CreateTopic(),
            "Code",
            content: new string('a', LegalDocument.ContentMaxLength + 1)));

        Assert.Throws<ArgumentException>(() => LegalDocument.Create(
            "Civil Code",
            CreateCountry(),
            CreateTopic(),
            "Code",
            effectiveFrom: new DateOnly(2025, 1, 1),
            effectiveTo: new DateOnly(2024, 1, 1)));
    }

    [Fact]
    public void ChangeTitle_RejectsBlankTitle()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic(), "Code");

        Assert.Throws<ArgumentException>(() => document.ChangeTitle(" "));
        Assert.Equal("Civil Code", document.Title.Value);
    }

    [Fact]
    public void ChangeCountry_UpdatesForeignKey()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic(), "Code");
        var newCountry = Country.Create("Belarus", "BY");

        document.ChangeCountry(newCountry);

        Assert.Same(newCountry, document.Country);
        Assert.Equal(newCountry.Id, document.CountryId);
    }

    [Fact]
    public void ChangeTopic_UpdatesForeignKey()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic(), "Code");
        var newTopic = Topic.Create("Criminal law");

        document.ChangeTopic(newTopic);

        Assert.Same(newTopic, document.Topic);
        Assert.Equal(newTopic.Id, document.TopicId);
    }

    [Fact]
    public void ChangeDetails_UpdatesFields()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic(), "Code");

        document.ChangeType("  Law ");
        document.ChangeDescription("  New description ");
        document.ChangeContent("  New content ");
        document.ChangeDates(
            new DateOnly(2020, 1, 1),
            new DateOnly(2020, 2, 1),
            new DateOnly(2021, 2, 1));

        Assert.Equal("Law", document.Type);
        Assert.Equal("New description", document.Description);
        Assert.Equal("New content", document.Content);
        Assert.Equal(new DateOnly(2020, 1, 1), document.AdoptedAt);
        Assert.Equal(new DateOnly(2020, 2, 1), document.EffectiveFrom);
        Assert.Equal(new DateOnly(2021, 2, 1), document.EffectiveTo);
        Assert.Throws<ArgumentException>(() => document.ChangeDates(null, new DateOnly(2025, 1, 1), new DateOnly(2024, 1, 1)));
    }

    [Fact]
    public void AddLawSource_AddsUniqueSourcesAndRemoveDeletes()
    {
        var document = LegalDocument.Create("Civil Code", CreateCountry(), CreateTopic(), "Code");
        var source = LawSource.Create("Official portal", "https://pravo.gov.ru", "Official");
        var otherSource = LawSource.Create("Consultant", "https://consultant.ru", "Database");

        document.AddLawSource(source);
        document.AddLawSource(source);
        document.AddLawSource(otherSource);

        Assert.Equal(2, document.LawSources.Count);

        document.RemoveLawSource(source);

        Assert.Equal(new[] { otherSource }, document.LawSources);
        Assert.Throws<ArgumentNullException>(() => document.AddLawSource(null!));
        Assert.Throws<ArgumentNullException>(() => document.RemoveLawSource(null!));
    }

    [Fact]
    public void DocumentTitle_Equality_IsValueBased()
    {
        Assert.Equal(DocumentTitle.Create(" Title "), DocumentTitle.Create("Title"));
    }
}
