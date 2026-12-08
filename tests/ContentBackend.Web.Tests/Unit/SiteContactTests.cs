using ContentBackend.Web.Services;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class SiteContactTests
{
    private static SiteContact With(string? phone) => new(null, phone, null, null, null, null, null, null);

    [Theory]
    [InlineData("+1 555 010 0199", "tel:+15550100199")]   // the country code keeps its plus
    [InlineData(" +1 (555)-010-0199", "tel:+15550100199")]
    [InlineData("555 010 0199", "tel:5550100199")]
    public void Phone_link_keeps_only_digits_and_the_leading_plus(string phone, string href)
    {
        Assert.Equal(href, With(phone).PhoneHref);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void No_phone_no_link(string? phone)
    {
        Assert.Null(With(phone).PhoneHref);
    }
}
