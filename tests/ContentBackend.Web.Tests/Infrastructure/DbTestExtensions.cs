using System.Text;
using ContentBackend.Web.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>Helpers that reach into the running app's services to arrange test data.</summary>
public static class DbTestExtensions
{
    /// <summary>Runs an action against a fresh request-scoped <see cref="ApplicationDbContext"/>.</summary>
    public static async Task RunDbAsync(this ContentBackendAppFactory factory, Func<ApplicationDbContext, Task> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await action(db);
    }

    /// <summary>Creates a user with the given roles if it does not already exist.</summary>
    public static async Task CreateUserAsync(this ContentBackendAppFactory factory, string email, string password, params string[] roles)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(email) is not null)
        {
            return;
        }

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException("Could not create test user: " +
                string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        foreach (var role in roles)
        {
            await users.AddToRoleAsync(user, role);
        }
    }

    /// <summary>Generates the Base64Url reset code that <c>/admin/reset</c> expects for a user.</summary>
    public static async Task<string> GeneratePasswordResetCodeAsync(this ContentBackendAppFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"No user {email}.");
        var token = await users.GeneratePasswordResetTokenAsync(user);
        return WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
    }

    /// <summary>The value a placeholder slot text starts with, so it can be told apart and removed.</summary>
    public const string PlaceholderPrefix = "test-open:";

    /// <summary>
    /// Opens a language to visitors the way an editor would: by filling in every fixed-page
    /// text it still lacks (LanguageCoverage). The texts are placeholders that
    /// <see cref="CloseLanguageAsync"/> removes again; texts already written in code or
    /// saved by another test are left alone.
    /// </summary>
    public static async Task OpenLanguageAsync(this ContentBackendAppFactory factory, string culture)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var settings = scope.ServiceProvider.GetRequiredService<ContentBackend.Web.Services.SiteSettingsService>();
        var missing = await settings.MissingTextAsync(culture) ?? throw new InvalidOperationException("Slot texts could not be read.");
        foreach (var (page, slot) in missing)
        {
            db.SectionContents.Add(new SectionContent { PageKey = page, SlotKey = slot, Culture = culture, Value = $"{PlaceholderPrefix} {page}.{slot}" });
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Removes the placeholders <see cref="OpenLanguageAsync"/> added, closing the language again.</summary>
    public static async Task CloseLanguageAsync(this ContentBackendAppFactory factory, string culture)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.SectionContents
            .Where(s => s.Culture == culture && s.Value != null && s.Value.StartsWith(PlaceholderPrefix))
            .ExecuteDeleteAsync();
    }

    /// <summary>Upserts a site setting (used to toggle maintenance mode).</summary>
    public static async Task SetSettingAsync(this ContentBackendAppFactory factory, string key, string? value)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var setting = await db.SiteSettings.FirstOrDefaultAsync(s => s.Key == key);
        if (setting is null)
        {
            db.SiteSettings.Add(new SiteSetting { Key = key, Value = value });
        }
        else
        {
            setting.Value = value;
        }

        await db.SaveChangesAsync();
    }

    /// <summary>Counts form submissions with a given email (used to assert save/no-save).</summary>
    public static async Task<int> CountSubmissionsAsync(this ContentBackendAppFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.FormSubmissions.CountAsync(s => s.Email == email);
    }

    /// <summary>Returns the persisted submission for an email (to assert the field mapping).</summary>
    public static async Task<FormSubmission?> GetSubmissionAsync(this ContentBackendAppFactory factory, string email)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.FormSubmissions.AsNoTracking().FirstOrDefaultAsync(s => s.Email == email);
    }

    /// <summary>Inserts a product with a known publish state.</summary>
    public static Task CreateProductAsync(this ContentBackendAppFactory factory, string slug, string name, bool published) =>
        factory.RunDbAsync(async db =>
        {
            if (!await db.Products.AnyAsync(p => p.Slug == slug))
            {
                db.Products.Add(new Product
                {
                    Slug = slug, Name = name, Category = "Category", Tagline = "Tagline",
                    Description = "Test description", Facts = "Label: Value", IsPublished = published,
                });
                await db.SaveChangesAsync();
            }
        });
}
