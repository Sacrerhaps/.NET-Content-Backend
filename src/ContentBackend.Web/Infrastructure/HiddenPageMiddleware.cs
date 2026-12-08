using ContentBackend.Web.Services;
using Microsoft.AspNetCore.Diagnostics;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// Answers 404 to visitors for a site page the panel has hidden (and, for the products
/// page, the product detail pages), as if it did not exist. Admins pass, so they can keep preparing it. Runs
/// after the culture prefix is moved off the path, and after authentication so the admin
/// check is reliable; the error page's own re-execution passes, or the 404 would have no
/// page to show. Same shape as the unpublished-culture gate.
/// </summary>
public sealed class HiddenPageMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var page = SitePageVisibility.PageForPath(context.Request.Path.Value ?? "/");
        if (page is not null
            && context.Features.Get<IStatusCodeReExecuteFeature>() is null
            && !context.User.IsInRole(Data.Roles.Admin))
        {
            var settings = context.RequestServices.GetRequiredService<SiteSettingsService>();
            if ((await settings.HiddenPagesAsync(context.RequestAborted)).Contains(page))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }

        await next(context);
    }
}
