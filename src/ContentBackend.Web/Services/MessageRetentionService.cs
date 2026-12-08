using ContentBackend.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace ContentBackend.Web.Services;

/// <summary>
/// Enforces the retention period shown in the privacy notice. The first run is delayed so
/// database migrations and startup seeding can finish; later runs happen once per day.
/// </summary>
public sealed class MessageRetentionService(
    IServiceScopeFactory scopeFactory,
    ILogger<MessageRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartupDelay, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await DeleteExpiredAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Retention is retried on the next cycle. A transient database problem
                    // must not terminate the web process or silently disable future runs.
                    logger.LogError(ex, "Expired form messages could not be deleted.");
                }

                await Task.Delay(Interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
    }

    /// <summary>Runs one cleanup pass and returns the number of permanently deleted rows.</summary>
    public async Task<int> DeleteExpiredAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var settings = scope.ServiceProvider.GetRequiredService<SiteSettingsService>();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var retention = await settings.GetMessageRetentionDaysAsync(cancellationToken);
        var cutoff = DateTimeOffset.UtcNow.AddDays(-retention);

        var deleted = await db.FormSubmissions
            .Where(message => message.CreatedAt < cutoff)
            .ExecuteDeleteAsync(cancellationToken);

        if (deleted > 0)
        {
            logger.LogInformation(
                "Deleted {DeletedCount} form messages older than {RetentionDays} days.",
                deleted,
                retention);
        }

        return deleted;
    }
}
