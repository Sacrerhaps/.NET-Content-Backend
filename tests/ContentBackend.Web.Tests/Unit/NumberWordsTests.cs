using ContentBackend.Web.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class NumberWordsTests
{
    [Theory]
    [InlineData("en", 3, "Three")]
    [InlineData("es", 3, "Tres")]
    [InlineData("tr", 3, "Üç")]
    [InlineData("tr", 0, "Sıfır")]
    [InlineData("EN", 10, "Ten")]
    public void Small_counts_are_spelled_out(string culture, int n, string expected) =>
        Assert.Equal(expected, NumberWords.For(culture, n));

    [Theory]
    [InlineData("en", 11, "11")]
    [InlineData("es", -1, "-1")]
    [InlineData("ar", 3, "3")]
    public void Anything_else_falls_back_to_digits(string culture, int n, string expected) =>
        Assert.Equal(expected, NumberWords.For(culture, n));
}
