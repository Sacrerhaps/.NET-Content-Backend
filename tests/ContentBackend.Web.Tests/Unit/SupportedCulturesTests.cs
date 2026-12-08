using ContentBackend.Web.Infrastructure.Localization;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class SupportedCulturesTests
{
    [Fact]
    public void English_is_the_default_and_unprefixed()
    {
        Assert.Equal("en", SupportedCultures.Default);
        Assert.False(SupportedCultures.IsPrefixed("en"));
        Assert.Equal(string.Empty, SupportedCultures.Prefix("en"));
    }

    [Theory]
    [InlineData("es")]
    [InlineData("tr")]
    [InlineData("ar")]
    public void Non_default_cultures_are_prefixed(string culture)
    {
        Assert.True(SupportedCultures.IsPrefixed(culture));
        Assert.Equal("/" + culture, SupportedCultures.Prefix(culture));
    }

    [Fact]
    public void IsPrefixed_is_case_insensitive_and_rejects_unknown_segments()
    {
        Assert.True(SupportedCultures.IsPrefixed("ES"));
        Assert.False(SupportedCultures.IsPrefixed("de"));
        Assert.False(SupportedCultures.IsPrefixed("products"));
    }

    [Theory]
    [InlineData("en", "/contact", "/contact")]
    [InlineData("en", "/", "/")]
    [InlineData("es", "/contact", "/es/contact")]
    [InlineData("tr", "/", "/tr")]
    [InlineData("tr", "", "/tr")]
    [InlineData("ar", "/about", "/ar/about")]
    public void BuildPath_prefixes_only_non_default_cultures(string culture, string path, string expected) =>
        Assert.Equal(expected, SupportedCultures.BuildPath(culture, path));

    [Fact]
    public void GetCultureInfo_falls_back_to_default_for_unknown()
    {
        Assert.Equal("es", SupportedCultures.GetCultureInfo("es").TwoLetterISOLanguageName);
        Assert.Equal("en", SupportedCultures.GetCultureInfo("de").TwoLetterISOLanguageName);
    }
}
