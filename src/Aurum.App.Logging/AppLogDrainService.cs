using Aurum.App.DTOs.Logging;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Aurum.App.Logging;

/// <summary>
/// Drains <see cref="IAppLogQueue"/> into <c>app_logs</c> in batches.
/// </summary>
/// <remarks>
/// <para>A scope per batch: per row is wasteful, and one for the process tracks every row forever.</para>
/// <para>A failed batch is dropped, not retried: retrying against a dead database would fill the
/// queue and drop the rows about the outage. The loss goes to <c>ILogger</c> (stdout).</para>
/// </remarks>
public sealed class AppLogDrainService(
    IAppLogQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<AppLogDrainService> logger) : BackgroundService
{
    private const int MaxBatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<NewAppLog>(MaxBatchSize);

        try
        {
            while (await queue.WaitToReadAsync(stoppingToken))
            {
                // Not stoppingToken: a save cut off by shutdown would drop its batch and all still queued.
                await DrainAsync(batch);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown: fall through and write what is still queued.
        }

        await DrainAsync(batch);
    }

    /// <summary>
    /// Writes everything queued right now, in batches. The last batch is written even when short:
    /// waiting for a full one would hold a quiet API's rows in memory indefinitely.
    /// </summary>
    private async Task DrainAsync(List<NewAppLog> batch)
    {
        while (queue.TryRead(out var entry))
        {
            batch.Add(entry);
            if (batch.Count >= MaxBatchSize)
            {
                await FlushAsync(batch);
            }
        }

        await FlushAsync(batch);
    }

    private async Task FlushAsync(List<NewAppLog> batch)
    {
        if (batch.Count == 0)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<IAppLogRepository>().AddRange(batch);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to persist {Count} application log entries; they are lost.",
                batch.Count);
        }
        finally
        {
            batch.Clear();
        }
    }
}
