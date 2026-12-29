using Law.Domain.Entities;

namespace Law.Domain.UnitTests;

public class LawSourceTests
{
    [Fact]
    public void Create_NormalizesFields()
    {
        var publishedAt = new DateOnly(2024, 5, 1);
        var source = LawSource.Create(
            "  Official portal  ",
            "  https://pravo.gov.ru  ",
            "  Official ",
            publishedAt,
            "  Description  ");

        Assert.Equal("Official portal", source.Name);
        Assert.Equal("https://pravo.gov.ru", source.Url);
        Assert.Equal("Official", source.Type);
        Assert.Equal(publishedAt, source.PublishedAt);
        Assert.Equal("Description", source.Description);
        Assert.NotEqual(Guid.Empty, source.Id);
    }

    [Fact]
    public void Create_NormalizesBlankDescriptionToNull()
    {
        var source = LawSource.Create("Portal", "https://example.com", "Official", description: "   ");

        Assert.Null(source.Description);
        Assert.Null(source.PublishedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_ThrowsWhenNameIsBlank(string? name)
    {
        Assert.Throws<ArgumentException>(() => LawSource.Create(name!, "https://example.com", "Official"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-url")]
    [InlineData("ftp://example.com")]
    [InlineData("javascript:alert(1)")]
    public void Create_ThrowsWhenUrlIsInvalid(string url)
    {
        Assert.Throws<ArgumentException>(() => LawSource.Create("Portal", url, "Official"));
    }

    [Fact]
    public void Create_ThrowsWhenTypeIsBlankOrValuesAreTooLong()
    {
        Assert.Throws<ArgumentException>(() => LawSource.Create("Portal", "https://example.com", " "));

        Assert.Throws<ArgumentException>(() => LawSource.Create(
            new string('a', LawSource.NameMaxLength + 1),
            "https://example.com",
            "Official"));

        Assert.Throws<ArgumentException>(() => LawSource.Create(
            "Portal",
            "https://example.com/" + new string('a', LawSource.UrlMaxLength),
            "Official"));

        Assert.Throws<ArgumentException>(() => LawSource.Create(
            "Portal",
            "https://example.com",
            new string('a', LawSource.TypeMaxLength + 1)));

        Assert.Throws<ArgumentException>(() => LawSource.Create(
            "Portal",
            "https://example.com",
            "Official",
            description: new string('a', LawSource.DescriptionMaxLength + 1)));
    }

    [Fact]
    public void ChangeMethods_UpdateFieldsAndValidate()
    {
        var source = LawSource.Create("Portal", "https://example.com", "Official");

        source.Rename("  New name ");
        source.ChangeUrl("  https://new.example.com ");
        source.ChangeType("  Database ");
        source.ChangePublishedAt(new DateOnly(2024, 1, 1));
        source.ChangeDescription("  New description ");

        Assert.Equal("New name", source.Name);
        Assert.Equal("https://new.example.com", source.Url);
        Assert.Equal("Database", source.Type);
        Assert.Equal(new DateOnly(2024, 1, 1), source.PublishedAt);
        Assert.Equal("New description", source.Description);

        Assert.Throws<ArgumentException>(() => source.Rename(" "));
        Assert.Throws<ArgumentException>(() => source.ChangeUrl("ftp://example.com"));
        Assert.Throws<ArgumentException>(() => source.ChangeType(" "));

        source.ChangeDescription(" ");
        Assert.Null(source.Description);
    }
}
