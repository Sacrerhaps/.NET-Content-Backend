using ContentBackend.Web.Services;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

public sealed class EmailOptionsTests
{
    [Fact]
    public void Direct_delivery_does_not_depend_on_the_form_notification_recipient()
    {
        var options = new EmailOptions { Host = "smtp.example.test", From = "site@example.test" };

        Assert.True(options.IsDeliveryConfigured);
        Assert.False(options.IsNotificationConfigured);
    }

    [Fact]
    public void Form_notifications_require_their_own_recipient()
    {
        var options = new EmailOptions
        {
            Host = "smtp.example.test",
            From = "site@example.test",
            To = "owner@example.test",
        };

        Assert.True(options.IsDeliveryConfigured);
        Assert.True(options.IsNotificationConfigured);
        Assert.True(options.IsConfigured);
    }
}
