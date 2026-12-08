using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Diagnostics;

namespace ContentBackend.Web.Infrastructure.Localization;

/// <summary>
/// Keeps a culture that is wired up but not yet published (see
/// <see cref="SupportedCultures.IsGated"/>) away from visitors: its pages answer 404, as if
/// the language did not exist, until its copy is complete (LanguageCoverage). Admins pass, so
/// they can preview a language and check translations in place. Runs after
/// authentication so the admin check is reliable; the error page's own re-execution passes
/// through untouched, or the 404 would have no page to show.
/// </summary>
public sealed class UnpublishedCultureMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var culture = CultureContext.Current(context);
        if (SupportedCultures.IsGated(culture)
            && context.Features.Get<IStatusCodeReExecuteFeature>() is null
            && !context.User.IsInRole(Data.Roles.Admin))
        {
            var settings = context.RequestServices.GetRequiredService<SiteSettingsService>();
            if (!await settings.IsCulturePublishedAsync(culture, context.RequestAborted))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }

        await next(context);
    }
}
