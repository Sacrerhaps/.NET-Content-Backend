using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ContentBackend.Web.Data;

/// <summary>
/// Used by <c>dotnet ef</c> only. Migrations are written for PostgreSQL, the production
/// provider, whatever the app's configuration says: building the host instead would pick
/// the SQLite settings of the Development environment and scaffold SQLite column types.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=content_backend_design")
            .Options;
        return new ApplicationDbContext(options);
    }
}
