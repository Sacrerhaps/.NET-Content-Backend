using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ContentBackend.Web.Data;

/// <summary>
/// The single application database context: the Identity schema plus the content
/// entities (pages, products, media, form submissions, site settings, translations,
/// section content).
/// </summary>
public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<FormSubmission> FormSubmissions => Set<FormSubmission>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<SiteSetting> SiteSettings => Set<SiteSetting>();
    public DbSet<MediaFile> Media => Set<MediaFile>();
    public DbSet<Page> ContentPages => Set<Page>();
    public DbSet<Translation> Translations => Set<Translation>();
    public DbSet<SectionContent> SectionContents => Set<SectionContent>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Product>().HasIndex(p => p.Slug).IsUnique();
        builder.Entity<SiteSetting>().HasKey(s => s.Key);
        builder.Entity<Page>().HasIndex(p => p.Slug).IsUnique();
        builder.Entity<Translation>().HasIndex(t => new { t.EntityType, t.EntityId, t.Field, t.Culture }).IsUnique();
        builder.Entity<SectionContent>()
            .HasIndex(s => new { s.PageKey, s.SlotKey, s.Culture })
            .IsUnique();

        // SQLite (used by the test suite and for running without a server) cannot sort or
        // compare DateTimeOffset values. Store them as a sortable long there. PostgreSQL
        // keeps the native timestamptz column, so the production schema is unchanged.
        if (Database.IsSqlite())
        {
            var converter = new DateTimeOffsetToBinaryConverter();
            foreach (var property in builder.Model.GetEntityTypes()
                         .SelectMany(e => e.GetProperties())
                         .Where(p => p.ClrType == typeof(DateTimeOffset) || p.ClrType == typeof(DateTimeOffset?)))
            {
                property.SetValueConverter(converter);
            }
        }
    }
}
