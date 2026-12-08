using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>Uploads, and the guard that stops a delete from silently breaking a page.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminMediaTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        return client;
    }

    private async Task<MediaFile> UploadAsync(HttpClient admin, string name)
    {
        var token = await admin.GetAntiforgeryTokenAsync("/admin/media");
        var response = await admin.PostFileAsync("/admin/media?handler=Upload", token, "Upload", name, UploadTestExtensions.TinyPng);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        MediaFile? saved = null;
        await Factory.RunDbAsync(async db => saved = await db.Media.AsNoTracking().SingleAsync(m => m.OriginalName == name));
        return saved!;
    }

    [Fact]
    public async Task An_upload_is_stored_listed_served_and_deleted()
    {
        using var admin = await AdminAsync();
        var name = $"upload-{Guid.NewGuid():N}.png";
        var media = await UploadAsync(admin, name);

        Assert.StartsWith("/media/", media.Url, StringComparison.Ordinal);
        Assert.Contains(name, await admin.GetStringAsync("/admin/media"), StringComparison.Ordinal);

        using var visitor = CreateClient();
        var served = await visitor.GetAsync(media.Url);
        Assert.Equal(HttpStatusCode.OK, served.StatusCode);
        Assert.Equal(UploadTestExtensions.TinyPng.Length, (await served.Content.ReadAsByteArrayAsync()).Length);

        var token = await admin.GetAntiforgeryTokenAsync("/admin/media");
        await admin.PostFormAsync("/admin/media?handler=Delete", token, [new("id", media.Id.Inv())]);
        await Factory.RunDbAsync(async db => Assert.False(await db.Media.AnyAsync(m => m.Id == media.Id)));
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(media.Url)).StatusCode);
    }

    [Fact]
    public async Task A_file_that_is_not_an_image_is_refused()
    {
        using var admin = await AdminAsync();
        var token = await admin.GetAntiforgeryTokenAsync("/admin/media");
        var response = await admin.PostFileAsync("/admin/media?handler=Upload", token, "Upload", "notes.txt",
            "plain text"u8.ToArray(), "text/plain");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Only images can be uploaded", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_file_in_use_is_not_deleted_until_the_warning_is_confirmed()
    {
        using var admin = await AdminAsync();
        var name = $"inuse-{Guid.NewGuid():N}.png";
        var media = await UploadAsync(admin, name);
        var slug = $"media-{Guid.NewGuid():N}"[..18];
        await Factory.RunDbAsync(async db =>
        {
            db.ContentPages.Add(new ContentBackend.Web.Data.Page
            {
                Slug = slug, Title = "Uses the upload", Body = $"Text\n[image: {media.Url}]", IsPublished = true,
            });
            await db.SaveChangesAsync();
        });
        try
        {
            // The plain delete is refused and redirects to the warning.
            var token = await admin.GetAntiforgeryTokenAsync("/admin/media");
            var refused = await admin.PostFormAsync("/admin/media?handler=Delete", token, [new("id", media.Id.Inv())]);
            Assert.Equal(HttpStatusCode.Redirect, refused.StatusCode);
            Assert.Contains("#delete-warning", refused.Headers.Location!.ToString(), StringComparison.Ordinal);
            await Factory.RunDbAsync(async db => Assert.True(await db.Media.AnyAsync(m => m.Id == media.Id)));

            // The warning names the page that would break.
            var warning = await admin.GetStringAsync("/admin/media");
            Assert.Contains("Page: Uses the upload", warning, StringComparison.Ordinal);

            // Forcing it deletes the file.
            token = await admin.GetAntiforgeryTokenAsync("/admin/media");
            await admin.PostFormAsync("/admin/media?handler=Delete", token, [new("id", media.Id.Inv()), new("force", "true")]);
            await Factory.RunDbAsync(async db => Assert.False(await db.Media.AnyAsync(m => m.Id == media.Id)));
        }
        finally
        {
            await Factory.RunDbAsync(async db =>
            {
                await db.ContentPages.Where(p => p.Slug == slug).ExecuteDeleteAsync();
                await db.Media.Where(m => m.Id == media.Id).ExecuteDeleteAsync();
            });
        }
    }

    [Fact]
    public async Task The_inline_upload_handler_answers_with_json_the_picker_can_use()
    {
        using var admin = await AdminAsync();
        var name = $"inline-{Guid.NewGuid():N}.png";
        var token = await admin.GetAntiforgeryTokenAsync("/admin/products/edit");
        var response = await admin.PostFileAsync("/admin/products/edit?handler=UploadImage", token, "file", name, UploadTestExtensions.TinyPng);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"ok\":true", json, StringComparison.Ordinal);
        Assert.Contains("/media/", json, StringComparison.Ordinal);

        await Factory.RunDbAsync(db => db.Media.Where(m => m.OriginalName == name).ExecuteDeleteAsync());
    }
}
