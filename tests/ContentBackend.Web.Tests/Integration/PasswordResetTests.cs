using System.Net;
using System.Text.RegularExpressions;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>Password recovery: "forgot" is enumeration-safe and emails a link to real
/// accounts only; "reset" consumes the link and sets a new working password.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class PasswordResetTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task Forgot_emails_a_link_for_a_real_account()
    {
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/admin/forgot");

        var response = await client.PostFormAsync("/admin/forgot", token,
            [new("Input.Email", ContentBackendAppFactory.AdminEmail)]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Email.Sent, m =>
            m.Recipient == ContentBackendAppFactory.AdminEmail &&
            m.Subject.Contains("password reset", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task International_address_receives_and_consumes_its_reset_link()
    {
        const string email = "zoë-reset@example.test";
        const string oldPassword = "Unicode-Old-11!";
        const string newPassword = "Unicode-New-99!";
        await Factory.CreateUserAsync(email, oldPassword);

        using var client = CreateClient();
        var forgotToken = await client.GetAntiforgeryTokenAsync("/admin/forgot");
        var forgot = await client.PostFormAsync("/admin/forgot", forgotToken, [new("Input.Email", email)]);
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        var message = Email.Sent.LastOrDefault(item => item.Recipient == email);
        Assert.NotNull(message);
        var url = Regex.Match(message!.Body, @"https?://\S+").Value;
        var query = QueryHelpers.ParseQuery(new Uri(url).Query);
        var resetToken = await client.GetAntiforgeryTokenAsync(url);
        var reset = await client.PostFormAsync("/admin/reset", resetToken,
        [
            new("Input.Email", query["email"].ToString()),
            new("Input.Code", query["code"].ToString()),
            new("Input.Password", newPassword),
            new("Input.ConfirmPassword", newPassword),
        ]);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        using var login = CreateClient();
        Assert.Equal(HttpStatusCode.Found, (await login.LoginAsync(email, newPassword)).StatusCode);
    }

    [Fact]
    public async Task Forgot_reveals_nothing_for_an_unknown_account()
    {
        const string unknown = "nobody-unknown@example.test";
        using var client = CreateClient();
        var token = await client.GetAntiforgeryTokenAsync("/admin/forgot");

        var response = await client.PostFormAsync("/admin/forgot", token, [new("Input.Email", unknown)]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // same outcome as a real account
        Assert.DoesNotContain(Email.Sent, m => m.Recipient == unknown);
    }

    [Fact]
    public async Task Reset_link_sets_a_new_working_password()
    {
        const string email = "reset-target@example.test";
        const string oldPassword = "OldReset-Pass-11!";
        const string newPassword = "NewReset-Pass-99!";
        await Factory.CreateUserAsync(email, oldPassword);
        var code = await Factory.GeneratePasswordResetCodeAsync(email);

        using var client = CreateClient();
        var pageUrl = $"/admin/reset?email={Uri.EscapeDataString(email)}&code={Uri.EscapeDataString(code)}";
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(pageUrl)).StatusCode);

        var token = await client.GetAntiforgeryTokenAsync(pageUrl);
        var response = await client.PostFormAsync("/admin/reset", token,
        [
            new("Input.Email", email),
            new("Input.Code", code),
            new("Input.Password", newPassword),
            new("Input.ConfirmPassword", newPassword),
        ]);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // The new password now authenticates; the old one no longer does.
        using var newClient = CreateClient();
        Assert.Equal(HttpStatusCode.Found, (await newClient.LoginAsync(email, newPassword)).StatusCode);

        using var oldClient = CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await oldClient.LoginAsync(email, oldPassword)).StatusCode); // stays on page = failed
    }

    [Fact]
    public async Task Forgot_response_is_identical_for_known_and_unknown_accounts()
    {
        using var known = CreateClient();
        var knownToken = await known.GetAntiforgeryTokenAsync("/admin/forgot");
        var knownBody = await (await known.PostFormAsync("/admin/forgot", knownToken,
            [new("Input.Email", ContentBackendAppFactory.AdminEmail)])).Content.ReadAsStringAsync();

        using var unknown = CreateClient();
        var unknownToken = await unknown.GetAntiforgeryTokenAsync("/admin/forgot");
        var unknownBody = await (await unknown.PostFormAsync("/admin/forgot", unknownToken,
            [new("Input.Email", "nobody-ghost@example.test")])).Content.ReadAsStringAsync();

        // The confirmation page is identical either way: it never reveals whether the
        // address is registered (the "Sent" branch has no form and echoes no input).
        Assert.Equal(knownBody, unknownBody);
    }

    [Fact]
    public async Task Emailed_reset_link_actually_resets_the_password()
    {
        const string email = "link-target@example.test";
        const string oldPassword = "LinkOld-Pass-11!";
        const string newPassword = "LinkNew-Pass-99!";
        await Factory.CreateUserAsync(email, oldPassword);

        using var client = CreateClient();
        var forgotToken = await client.GetAntiforgeryTokenAsync("/admin/forgot");
        await client.PostFormAsync("/admin/forgot", forgotToken, [new("Input.Email", email)]);

        // Follow the actual link from the email body, not a hand-built one.
        var message = Email.Sent.LastOrDefault(m => m.Recipient == email);
        Assert.NotNull(message);
        var url = Regex.Match(message!.Body, @"https?://\S+").Value;
        Assert.Contains("/admin/reset", url, StringComparison.OrdinalIgnoreCase);

        var query = QueryHelpers.ParseQuery(new Uri(url).Query);
        var resetToken = await client.GetAntiforgeryTokenAsync(url);
        var reset = await client.PostFormAsync("/admin/reset", resetToken,
        [
            new("Input.Email", query["email"].ToString()),
            new("Input.Code", query["code"].ToString()),
            new("Input.Password", newPassword),
            new("Input.ConfirmPassword", newPassword),
        ]);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        using var login = CreateClient();
        Assert.Equal(HttpStatusCode.Found, (await login.LoginAsync(email, newPassword)).StatusCode);
    }

    [Fact]
    public async Task Reset_rejects_a_tampered_code_and_leaves_the_password_unchanged()
    {
        const string email = "tamper-target@example.test";
        const string password = "TamperOld-Pass-11!";
        await Factory.CreateUserAsync(email, password);

        using var client = CreateClient();
        var pageUrl = $"/admin/reset?email={Uri.EscapeDataString(email)}&code=not-a-valid-token";
        var token = await client.GetAntiforgeryTokenAsync(pageUrl);
        var response = await client.PostFormAsync("/admin/reset", token,
        [
            new("Input.Email", email),
            new("Input.Code", "not-a-valid-token"),   // not a decodable reset token
            new("Input.Password", "Tampered-New-99!"),
            new("Input.ConfirmPassword", "Tampered-New-99!"),
        ]);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // re-renders with the generic error, not Done

        // The original password still authenticates; the tampered reset changed nothing.
        using var login = CreateClient();
        Assert.Equal(HttpStatusCode.Found, (await login.LoginAsync(email, password)).StatusCode);
    }
}
