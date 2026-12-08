using System.Net;
using ContentBackend.Web.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ContentBackend.Web.Tests.Integration;

/// <summary>The product screens: create, edit, publish, delete, and the checks around the slug.</summary>
[Collection(IntegrationCollection.Name)]
public sealed class AdminProductTests(IntegrationFixture fixture) : IntegrationTestBase(fixture)
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = CreateClient();
        await client.LoginAsync(ContentBackendAppFactory.AdminEmail, ContentBackendAppFactory.AdminPassword);
        return client;
    }

    private static List<KeyValuePair<string, string>> Form(string name, string slug = "", string published = "true") =>
    [
        new("Input.Id", "0"),
        new("Input.Name", name),
        new("Input.Slug", slug),
        new("Input.Category", "Test category"),
        new("Input.Tagline", "Test tagline"),
        new("Input.Description", "Test description"),
        new("Input.Facts", "Colour: Blue"),
        new("Input.SortOrder", "50"),
        new("Input.IsPublished", published),
    ];

    [Fact]
    public async Task A_product_can_be_created_published_hidden_and_deleted()
    {
        using var admin = await AdminAsync();
        var slug = $"crud-{Guid.NewGuid():N}"[..20];
        var token = await admin.GetAntiforgeryTokenAsync("/admin/products/edit");

        var create = await admin.PostFormAsync("/admin/products/edit", token, Form("Crud Test Product", slug));
        Assert.Equal(HttpStatusCode.Redirect, create.StatusCode);
        Assert.Contains("/admin/products", create.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);

        using var visitor = CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync($"/products/{slug}")).StatusCode);
        Assert.Contains("Crud Test Product", await admin.GetStringAsync("/admin/products"), StringComparison.Ordinal);

        var id = 0;
        await Factory.RunDbAsync(async db => id = (await db.Products.SingleAsync(p => p.Slug == slug)).Id);

        // Hide it: the public page disappears.
        token = await admin.GetAntiforgeryTokenAsync("/admin/products");
        await admin.PostFormAsync("/admin/products?handler=TogglePublish", token, [new("id", id.Inv())]);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync($"/products/{slug}")).StatusCode);

        // Delete it.
        token = await admin.GetAntiforgeryTokenAsync("/admin/products");
        await admin.PostFormAsync("/admin/products?handler=Delete", token, [new("id", id.Inv())]);
        await Factory.RunDbAsync(async db => Assert.False(await db.Products.AnyAsync(p => p.Slug == slug)));
    }

    [Fact]
    public async Task The_slug_is_built_from_the_name_and_a_duplicate_is_refused()
    {
        using var admin = await AdminAsync();
        var name = $"Slug Test {Guid.NewGuid():N}"[..16];
        var expected = ContentBackend.Web.Infrastructure.Slug.From(name);
        var token = await admin.GetAntiforgeryTokenAsync("/admin/products/edit");

        var first = await admin.PostFormAsync("/admin/products/edit", token, Form(name));
        Assert.Equal(HttpStatusCode.Redirect, first.StatusCode);
        await Factory.RunDbAsync(async db => Assert.True(await db.Products.AnyAsync(p => p.Slug == expected)));

        // The same name again would give the same slug: the form comes back with the error.
        token = await admin.GetAntiforgeryTokenAsync("/admin/products/edit");
        var second = await admin.PostFormAsync("/admin/products/edit", token, Form(name));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Contains("already in use", await second.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        await Factory.RunDbAsync(async db => Assert.Equal(1, await db.Products.CountAsync(p => p.Slug == expected)));

        await Factory.RunDbAsync(db => db.Products.Where(p => p.Slug == expected).ExecuteDeleteAsync());
    }

    [Fact]
    public async Task A_product_without_a_name_is_refused()
    {
        using var admin = await AdminAsync();
        var token = await admin.GetAntiforgeryTokenAsync("/admin/products/edit");
        var response = await admin.PostFormAsync("/admin/products/edit", token, Form(""));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The name is required.", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Editing_a_product_that_was_deleted_meanwhile_keeps_the_text_and_adds_it_as_new()
    {
        using var admin = await AdminAsync();
        var slug = $"ghost-{Guid.NewGuid():N}"[..20];
        var token = await admin.GetAntiforgeryTokenAsync("/admin/products/edit");
        var fields = Form("Ghost Product", slug);
        fields[0] = new("Input.Id", "999999"); // an id that no longer exists

        var response = await admin.PostFormAsync("/admin/products/edit", token, fields);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("no longer exists", html, StringComparison.Ordinal);
        Assert.Contains("Ghost Product", html, StringComparison.Ordinal);
        await Factory.RunDbAsync(async db => Assert.False(await db.Products.AnyAsync(p => p.Slug == slug)));
    }
}
