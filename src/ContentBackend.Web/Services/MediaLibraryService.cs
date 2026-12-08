using ContentBackend.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Services;

/// <summary>
/// Everything an editor can pick a photograph from: the files they have uploaded, plus
/// the images that ship with the site under wwwroot/img.
///
/// A picker that lists only uploads shows nothing on a fresh install, and the packaged
/// images would be reachable only by typing a path like /img/hero.png by hand. Both belong
/// in one list.
/// </summary>
public sealed class MediaLibraryService(ApplicationDbContext db, IWebHostEnvironment env, ILogger<MediaLibraryService> logger)
{
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];

    // The packaged files never change while the process runs, so they are scanned once.
    private static IReadOnlyList<MediaFile>? _packaged;
    private static readonly Lock PackagedLock = new();

    /// <summary>Uploads first (most recent first), then the packaged photographs.</summary>
    public async Task<IReadOnlyList<MediaFile>> ListAsync(CancellationToken cancellationToken = default)
    {
        List<MediaFile> uploads;
        try
        {
            uploads = await db.Media.OrderByDescending(m => m.CreatedAt).Take(60).ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load uploaded media.");
            uploads = [];
        }

        return [.. uploads, .. Packaged()];
    }

    private IReadOnlyList<MediaFile> Packaged()
    {
        if (_packaged is not null)
        {
            return _packaged;
        }

        lock (PackagedLock)
        {
            if (_packaged is not null)
            {
                return _packaged;
            }

            var list = new List<MediaFile>();
            var root = Path.Combine(env.WebRootPath ?? string.Empty, "img");
            try
            {
                if (Directory.Exists(root))
                {
                    foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    {
                        if (!Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var relative = Path.GetRelativePath(env.WebRootPath!, path).Replace('\\', '/');
                        list.Add(new MediaFile
                        {
                            // Negative ids keep these apart from real rows: nothing may try
                            // to delete a packaged file through the media screen.
                            Id = -(list.Count + 1),
                            FileName = Path.GetFileName(path),
                            OriginalName = Path.GetFileName(path),
                            Url = "/" + relative,
                            ContentType = "image/" + Path.GetExtension(path).TrimStart('.').ToLowerInvariant(),
                            SizeBytes = new FileInfo(path).Length,
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not scan packaged images.");
            }

            _packaged = [.. list.OrderBy(m => m.Url, StringComparer.Ordinal)];
            return _packaged;
        }
    }
}
