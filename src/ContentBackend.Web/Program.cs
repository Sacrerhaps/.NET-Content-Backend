using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using ContentBackend.Web.Data;
using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Infrastructure.Localization;
using ContentBackend.Web.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Serilog;

// A bootstrap logger captures anything that fails before the host is built;
// it is replaced by the fully configured logger once the host starts.
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) => configuration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

    var connectionString = builder.Configuration.GetConnectionString("Default")
        ?? throw new InvalidOperationException("Connection string 'Default' is not configured.");

    // PostgreSQL is the production provider. SQLite exists so the app and the test suite run
    // on a laptop with no database server: set Database:Provider to "Sqlite" and point the
    // connection string at a file (or an in-memory database held open by the caller).
    var provider = builder.Configuration["Database:Provider"] ?? "Postgres";
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddDbContext<ApplicationDbContext>((sp, options) =>
    {
        if (string.Equals(provider, "Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            options.UseSqlite(connectionString);
        }
        else
        {
            options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure());
        }
    });

    // The set of extra characters allowed in a login name (the login name is the e-mail
    // address). Empty by default: Identity's ASCII set. A deployment whose users have
    // accented letters in their addresses lists them here.
    var extraUserNameCharacters = builder.Configuration["Identity:ExtraUserNameCharacters"] ?? string.Empty;
    var turkishIdentityErrors = string.Equals(
        builder.Configuration["Localization:IdentityErrors"], "tr", StringComparison.OrdinalIgnoreCase);

    var identity = builder.Services
        .AddIdentity<ApplicationUser, IdentityRole>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedAccount = false;
            options.Password.RequiredLength = 12;

            // The login name IS the e-mail address here (DbSeeder sets UserName = Email),
            // so this list decides which addresses can exist. SmtpEmailSender uses SMTPUTF8,
            // so an address with accented letters can also receive a reset message when the
            // configured SMTP server supports the standard.
            options.User.AllowedUserNameCharacters =
                "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+"
                + extraUserNameCharacters;
        })
        .AddEntityFrameworkStores<ApplicationDbContext>()
        .AddDefaultTokenProviders();
    if (turkishIdentityErrors)
    {
        identity.AddErrorDescriber<TurkishIdentityErrorDescriber>();
    }

    // No public registration: the admin UI owns the only sign-in surface.
    builder.Services.ConfigureApplicationCookie(options =>
    {
        options.LoginPath = "/admin/login";
        options.AccessDeniedPath = "/admin/denied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

    // How long a cookie is trusted without re-reading the user row. The Identity default
    // is 30 minutes, which meant a deleted account, or one whose admin role had just been
    // taken away, kept working for another half hour. Two minutes bounds that window; the
    // cost is one user lookup per session per two minutes, and the refresh also rebuilds
    // the role claims, so a demotion actually reaches the authorization checks.
    builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    {
        options.ValidationInterval = TimeSpan.FromMinutes(2);
    });

    // Request body limit, just above MediaOptions.MaxBytes (8 MB). The framework default is
    // 30 MB, so a 20 MB photograph would be read in full and only then rejected by the
    // application, and a larger one would be cut off by Kestrel and land the editor on a
    // generic error page. With the limit set here the request fails early with a 413.
    builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
    {
        options.MultipartBodyLengthLimit = 10 * 1024 * 1024;

        // Headroom over the 1024-value default. /admin/content posts one page in one
        // language at a time (the largest is well under the default), but a form that
        // carried every language at once would pass it and every save would fail with a bare
        // 400. A save that fails is far worse than a large request, which the 10 MB body
        // limit still caps.
        options.ValueCountLimit = 4096;
    });
    builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 10 * 1024 * 1024);

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });

    // HSTS is only emitted over HTTPS in production (UseHsts below). A year with
    // subdomains is the modern baseline; preload stays off because it is a standing
    // commitment (every subdomain HTTPS, hard to reverse) the domain owner opts into.
    builder.Services.AddHsts(options =>
    {
        options.MaxAge = TimeSpan.FromDays(365);
        options.IncludeSubDomains = true;
    });

    // Rate limits on the abuse-prone POST endpoints only, so ordinary browsing is
    // never throttled: login (brute force) and the public forms (spam). Partitioned
    // by client IP, which ForwardedHeaders resolves to the real caller behind a reverse proxy.
    // The per-minute permit counts default to the production values but stay
    // configurable so the test suite can raise them (deterministic functional tests)
    // or lower them (a focused throttling test) without touching this policy.
    var loginPermitLimit = builder.Configuration.GetValue("RateLimiting:LoginPermitLimit", 8);
    var formPermitLimit = builder.Configuration.GetValue("RateLimiting:FormPermitLimit", 5);
    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = (context, _) =>
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
            return ValueTask.CompletedTask;
        };

        // Only the POST is limited; GET page views stay unthrottled so shared/NAT
        // IPs never hit the limit just by browsing.
        options.AddPolicy("login", context => PostOnly(context, permitLimit: loginPermitLimit));
        options.AddPolicy("form", context => PostOnly(context, permitLimit: formPermitLimit));

        static RateLimitPartition<string> PostOnly(HttpContext context, int permitLimit) =>
            HttpMethods.IsPost(context.Request.Method)
                ? RateLimitPartition.GetFixedWindowLimiter(
                    ClientPartition(context),
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = TimeSpan.FromMinutes(1) })
                : RateLimitPartition.GetNoLimiter("unlimited");

        // Partition by network, not by exact address: a single IPv6 client is
        // routinely allocated a whole /64, so keying on the full /128 would let an
        // attacker rotate addresses within it for a fresh budget each time. Mask
        // IPv6 to its /64; keep IPv4 exact.
        static string ClientPartition(HttpContext context)
        {
            var ip = context.Connection.RemoteIpAddress;
            if (ip is null)
            {
                return "unknown";
            }

            if (ip.IsIPv4MappedToIPv6)
            {
                ip = ip.MapToIPv4();
            }

            if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                var bytes = ip.GetAddressBytes();
                Array.Clear(bytes, 8, 8);
                return "v6:" + new IPAddress(bytes);
            }

            return ip.ToString();
        }
    });

    // Persist data-protection keys (which sign the antiforgery/auth cookies) to a
    // mounted volume so they survive container rebuilds. Unset locally, where the
    // framework default is fine.
    var keysPath = builder.Configuration["DataProtection:KeysPath"];
    if (!string.IsNullOrWhiteSpace(keysPath))
    {
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysPath));
    }

    builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection("Email"));
    builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
    builder.Services.AddSingleton<ImageVariants>();
    builder.Services.AddScoped<SiteSettingsService>();
    builder.Services.AddScoped<SectionContentService>();
    builder.Services.AddScoped<MediaLibraryService>();
    builder.Services.AddScoped<ContentLocalizer>();
    builder.Services.AddHostedService<MessageRetentionService>();

    builder.Services.AddOptions<MediaOptions>()
        .Bind(builder.Configuration.GetSection("Media"))
        .PostConfigure(o =>
        {
            if (string.IsNullOrWhiteSpace(o.Path))
            {
                o.Path = Path.Combine(builder.Environment.ContentRootPath, "media");
            }
        });
    builder.Services.AddScoped<MediaService>();

    builder.Services.AddRazorPages(options =>
    {
        // Every admin page needs the Admin role; only sign-in, access-denied and the
        // password-reset pair stay anonymous. A page added to the folder is closed the
        // moment it exists.
        options.Conventions.AuthorizeFolder("/Admin", "AdminOnly");
        options.Conventions.AllowAnonymousToPage("/Admin/Login");
        options.Conventions.AllowAnonymousToPage("/Admin/Denied");
        options.Conventions.AllowAnonymousToPage("/Admin/Forgot");
        options.Conventions.AllowAnonymousToPage("/Admin/Reset");
    }).AddMvcOptions(options =>
    {
        // The framework's own wording for a value it cannot read ("The value '1.5' is not
        // valid for SortOrder.") names a code property. Say it in terms of the form instead.
        var m = options.ModelBindingMessageProvider;
        m.SetAttemptedValueIsInvalidAccessor((value, _) => $"\"{value}\" is not a valid value.");
        m.SetValueIsInvalidAccessor(value => $"\"{value}\" is not a valid value.");
        m.SetValueMustBeANumberAccessor(_ => "Enter a whole number.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"\"{value}\" is not a valid value.");
        m.SetUnknownValueIsInvalidAccessor(_ => "Enter a valid value.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Enter a valid value.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "Enter a whole number.");
    });

    builder.Services.AddAuthorizationBuilder()
        .AddPolicy("AdminOnly", policy => policy.RequireRole(Roles.Admin));

    builder.Services.AddResponseCaching();
    builder.Services.AddHealthChecks()
        .AddDbContextCheck<ApplicationDbContext>("database");

    var app = builder.Build();

    app.UseForwardedHeaders();

    // Security headers first, so every response (static files, health, 503, errors) carries them.
    app.UseMiddleware<SecurityHeadersMiddleware>();

    app.UseSerilogRequestLogging();

    if (app.Environment.IsDevelopment())
    {
        app.UseDeveloperExceptionPage();
    }
    else
    {
        app.UseExceptionHandler("/error");
        app.UseHsts();
    }

    // Without this, an unmatched URL or a NotFound() result reaches the browser as a
    // bare status line with a zero-byte body. Re-execute those through the branded
    // error page instead, keeping the original status code. Deliberately outside the
    // environment branch above: a 404 is a normal response, so it needs the real page
    // in development too, not just in production.
    app.UseStatusCodePagesWithReExecute("/error", "?code={0}");

    // Resolve the culture (and strip its prefix) before static files and routing.
    // Runs after the two error handlers on purpose: both rewrite the path to /error
    // before re-executing, so this is what puts the visitor's culture back (see
    // CulturePrefixMiddleware).
    app.UseMiddleware<CulturePrefixMiddleware>();

    var contentTypes = new FileExtensionContentTypeProvider();
    contentTypes.Mappings[".avif"] = "image/avif";
    // "/img/x.jpg?w=800" becomes the light AVIF copy for browsers that take it.
    app.UseMiddleware<ImageVariantMiddleware>();
    app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = contentTypes });

    // Uploaded media lives on a persisted volume outside wwwroot and is served under /media.
    var mediaPath = app.Configuration["Media:Path"];
    if (string.IsNullOrWhiteSpace(mediaPath))
    {
        mediaPath = Path.Combine(app.Environment.ContentRootPath, "media");
    }
    Directory.CreateDirectory(mediaPath);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(mediaPath),
        RequestPath = "/media",
    });

    app.UseRouting();
    app.UseRateLimiter();
    app.UseResponseCaching();
    app.UseAuthentication();
    app.UseAuthorization();
    app.UseMiddleware<MaintenanceMiddleware>();
    app.UseMiddleware<UnpublishedCultureMiddleware>();
    app.UseMiddleware<HiddenPageMiddleware>();

    app.MapRazorPages();
    app.MapHealthChecks("/health");
    app.MapSeo();

    await DbSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Host terminated unexpectedly.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

// Exposes the implicit top-level Program type to the test project so the
// integration suite can boot the real application with WebApplicationFactory<Program>.
public partial class Program;
