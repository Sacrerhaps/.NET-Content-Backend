using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Pages.Admin;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The inbox: messages are listed, marked read and deleted, and visitor text is
/// printed encoded.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminMessagesTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        return client;
    }

    private async Task<int> AddMessageAsync(string email, string message, string kind = "contact")
    {
        var id = 0;
        await Factory.RunDbAsync(async db =>
        {
            var row = new FormSubmission { Kind = kind, Name = "Inbox Tester", Email = email, Message = message };
            db.FormSubmissions.Add(row);
            await db.SaveChangesAsync();
            id = row.Id;
        });
        return id;
    }

    [Fact]
    public async Task A_message_can_be_marked_read_and_deleted()
    {
        using var admin = await AdminAsync();
        var email = $"inbox-{Guid.NewGuid():N}@example.test";
        var id = await AddMessageAsync(email, "Please call me back.");

        Assert.Contains(email, await admin.GetStringAsync("/admin/messages"), StringComparison.Ordinal);

        var token = await admin.GetAntiforgeryTokenAsync("/admin/messages");
        await admin.PostFormAsync("/admin/messages?handler=ToggleRead", token, [new("id", id.Inv())]);
        await Factory.RunDbAsync(async db => Assert.True((await db.FormSubmissions.FindAsync(id))!.IsRead));

        token = await admin.GetAntiforgeryTokenAsync("/admin/messages");
        await admin.PostFormAsync("/admin/messages?handler=Delete", token, [new("id", id.Inv())]);
        await Factory.RunDbAsync(async db => Assert.Null(await db.FormSubmissions.FindAsync(id)));
    }

    [Fact]
    public async Task Visitor_text_is_encoded_in_the_inbox()
    {
        using var admin = await AdminAsync();
        var email = $"xss-{Guid.NewGuid():N}@example.test";
        var id = await AddMessageAsync(email, "<script>alert(1)</script>");
        try
        {
            var html = await admin.GetStringAsync("/admin/messages");
            Assert.DoesNotContain("<script>alert(1)</script>", html, StringComparison.Ordinal);
            Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html, StringComparison.Ordinal);
        }
        finally
        {
            await Factory.RunDbAsync(db => db.FormSubmissions.Where(m => m.Id == id).ExecuteDeleteAsync());
        }
    }

    [Fact]
    public void A_long_message_is_cut_to_a_hundred_words_for_the_list()
    {
        var words = string.Join(' ', Enumerable.Range(1, 130).Select(i => $"w{i}"));
        var (text, truncated) = MessagesModel.BuildPreview(words);

        Assert.True(truncated);
        Assert.EndsWith("w100", text, StringComparison.Ordinal);

        var (shortText, shortTruncated) = MessagesModel.BuildPreview("just a few words  \n\n ");
        Assert.False(shortTruncated);
        Assert.Equal("just a few words", shortText);
    }

    [Fact]
    public void The_reply_link_keeps_the_at_sign_and_escapes_the_rest()
    {
        var link = MessagesModel.ReplyMailto(new FormSubmission { Email = "a.b+c@example.test", Kind = "quote" });

        Assert.StartsWith("mailto:a.b%2Bc@example.test?subject=", link, StringComparison.Ordinal);
        Assert.Contains("quote%20request", link, StringComparison.Ordinal);
    }
}
