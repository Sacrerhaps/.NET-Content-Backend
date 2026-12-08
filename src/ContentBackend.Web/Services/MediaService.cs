using ContentBackend.Web.Data;
using Microsoft.Extensions.Options;

namespace ContentBackend.Web.Services;

public sealed class MediaOptions
{
    /// <summary>Directory where uploads are stored. Defaults to &lt;contentRoot&gt;/media.</summary>
    public string Path { get; set; } = string.Empty;
    public long MaxBytes { get; set; } = 8 * 1024 * 1024;
}

/// <summary>
/// Stores uploaded images on the media volume and tracks them in the database.
/// Validation is by extension, content type and size only; images are stored as uploaded.
/// </summary>
public sealed class MediaService(ApplicationDbContext db, IOptions<MediaOptions> options, ILogger<MediaService> logger)
{
    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

    private readonly MediaOptions _options = options.Value;

    public async Task<(bool Ok, string? Error, MediaFile? Media)> SaveAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return (false, "Choose a file.", null);
        }

        if (file.Length > _options.MaxBytes)
        {
            return (false, $"The file is too large. The limit is {_options.MaxBytes / 1024 / 1024} MB.", null);
        }

        var extension = System.IO.Path.GetExtension(file.FileName);
        if (!AllowedExtensions.Contains(extension) ||
            !(file.ContentType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return (false, "Only images can be uploaded (jpg, png, webp, gif).", null);
        }

        Directory.CreateDirectory(_options.Path);
        var stored = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = System.IO.Path.Combine(_options.Path, stored);

        await using (var stream = File.Create(fullPath))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        var media = new MediaFile
        {
            FileName = stored,
            OriginalName = System.IO.Path.GetFileName(file.FileName),
            Url = "/media/" + stored,
            ContentType = file.ContentType,
            SizeBytes = file.Length,
        };

        db.Media.Add(media);
        await db.SaveChangesAsync(cancellationToken);
        return (true, null, media);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var media = await db.Media.FindAsync([id], cancellationToken);
        if (media is null)
        {
            return;
        }

        try
        {
            var fullPath = System.IO.Path.Combine(_options.Path, media.FileName);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not delete media file {File}.", media.FileName);
        }

        db.Media.Remove(media);
        await db.SaveChangesAsync(cancellationToken);
    }
}
