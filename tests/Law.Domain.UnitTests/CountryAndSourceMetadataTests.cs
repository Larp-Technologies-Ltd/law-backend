using Law.Domain.Entities;

namespace Law.Domain.UnitTests;

public sealed class CountryAndSourceMetadataTests
{
    [Fact]
    public void Country_Create_NormalizesOptionalMetadata()
    {
        var country = Country.Create("Ukraine", "ua", " Україна ", " 🇺🇦 ", " українська ");
        Assert.Equal("UA", country.Code.Value);
        Assert.Equal("Україна", country.NativeName);
        Assert.Equal("🇺🇦", country.Flag);
        Assert.Equal("українська", country.OfficialLanguage);
        Assert.Null(Country.Create("Ukraine", "UA").NativeName);
    }

    [Fact]
    public void Country_Create_RejectsOversizedMetadata()
    {
        Assert.Throws<ArgumentException>(() => Country.Create("Ukraine", "UA", nativeName: new string('x', 257)));
        Assert.Throws<ArgumentException>(() => Country.Create("Ukraine", "UA", flag: new string('x', 2049)));
        Assert.Throws<ArgumentException>(() => Country.Create("Ukraine", "UA", officialLanguage: new string('x', 257)));
    }

    [Fact]
    public void Source_Create_PreservesLegacyNameAndNewMetadata()
    {
        var source = LawSource.Create("Portal", "https://example.com", "official",
            title: " Law ", publisher: " Parliament ");
        Assert.Equal("Portal", source.Name);
        Assert.Equal("Law", source.Title);
        Assert.Equal("Parliament", source.Publisher);
        Assert.Equal("Portal", LawSource.Create("Portal", "https://example.com", "official").Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-url")]
    [InlineData("ftp://example.com")]
    [InlineData("/relative")]
    public void Source_Create_RejectsInvalidUrl(string url)
    {
        Assert.Throws<ArgumentException>(() => LawSource.Create("Portal", url, "official"));
    }

    [Fact]
    public void Source_Create_RejectsInvalidMetadata()
    {
        Assert.Throws<ArgumentException>(() => LawSource.Create("Portal", "https://example.com", "official", title: " "));
        Assert.Throws<ArgumentException>(() => LawSource.Create("Portal", "https://example.com", "official", publisher: new string('x', 257)));
    }
}
