using System.Net;
using ContentBackend.Web.Data;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The page screens: layouts and what each one requires, publishing with a
/// placement, and the footer and menu links that follow from it.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminPageTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        return client;
    }

    private static List<KeyValuePair<string, string>> Form(string title, string slug, string template, string placement, bool published,
        string image = "", string banner = "") =>
    [
        new("Input.Id", "0"),
        new("Input.Title", title),
        new("Input.Slug", slug),
        new("Input.Template", template),
        new("Input.Lead", "A lead line."),
        new("Input.Body", "First paragraph.\n\n## Step one\nText of step one."),
        new("Input.Image", image),
        new("Input.Banner", banner),
        new("Input.Placement", placement),
        new("Input.NavOrder", "0"),
        new("Input.IsPublished", published ? "true" : "false"),
    ];

    private async Task DeleteAsync(string slug) =>
        await Factory.RunDbAsync(db => db.ContentPages.Where(p => p.Slug == slug).ExecuteDeleteAsync());

    [Fact]
    public async Task A_page_in_the_menu_is_published_linked_and_listed_in_the_sitemap()
    {
        using var admin = await AdminAsync();
        var slug = $"menu-{Guid.NewGuid():N}"[..16];
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/pages/edit");
            var save = await admin.PostFormAsync("/admin/pages/edit", token,
                Form("Menu Test Page", slug, PageTemplates.Plain, PagePlacements.Menu, published: true));
            Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);

            using var visitor = CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/p/{slug}")).StatusCode);

            var home = await visitor.GetStringAsync("/");
            Assert.Contains($"class=\"site-nav__link\" href=\"/p/{slug}\"", home, StringComparison.Ordinal);
            Assert.Contains($"/p/{slug}<", await visitor.GetStringAsync("/sitemap.xml"), StringComparison.Ordinal);
        }
        finally
        {
            await DeleteAsync(slug);
        }
    }

    [Fact]
    public async Task A_hidden_placement_is_live_but_linked_from_nowhere_and_a_draft_is_not_live()
    {
        using var admin = await AdminAsync();
        var hidden = $"hid-{Guid.NewGuid():N}"[..16];
        var draft = $"drf-{Guid.NewGuid():N}"[..16];
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/pages/edit");
            await admin.PostFormAsync("/admin/pages/edit", token, Form("Hidden Link Page", hidden, PageTemplates.Plain, PagePlacements.Hidden, true));
            token = await admin.GetAntiforgeryTokenAsync("/admin/pages/edit");
            await admin.PostFormAsync("/admin/pages/edit", token, Form("Draft Page", draft, PageTemplates.Plain, PagePlacements.Footer, false));

            using var visitor = CreateClient();
            Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/p/{hidden}")).StatusCode);
            Assert.DoesNotContain($"/p/{hidden}\"", await visitor.GetStringAsync("/"), StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/p/{draft}")).StatusCode);
        }
        finally
        {
            await DeleteAsync(hidden);
            await DeleteAsync(draft);
        }
    }

    [Theory]
    [InlineData(PageTemplates.Split, "cover", "This layout requires a cover image")]
    [InlineData(PageTemplates.Compare, "banner", "This layout requires a second image")]
    public async Task A_layout_that_needs_images_refuses_to_save_without_them(string template, string missing, string message)
    {
        using var admin = await AdminAsync();
        var slug = $"req-{Guid.NewGuid():N}"[..16];

        // Split needs the cover; compare needs both, and here only the cover is given.
        var token = await admin.GetAntiforgeryTokenAsync("/admin/pages/edit");
        var fields = Form("Needs Images", slug, template, PagePlacements.Footer, true,
            image: missing == "cover" ? "" : "/img/cover.png");
        var response = await admin.PostFormAsync("/admin/pages/edit", token, fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(message, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await Factory.RunDbAsync(async db => Assert.False(await db.ContentPages.AnyAsync(p => p.Slug == slug)));
    }

    [Theory]
    [InlineData(PageTemplates.Standard, "")]
    [InlineData(PageTemplates.WideCover, "/img/about.png")]
    [InlineData(PageTemplates.Plain, "")]
    [InlineData(PageTemplates.Steps, "/img/cover.png")]
    [InlineData(PageTemplates.Split, "/img/cover.png")]
    [InlineData(PageTemplates.Compare, "/img/cover.png")]
    public async Task Every_layout_renders_a_saved_page(string template, string image)
    {
        using var admin = await AdminAsync();
        var slug = $"lay-{Guid.NewGuid():N}"[..16];
        try
        {
            var token = await admin.GetAntiforgeryTokenAsync("/admin/pages/edit");
            var save = await admin.PostFormAsync("/admin/pages/edit", token,
                Form("Layout Test", slug, template, PagePlacements.Hidden, true, image, banner: "/img/banner.png"));
            Assert.Equal(HttpStatusCode.Redirect, save.StatusCode);

            using var visitor = CreateClient();
            var response = await visitor.GetAsync($"/p/{slug}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains("Layout Test", html, StringComparison.Ordinal);
            Assert.Contains("Step one", html, StringComparison.Ordinal);
        }
        finally
        {
            await DeleteAsync(slug);
        }
    }

    [Fact]
    public async Task A_page_can_be_unpublished_and_deleted_from_the_list()
    {
        using var admin = await AdminAsync();
        var slug = $"del-{Guid.NewGuid():N}"[..16];
        var token = await admin.GetAntiforgeryTokenAsync("/admin/pages/edit");
        await admin.PostFormAsync("/admin/pages/edit", token, Form("Delete Me", slug, PageTemplates.Plain, PagePlacements.Footer, true));
        var id = 0;
        await Factory.RunDbAsync(async db => id = (await db.ContentPages.SingleAsync(p => p.Slug == slug)).Id);

        token = await admin.GetAntiforgeryTokenAsync("/admin/pages");
        await admin.PostFormAsync("/admin/pages?handler=TogglePublish", token, [new("id", id.Inv())]);
        using var visitor = CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/p/{slug}")).StatusCode);

        token = await admin.GetAntiforgeryTokenAsync("/admin/pages");
        await admin.PostFormAsync("/admin/pages?handler=Delete", token, [new("id", id.Inv())]);
        await Factory.RunDbAsync(async db => Assert.False(await db.ContentPages.AnyAsync(p => p.Slug == slug)));
    }
}
