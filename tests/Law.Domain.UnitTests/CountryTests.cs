using Law.Domain.Entities;
using Law.Domain.ValueObjects;

namespace Law.Domain.UnitTests;

public class CountryTests
{
    [Fact]
    public void Create_NormalizesNameAndCode()
    {
        var country = Country.Create("  Russia  ", "  ru ");

        Assert.Equal("Russia", country.Name);
        Assert.Equal("RU", country.Code.Value);
        Assert.NotEqual(Guid.Empty, country.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_ThrowsWhenNameIsBlank(string? name)
    {
        Assert.Throws<ArgumentException>(() => Country.Create(name!, "RU"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("R")]
    [InlineData("RUS")]
    [InlineData("R1")]
    [InlineData("РУ")]
    [InlineData(null)]
    public void Create_ThrowsWhenCodeIsInvalid(string? code)
    {
        Assert.Throws<ArgumentException>(() => Country.Create("Russia", code!));
    }

    [Fact]
    public void CountryCode_Equality_IsValueBased()
    {
        var first = CountryCode.Create("ru");
        var second = CountryCode.Create(" RU ");

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Entities_WithDifferentIds_AreNotEqual()
    {
        var first = Country.Create("Russia", "RU");
        var second = Country.Create("Russia", "RU");

        Assert.NotEqual(first, second);
        Assert.Equal(first, first);
    }
}
