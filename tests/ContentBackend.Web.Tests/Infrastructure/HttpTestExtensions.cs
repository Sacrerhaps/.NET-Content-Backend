using System.Text.RegularExpressions;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// Helpers for driving Razor Pages over HTTP: extracting the antiforgery token a
/// form renders, and posting form fields with that token attached. The test
/// <see cref="HttpClient"/> keeps a cookie container, so the antiforgery cookie set on
/// the GET is sent automatically with the POST.
/// </summary>
public static partial class HttpTestExtensions
{
    [GeneratedRegex(
        """name="__RequestVerificationToken"[^>]*value="([^"]+)""",
        RegexOptions.IgnoreCase)]
    private static partial Regex TokenPattern();

    /// <summary>Fetches a page and returns the antiforgery token embedded in its form.</summary>
    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var match = TokenPattern().Match(html);
        if (!match.Success)
        {
            throw new InvalidOperationException($"No antiforgery token found on {url}.");
        }

        return match.Groups[1].Value;
    }

    /// <summary>POSTs url-encoded form fields to a handler with the antiforgery token attached.</summary>
    public static Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client,
        string url,
        string token,
        IEnumerable<KeyValuePair<string, string>> fields)
    {
        var all = new List<KeyValuePair<string, string>>(fields)
        {
            new("__RequestVerificationToken", token),
        };

        return client.PostAsync(url, new FormUrlEncodedContent(all));
    }

    /// <summary>Posts form fields with the antiforgery token and a simulated client IP
    /// (honored by <see cref="TestClientIpStartupFilter"/>), for the rate-limit partition tests.</summary>
    public static Task<HttpResponseMessage> PostFormFromIpAsync(
        this HttpClient client,
        string url,
        string token,
        string clientIp,
        IEnumerable<KeyValuePair<string, string>> fields)
    {
        var all = new List<KeyValuePair<string, string>>(fields)
        {
            new("__RequestVerificationToken", token),
        };

        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(all),
        };
        request.Headers.Add(TestClientIpStartupFilter.Header, clientIp);
        return client.SendAsync(request);
    }

    /// <summary>GETs the login page, posts the credentials with the antiforgery token, and
    /// returns the response. On success the auth cookie is stored on the client, so
    /// subsequent requests on the same client are authenticated.</summary>
    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password)
    {
        var token = await client.GetAntiforgeryTokenAsync("/admin/login");
        return await client.PostFormAsync("/admin/login", token,
        [
            new("Input.Email", email),
            new("Input.Password", password),
            new("Input.RememberMe", "false"),
        ]);
    }
}

/// <summary>Multipart helpers for the upload screens.</summary>
public static class UploadTestExtensions
{
    /// <summary>A 1x1 PNG, small enough to embed and valid enough to pass the image checks.</summary>
    public static readonly byte[] TinyPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGNgYGD4DwABBAEAHs3VdQAAAABJRU5ErkJggg==");

    /// <summary>POSTs a multipart form with one file and the antiforgery token.</summary>
    public static Task<HttpResponseMessage> PostFileAsync(
        this HttpClient client, string url, string token, string fieldName, string fileName, byte[] content, string contentType = "image/png")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
        };
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(file, fieldName, fileName);
        return client.PostAsync(url, form);
    }
}

public static class NumberTestExtensions
{
    /// <summary>An int as a culture-invariant string, for form values.</summary>
    public static string Inv(this int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
