using Aurum.App.DTOs.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Aurum.App.Application.Explanations;

/// <summary>
/// At startup and then every <c>Explanations:PollInterval</c>, gives each waiting row one attempt,
/// oldest first. Rows left waiting by a restart are picked up by the first pass.
/// </summary>
/// <remarks>
/// <para>
/// The list is read once per pass, so a row that keeps failing gets one attempt per pass: it can't
/// hold up the rows behind it, and its attempts are spread out over the interval.
/// </para>
/// <para>
/// One copy only: the app runs as one process, and the Ollama client answers one request at a time anyway.
/// </para>
/// </remarks>
public sealed class ExplanationWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider clock,
    IOptions<ExplanationOptions> options,
    ExplanationWorkerState state,
    IAppLogService<ExplanationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                try
                {
                    await PassAsync(stoppingToken);
                }
                // The database or Ollama outside an attempt, e.g. reading the queue. The next pass retries.
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested && ExplanationPipeline.IsTransient(ex))
                {
                    await logger.LogErrorAsync("ExplanationPassFailed", ex,
                        details: $"A pass over the explanation queue stopped: {ex.Message} Trying again next pass.",
                        logType: LogType.SystemLog, ct: stoppingToken);
                }

                await Task.Delay(options.Value.PollInterval, clock, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        // A bug (ExplanationPipeline.IsTransient doesn't list it). Stopped rather than retried, so it
        // can't use up every row's attempts. Caught: an exception out of ExecuteAsync stops the whole host.
        catch (Exception ex)
        {
            // First, so /health/ready shows it even if the log write fails.
            state.MarkStopped(ex.Message);
            await logger.LogErrorAsync("ExplanationWorkerStopped", ex,
                details: $"Explanations stopped until the next restart: {ex.Message} Waiting rows stay queued.",
                logType: LogType.SystemLog, ct: CancellationToken.None);
        }
    }

    private async Task PassAsync(CancellationToken ct)
    {
        List<WaitingExplanation> waiting;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            waiting = await scope.ServiceProvider.GetRequiredService<IExplanationRepository>().GetWaitingAsync(ct);
        }

        foreach (var row in waiting)
        {
            // A scope per row: a failed save leaves the tracked explanation, factors and sources in the
            // DbContext, and the next row's save would write them again (as NewsPollingService does).
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ExplanationPipeline>().ExplainOnceAsync(row, ct);
        }
    }
}
