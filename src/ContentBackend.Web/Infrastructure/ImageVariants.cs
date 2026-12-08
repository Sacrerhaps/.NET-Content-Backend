using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;

namespace ContentBackend.Web.Infrastructure;

/// <summary>
/// The light AVIF copies of the library photographs. An optimisation step you run yourself
/// writes them under wwwroot/img-opt (for example 800 and 1200 px wide) together with a
/// manifest.json; this reads the manifest once. The manifest maps an image path such as
/// "/img/hero.png" to its size and the widths of its copies:
/// <c>{ "/img/hero.png": { "w": 1600, "h": 900, "v": [800, 1200] } }</c>, and the copies
/// live at /img-opt/{path without extension}/{width}.avif. A page asks for a copy by adding "?w=800" to the photo's own URL
/// (the srcset the tag helper writes), and <see cref="ImageVariantMiddleware"/> answers
/// with the copy when the browser accepts AVIF and with the original otherwise. The
/// original path stays the only one stored anywhere (panel, database, share cards).
/// </summary>
public sealed class ImageVariants
{
    public sealed record Entry(int Width, int Height, IReadOnlyList<int> Widths);

    private readonly FrozenDictionary<string, Entry> _entries;

    public ImageVariants(IWebHostEnvironment env, ILogger<ImageVariants> logger)
    {
        var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var file = env.WebRootFileProvider.GetFileInfo("img-opt/manifest.json");
        if (file.Exists)
        {
            try
            {
                using var stream = file.CreateReadStream();
                using var doc = JsonDocument.Parse(stream);
                foreach (var item in doc.RootElement.EnumerateObject())
                {
                    var widths = item.Value.GetProperty("v").EnumerateArray().Select(w => w.GetInt32()).Order().ToArray();
                    entries[item.Name] = new Entry(item.Value.GetProperty("w").GetInt32(), item.Value.GetProperty("h").GetInt32(), widths);
                }
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IOException)
            {
                // Without the manifest every photo is simply served as it is.
                logger.LogWarning(ex, "Image variant manifest could not be read; photos are served without copies");
                entries.Clear();
            }
        }

        _entries = entries.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public bool TryGet(string? path, out Entry entry)
    {
        entry = null!;
        return !string.IsNullOrEmpty(path) && _entries.TryGetValue(path, out entry!);
    }

    /// <summary>srcset for a library photo: its copies by width, then the original at its
    /// real width. Null for anything without copies (uploads, logos, outside links).</summary>
    public string? Srcset(string? src)
    {
        if (!TryGet(src, out var entry))
        {
            return null;
        }

        return string.Join(", ", entry.Widths
            .Select(w => string.Create(CultureInfo.InvariantCulture, $"{src}?w={w} {w}w"))
            .Append(string.Create(CultureInfo.InvariantCulture, $"{src} {entry.Width}w")));
    }

    /// <summary>The copy that answers a request for <paramref name="path"/> at
    /// <paramref name="width"/> pixels: the smallest one at least that wide. Null when no
    /// copy is wide enough, so the original answers.</summary>
    public string? CopyFor(string path, int width)
    {
        if (!TryGet(path, out var entry))
        {
            return null;
        }

        var chosen = entry.Widths.FirstOrDefault(w => w >= width);
        if (chosen == 0)
        {
            return null;
        }

        var stem = path["/img/".Length..];
        stem = stem[..stem.LastIndexOf('.')];
        return string.Create(CultureInfo.InvariantCulture, $"/img-opt/{stem}/{chosen}.avif");
    }

    /// <summary>
    /// An inline background for a small card: the 800 px copy for browsers that take AVIF
    /// (image-set picks by type) and the original for the rest, which also keep the first
    /// declaration when they do not know image-set at all.
    /// </summary>
    public string Background(string? src, int width = 800)
    {
        if (string.IsNullOrEmpty(src))
        {
            return string.Empty;
        }

        var plain = $"background-image:url('{src}')";
        if (!TryGet(src, out var entry) || !entry.Widths.Contains(width))
        {
            return plain;
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"{plain};background-image:image-set(url('{src}?w={width}') type('image/avif'), url('{src}') type('image/jpeg'))");
    }
}
