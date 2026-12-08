using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Data;

/// <summary>
/// Prepares the database, seeds the fixed roles, the sample content (once, on a fresh
/// database) and the first admin account. Runs once at startup. If it throws (e.g. the
/// database is not yet reachable) the process exits and the restart policy retries, so a
/// cold start eventually converges without manual steps.
/// </summary>
public static class DbSeeder
{
    /// <summary>
    /// Site setting written once the sample content question has been settled for this
    /// database. Its presence means "never seed samples again", whatever the tables hold.
    /// </summary>
    public const string SampleContentMarker = "SampleContentSeeded";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;

        var db = provider.GetRequiredService<ApplicationDbContext>();
        if (db.Database.IsRelational() && db.Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            // SQLite has no migrations here: the schema is created from the model. Used for
            // local runs and the test suite; production uses PostgreSQL migrations.
            await db.Database.EnsureCreatedAsync();
        }
        else
        {
            await db.Database.MigrateAsync();
        }

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        await SeedSampleContentAsync(db, logger);
        await SeedAdminAsync(provider.GetRequiredService<UserManager<ApplicationUser>>(), configuration, logger);
    }

    /// <summary>
    /// The sample content is a starting point for a new install, written once. A marker row
    /// records that the question is settled, so an editor who deletes every sample product
    /// does not get them back on the next restart. A database that holds content but no
    /// marker (one restored from a backup taken before the marker existed) is an existing
    /// install: it gets the marker and nothing else.
    /// </summary>
    private static async Task SeedSampleContentAsync(ApplicationDbContext db, ILogger logger)
    {
        if (await db.SiteSettings.AnyAsync(s => s.Key == SampleContentMarker))
        {
            return;
        }

        var hasContent = await db.Products.AnyAsync()
            || await db.ContentPages.AnyAsync()
            || await db.SiteSettings.AnyAsync();
        if (!hasContent)
        {
            AddSampleProducts(db);
            AddSamplePages(db);
            AddSampleSettings(db);
        }

        db.SiteSettings.Add(new SiteSetting
        {
            Key = SampleContentMarker,
            Value = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
        });

        // One SaveChanges is one transaction: the samples and their marker land together,
        // so a crash halfway cannot leave a marker without content or content without one.
        await db.SaveChangesAsync();

        if (!hasContent)
        {
            AddSampleTranslations(db);
            await db.SaveChangesAsync();
        }

        if (hasContent)
        {
            logger.LogInformation("Existing content found without the sample marker; marked it and seeded nothing.");
        }
        else
        {
            logger.LogInformation("Seeded the sample products, pages and settings.");
        }
    }

    /// <summary>
    /// Creates the first admin from Admin:Email / Admin:Password, and only while the
    /// database has no admin at all. The configured address is just the first login: once
    /// the admin changes it on the Account screen it matches nobody, and the old lookup by e-mail then
    /// created a second, hidden admin with the configured password on the next start.
    /// </summary>
    private static async Task SeedAdminAsync(UserManager<ApplicationUser> userManager, IConfiguration configuration, ILogger logger)
    {
        if ((await userManager.GetUsersInRoleAsync(Roles.Admin)).Count > 0)
        {
            logger.LogInformation("An admin account already exists; skipping admin seed.");
            return;
        }

        var email = configuration["Admin:Email"];
        var password = configuration["Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Admin credentials are not configured; skipping admin seed.");
            return;
        }

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            // No admin exists, yet the address belongs to an account without the role.
            // Granting it here would turn a configuration value into a silent promotion.
            logger.LogWarning("The configured admin e-mail belongs to an account without the Admin role; skipping admin seed.");
            return;
        }

        var admin = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(admin, password);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(admin, Roles.Admin);
            logger.LogInformation("Seeded admin account {Email}.", email);
        }
        else
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            logger.LogError("Failed to seed admin account: {Errors}", errors);
        }
    }

    private static void AddSampleSettings(ApplicationDbContext db)
    {
        db.SiteSettings.AddRange(
            new SiteSetting { Key = SettingKeys.BrandName, Value = "Clay & Kiln" },
            new SiteSetting { Key = SettingKeys.BrandTagline, Value = "Ceramics made by hand" },
            new SiteSetting { Key = SettingKeys.Email, Value = "studio@example.com" },
            new SiteSetting { Key = SettingKeys.Address, Value = "12 Example Street, Sampletown" },
            new SiteSetting { Key = SettingKeys.Phone, Value = "" },
            new SiteSetting { Key = SettingKeys.WhatsApp, Value = "" });
    }

    /// <summary>A fictional ceramics studio: four products, enough to fill a list page.</summary>
    private static void AddSampleProducts(ApplicationDbContext db)
    {
        db.Products.AddRange(
            new Product
            {
                Slug = "stoneware-mug", Name = "Stoneware mug", Category = "Tableware",
                Tagline = "A mug that holds a full cup of tea.", SortOrder = 1,
                Description = "Thrown on the wheel and fired twice. The handle is pulled by hand, so each one sits a little differently.\nDishwasher safe, though a hand wash keeps the glaze looking new.",
                Image = "/img/products/mug.png",
                Banner = "/img/banner.png",
                Facts = "Clay: Stoneware\nGlaze: Satin white\nCapacity: 300 ml\nCare: Dishwasher safe",
            },
            new Product
            {
                Slug = "serving-bowl", Name = "Serving bowl", Category = "Tableware",
                Tagline = "Wide, shallow and stackable.", SortOrder = 2,
                Description = "A bowl for the middle of the table. The rim is left unglazed so the pieces do not slide when stacked.",
                Image = "/img/products/bowl.png",
                Banner = "/img/banner.png",
                Facts = "Clay: Stoneware\nGlaze: Speckled grey\nDiameter: 26 cm\nCare: Dishwasher safe",
            },
            new Product
            {
                Slug = "tall-vase", Name = "Tall vase", Category = "Vases",
                Tagline = "Narrow neck, heavy base.", SortOrder = 3,
                Description = "Made in two parts and joined while the clay is soft. The base is weighted so the vase stands up to a full bunch of branches.",
                Image = "/img/products/vase.png",
                Banner = "/img/banner.png",
                Facts = "Clay: Stoneware\nGlaze: Ash green\nHeight: 38 cm\nCare: Hand wash",
            },
            new Product
            {
                Slug = "custom-dinner-set", Name = "Custom dinner set", Category = "Custom orders",
                Tagline = "Plates and bowls made to your table.", SortOrder = 4,
                Description = "A set made to your size and colour. Allow eight weeks, two firings.\nWrite to us with the number of places and the shapes you want.",
                Image = "/img/products/set.png",
                Banner = "/img/banner.png",
                Facts = "Lead time: 8 weeks\nMinimum: 4 place settings\nColours: Chosen with you",
            });
    }

    private static void AddSamplePages(ApplicationDbContext db)
    {
        db.ContentPages.AddRange(
            new Page
            {
                Slug = "shipping-and-care", Title = "Shipping and care", Template = PageTemplates.Plain,
                Placement = PagePlacements.Footer, NavOrder = 1, IsPublished = true,
                Lead = "How we pack, what it costs and how to look after the pieces.",
                Body = "Orders ship within ten working days. Every piece is wrapped twice and sent in a box with its own padding.\n\n## Care\nHand wash if you can. Avoid sudden temperature changes, such as a cold bowl in a hot oven.",
            },
            new Page
            {
                Slug = "how-we-fire", Title = "How we fire", Template = PageTemplates.Steps,
                Placement = PagePlacements.Menu, NavOrder = 1, IsPublished = true,
                Eyebrow = "Process",
                Lead = "Two firings, one glaze, three weeks.",
                Image = "/img/cover.png",
                ImageAlt = "A kiln with its door open",
                Specs = "Firings: 2\nTemperature: 1,240 C\nCycle: 3 weeks",
                Body = "Every piece starts as a lump of wet clay.\n\n## 01 | Throw and dry\nThe piece is thrown, trimmed and left to dry slowly for a week.\n\n## 02 | Bisque firing\nA first firing to 1,000 C turns the clay into a hard, porous body.\n\n## 03 | Glaze and final firing\nThe glaze goes on by dipping, and the second firing melts it into the surface.",
            });
    }

    /// <summary>Spanish and Turkish wording for the first product and the first page, so the
    /// translation screens have something to show on a fresh install.</summary>
    private static void AddSampleTranslations(ApplicationDbContext db)
    {
        var mug = db.Products.Local.FirstOrDefault(p => p.Slug == "stoneware-mug");
        if (mug is not null)
        {
            db.Translations.AddRange(
                Translate(ContentTypes.Product, mug.Id, "es", ("Name", "Taza de gres"), ("Tagline", "Una taza donde cabe un té entero."))
                .Concat(Translate(ContentTypes.Product, mug.Id, "tr", ("Name", "Taş seramik kupa"), ("Tagline", "Bir çayı tek seferde alan kupa."))));
        }

        var shipping = db.ContentPages.Local.FirstOrDefault(p => p.Slug == "shipping-and-care");
        if (shipping is not null)
        {
            db.Translations.AddRange(
                Translate(ContentTypes.Page, shipping.Id, "es", ("Title", "Envío y cuidado"))
                .Concat(Translate(ContentTypes.Page, shipping.Id, "tr", ("Title", "Kargo ve bakım"))));
        }
    }

    private static IEnumerable<Translation> Translate(string type, int id, string culture, params (string Field, string Value)[] fields) =>
        fields.Select(f => new Translation { EntityType = type, EntityId = id, Culture = culture, Field = f.Field, Value = f.Value });
}
