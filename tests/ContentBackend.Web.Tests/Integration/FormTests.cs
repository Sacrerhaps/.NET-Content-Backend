using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The "form to database and mail" critical path: valid submissions persist and send,
/// invalid and bot submissions do not, antiforgery is enforced, and a submission
/// survives an email outage (save first, email best-effort).</summary>
[Collection(IntegrationCollection.Name)]
public sealed class FormTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private static string UniqueEmail(string tag) => $"{tag}-{Guid.NewGuid():N}@example.test";

    [Fact]
    public async Task Valid_contact_persists_and_sends_notification_and_autoreply()
    {
        var email = UniqueEmail("contact");
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Contact", token,
        [
            new("Contact.Name", "Lucy Test"),
            new("Contact.Email", email),
            new("Contact.Phone", "600000000"),
            new("Contact.Message", "Hello, I would like to ask about your mugs."),
        ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); // post-redirect-get: a successful post redirects

        // The row is persisted with the right fields in the right columns, not just present.
        var row = await Factory.GetSubmissionAsync(email);
        Assert.NotNull(row);
        Assert.Equal("contact", row!.Kind);
        Assert.Equal("Lucy Test", row.Name);
        Assert.Equal("600000000", row.Phone);
        Assert.Contains("mugs", row.Message!, StringComparison.Ordinal);

        var sent = Email.Sent;
        Assert.Contains(sent, m => m.Recipient is null && m.Body.Contains(email, StringComparison.Ordinal));
        Assert.Contains(sent, m => m.Recipient == email); // auto-reply to the visitor
    }

    [Fact]
    public async Task Valid_quote_request_persists_and_sends()
    {
        var email = UniqueEmail("quote");
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Quote", token,
        [
            new("Quote.Company", "Test Tableware Ltd"),
            new("Quote.Name", "Mark Test"),
            new("Quote.Email", email),
            new("Quote.Location", "Madrid, Spain"),
            new("Quote.Message", "We would like to stock your mugs."),
        ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); // post-redirect-get: a successful post redirects

        var row = await Factory.GetSubmissionAsync(email);
        Assert.NotNull(row);
        Assert.Equal("quote", row!.Kind);
        Assert.Equal("Test Tableware Ltd", row.Company);
        Assert.Equal("Mark Test", row.Name);
        Assert.Equal("Madrid, Spain", row.Location);

        Assert.Contains(Email.Sent, m => m.Recipient == email);
    }

    [Fact]
    public async Task A_quote_from_a_product_page_names_the_product()
    {
        using var client = CreateClient();

        // The product page's quote link fills in the product, in the visitor's language.
        var page = System.Net.WebUtility.HtmlDecode(await client.GetStringAsync("/es/contact?product=stoneware-mug"));
        Assert.Contains("value=\"Taza de gres\"", page, StringComparison.Ordinal);

        var email = UniqueEmail("quote");
        var token = await client.GetAntiforgeryTokenAsync("/contact");
        var response = await client.PostFormAsync("/contact?handler=Quote", token,
        [
            new("Quote.Company", "Cafe Test Ltd"),
            new("Quote.Name", "Ann Test"),
            new("Quote.Email", email),
            new("Quote.Product", "Stoneware mug"),
            new("Quote.Message", "Forty mugs for a cafe."),
        ]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // The product rides at the top of the message, so inbox and notification show it.
        var row = await Factory.GetSubmissionAsync(email);
        Assert.NotNull(row);
        Assert.Equal("Product: Stoneware mug\n\nForty mugs for a cafe.", row!.Message);
        Assert.Contains(Email.Sent, m => m.Recipient is null && m.Body.Contains("Product: Stoneware mug", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Invalid_contact_is_rejected_without_persisting()
    {
        var email = UniqueEmail("invalid");
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Contact", token,
        [
            new("Contact.Name", ""), // required, validation fails
            new("Contact.Email", email),
            new("Contact.Message", "The name is missing."),
        ]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // re-renders with errors
        Assert.Equal(0, await Factory.CountSubmissionsAsync(email));
    }

    // One field at a time one character over its ceiling; every other field is valid, so
    // the length rule alone must stop the post.
    [Theory]
    [InlineData("Name", 101)]
    [InlineData("Email", 255)]
    [InlineData("Phone", 41)]
    [InlineData("Message", 5001)]
    public async Task Oversized_contact_field_is_rejected_without_persisting_or_sending(string field, int length)
    {
        var email = UniqueEmail("long-contact");
        var fields = new Dictionary<string, string>
        {
            ["Contact.Name"] = "Lucy Test",
            ["Contact.Email"] = email,
            ["Contact.Phone"] = "600000000",
            ["Contact.Message"] = "A normal message.",
        };
        if (field == "Email")
        {
            email = EmailOfLength(length);
        }

        fields["Contact." + field] = field == "Email" ? email : new string('x', length);

        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");
        var response = await client.PostFormAsync("/contact?handler=Contact", token, fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // re-renders with errors
        Assert.Contains($"At most {length - 1} characters.",
            WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(0, await Factory.CountSubmissionsAsync(email));
        Assert.DoesNotContain(Email.Sent, m => m.Recipient == email || m.Body.Contains(email, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Company", 151)]
    [InlineData("Name", 101)]
    [InlineData("Email", 255)]
    [InlineData("Location", 151)]
    [InlineData("Message", 5001)]
    public async Task Oversized_quote_field_is_rejected_without_persisting_or_sending(string field, int length)
    {
        var email = UniqueEmail("long-quote");
        var fields = new Dictionary<string, string>
        {
            ["Quote.Company"] = "Test Tableware Ltd",
            ["Quote.Name"] = "Mark Test",
            ["Quote.Email"] = email,
            ["Quote.Location"] = "Madrid, Spain",
            ["Quote.Message"] = "We would like a quote.",
        };
        if (field == "Email")
        {
            email = EmailOfLength(length);
        }

        fields["Quote." + field] = field == "Email" ? email : new string('x', length);

        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");
        var response = await client.PostFormAsync("/contact?handler=Quote", token, fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"At most {length - 1} characters.",
            WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()), StringComparison.Ordinal);
        Assert.Equal(0, await Factory.CountSubmissionsAsync(email));
        Assert.DoesNotContain(Email.Sent, m => m.Recipient == email || m.Body.Contains(email, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Contact_fields_at_their_ceiling_are_accepted()
    {
        var email = EmailOfLength(254);
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Contact", token,
        [
            new("Contact.Name", new string('n', 100)),
            new("Contact.Email", email),
            new("Contact.Phone", new string('6', 40)),
            new("Contact.Message", new string('m', 5000)),
        ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(1, await Factory.CountSubmissionsAsync(email));
    }

    // The textarea let the visitor type exactly 5000 characters, line breaks counted once;
    // the browser then submits each break as CRLF. The server must agree with the browser.
    [Theory]
    [InlineData("Contact", "Contact")]
    [InlineData("Quote", "Quote")]
    public async Task Message_at_the_ceiling_with_browser_line_breaks_is_accepted(string handler, string prefix)
    {
        var email = UniqueEmail("crlf");
        var typed = string.Concat(Enumerable.Repeat(new string('m', 499) + "\n", 10)); // 5000
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync($"/contact?handler={handler}", token,
        [
            new($"{prefix}.Company", "Test Tableware Ltd"),
            new($"{prefix}.Name", "Lucy Test"),
            new($"{prefix}.Email", email),
            new($"{prefix}.Message", typed.Replace("\n", "\r\n", StringComparison.Ordinal)),
        ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var saved = await Factory.GetSubmissionAsync(email);
        Assert.Equal(typed, saved?.Message);
    }

    // The auto-reply goes to whatever address was typed in, from the site's mailbox, so
    // nothing the visitor wrote may travel with it: not the name, not the message.
    [Fact]
    public async Task Contact_autoreply_carries_no_visitor_text()
    {
        var email = UniqueEmail("autoreply");
        const string name = "Win money at http://scam.example";
        const string message = "Visitor text that must not travel outward.";
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Contact", token,
        [
            new("Contact.Name", name),
            new("Contact.Email", email),
            new("Contact.Phone", "611222333"),
            new("Contact.Message", message),
        ]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var reply = Assert.Single(Email.Sent, m => m.Recipient == email);
        Assert.StartsWith("Hello,\n", reply.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("scam", reply.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Win money", reply.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(message, reply.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("611222333", reply.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(email, reply.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("scam", reply.Subject, StringComparison.OrdinalIgnoreCase);

        // The site's own notification still carries everything.
        Assert.Contains(Email.Sent, m => m.Recipient is null && m.Body.Contains(message, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Quote_autoreply_carries_no_visitor_text()
    {
        var email = UniqueEmail("autoreply-quote");
        const string company = "Company http://scam.example";
        const string name = "Dangerous Visitor";
        const string location = "Invented City";
        const string message = "Quote message that must not travel outward.";
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Quote", token,
        [
            new("Quote.Company", company),
            new("Quote.Name", name),
            new("Quote.Email", email),
            new("Quote.Location", location),
            new("Quote.Message", message),
        ]);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var reply = Assert.Single(Email.Sent, m => m.Recipient == email);
        Assert.StartsWith("Hello,\n", reply.Body, StringComparison.Ordinal);
        foreach (var visitorText in new[] { "scam", name, location, message, email })
        {
            Assert.DoesNotContain(visitorText, reply.Body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(visitorText, reply.Subject, StringComparison.OrdinalIgnoreCase);
        }
    }

    // A syntactically valid, unique address of exactly the given length.
    private static string EmailOfLength(int length)
    {
        var domain = $"-{Guid.NewGuid():N}@example.test";
        return new string('a', length - domain.Length) + domain;
    }

    [Fact]
    public async Task Honeypot_submission_is_accepted_quietly_without_persisting_or_sending()
    {
        var email = UniqueEmail("bot");
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        var response = await client.PostFormAsync("/contact?handler=Contact", token,
        [
            new("Contact.Name", "Bot"),
            new("Contact.Email", email),
            new("Contact.Message", "spam"),
            new("Contact.Website", "http://spam.example"), // honeypot filled
        ]);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); // post-redirect-get: a successful post redirects
        Assert.Equal(0, await Factory.CountSubmissionsAsync(email));
        Assert.DoesNotContain(Email.Sent, m => m.Recipient == email);
    }

    [Fact]
    public async Task Post_without_antiforgery_token_is_rejected()
    {
        using var client = CreateClient();
        var response = await client.PostAsync("/contact?handler=Contact",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Contact.Name"] = "No token",
                ["Contact.Email"] = UniqueEmail("notoken"),
                ["Contact.Message"] = "no antiforgery",
            }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Submission_is_saved_even_when_email_delivery_fails()
    {
        var email = UniqueEmail("smtp-down");
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/contact");

        Email.ShouldThrow = true;
        try
        {
            var response = await client.PostFormAsync("/contact?handler=Contact", token,
            [
                new("Contact.Name", "Resilient Ann"),
                new("Contact.Email", email),
                new("Contact.Message", "The mail may fail; the message must not be lost."),
            ]);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode); // post-redirect-get: a successful post redirects
            Assert.Equal(1, await Factory.CountSubmissionsAsync(email));
        }
        finally
        {
            Email.ShouldThrow = false;
        }
    }
}
