using Aurum.App.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Aurum.App.Application.PastMoves;

/// <summary>
/// Runs <see cref="PastMoveSeeder"/> once at startup, in the background, then stops. Inside the app,
/// not a separate command, so the Ollama client's one-request-at-a-time lock covers it (D-33).
/// </summary>
public sealed class PastMoveSeedService(
    IServiceScopeFactory scopeFactory,
    IAppLogService<PastMoveSeedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<PastMoveSeeder>().RunAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            // Caught: an exception out of ExecuteAsync stops the whole host. Saved rows stay.
            await logger.LogErrorAsync("PastMoveSeedFailed", ex,
                details: $"Seeding past moves stopped: {ex.Message} The next restart carries on.",
                logType: LogType.SystemLog, ct: CancellationToken.None);
        }
    }
}
