using System.Globalization;
using ContentBackend.Web.Infrastructure;
using ContentBackend.Web.Infrastructure.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ContentBackend.Web.Pages;

/// <summary>
/// The single page behind both error routes: the status-code pages middleware
/// re-executes unmatched URLs and <c>NotFound()</c> results here, and the exception
/// handler routes unhandled exceptions here. The response keeps the status code it
/// arrived with, so a missing page stays a real 404 for crawlers rather than becoming
/// a soft 200.
/// </summary>
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public sealed class ErrorModel : PageModel
{
    public int ErrorStatusCode { get; private set; } = StatusCodes.Status404NotFound;

    /// <summary>The status code as shown in the eyebrow, formatted culture-invariantly.</summary>
    public string StatusLabel => ErrorStatusCode.ToString(CultureInfo.InvariantCulture);

    public bool IsNotFound => ErrorStatusCode == StatusCodes.Status404NotFound;

    public ErrorCopy Copy { get; private set; } =
        ErrorText.For(SupportedCultures.Default, notFound: true);

    public void OnGet(int? code = null)
    {
        ErrorStatusCode = ResolveStatusCode(code);

        // A visitor who typed /error by hand arrives with a 200; answering the branded
        // page under a success code would be a soft error, so the resolved code is
        // written back either way (a no-op on a re-executed request, which already
        // carries it).
        Response.StatusCode = ErrorStatusCode;

        Copy = ErrorText.For(CultureContext.Current(HttpContext), IsNotFound);
    }

    /// <summary>
    /// The status code to answer with. The re-executing middleware passes the original
    /// in the query string and leaves it on the response; the exception handler sets
    /// only the response (500). The query is clamped to the error range because it is
    /// reachable by hand, and nothing else validates it.
    /// </summary>
    private int ResolveStatusCode(int? code) => code switch
    {
        >= 400 and <= 599 => code.Value,
        _ when Response.StatusCode >= 400 => Response.StatusCode,
        _ => StatusCodes.Status404NotFound,
    };
}
