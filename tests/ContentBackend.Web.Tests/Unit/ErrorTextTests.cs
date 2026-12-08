using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Infrastructure.Localization;
using Xunit;

namespace ContentBackend.Web.Tests.Unit;

/// <summary>
/// The error page is the one screen a lost visitor is guaranteed to see, so it carries
/// its own copy in every shipped culture instead of falling back to the default language the way
/// database content does. These guard that table: a culture added to
/// <see cref="SupportedCultures"/> without copy here would regress that silently.
/// </summary>
public sealed class ErrorTextTests
{
    [Fact]
    public void Every_supported_culture_has_its_own_copy()
    {
        var english = ErrorText.For(SupportedCultures.Default, notFound: true);

        foreach (var culture in SupportedCultures.All.Where(c => c != SupportedCultures.Default))
        {
            var copy = ErrorText.For(culture, notFound: true);
            Assert.NotEqual(english.Heading, copy.Heading);
            Assert.NotEqual(english.HomeLabel, copy.HomeLabel);
        }
    }

    [Fact]
    public void A_missing_page_and_a_failure_read_differently()
    {
        // A 404 telling the visitor the site crashed would be both wrong and alarming.
        foreach (var culture in SupportedCultures.All)
        {
            var notFound = ErrorText.For(culture, notFound: true);
            var failure = ErrorText.For(culture, notFound: false);

            Assert.NotEqual(notFound.Heading, failure.Heading);
            Assert.NotEqual(notFound.Body, failure.Body);
        }
    }

    [Fact]
    public void An_unrecognised_culture_falls_back_to_the_default()
    {
        Assert.Equal(ErrorText.For("en", notFound: true), ErrorText.For("de", notFound: true));
        Assert.Equal(ErrorText.For("en", notFound: false), ErrorText.For("", notFound: false));
    }

    [Fact]
    public void No_field_is_left_blank()
    {
        foreach (var culture in SupportedCultures.All)
        {
            foreach (var copy in new[] { ErrorText.For(culture, true), ErrorText.For(culture, false) })
            {
                Assert.False(string.IsNullOrWhiteSpace(copy.Title));
                Assert.False(string.IsNullOrWhiteSpace(copy.Heading));
                Assert.False(string.IsNullOrWhiteSpace(copy.Body));
                Assert.False(string.IsNullOrWhiteSpace(copy.HomeLabel));
                Assert.False(string.IsNullOrWhiteSpace(copy.ContactLabel));
            }
        }
    }

    [Fact]
    public void Copy_uses_no_em_dashes()
    {
        foreach (var culture in SupportedCultures.All)
        {
            foreach (var copy in new[] { ErrorText.For(culture, true), ErrorText.For(culture, false) })
            {
                Assert.DoesNotContain('—', copy.Heading);
                Assert.DoesNotContain('—', copy.Body);
            }
        }
    }
}
