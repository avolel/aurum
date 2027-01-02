using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Explanations;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing.Cache;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Realtime;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Aurum.App.Logging;
using Microsoft.Extensions.Options;

namespace Aurum.App.Infrastructure.Pricing.Jobs;

/// <summary>
/// Polls the failover chain on a schedule and persists canonical ticks.
/// </summary>
/// <remarks>
/// Assumes exactly one poller. If the API scales out, host this separately rather than replicate it.
/// </remarks>
public class PricePollingService(
    IServiceScopeFactory scopeFactory,
    IOptions<PriceSourcesOptions> options,
    TimeProvider clock,
    IOptions<PricePollingOptions> polling,
    IOptions<PriceFeedResilienceOptions> resilience,
    ILatestQuoteCache cache,
    IDeltaEngine deltas,
    IOptions<SignificanceOptions> significance,
    IPriceBroadcaster broadcaster,
    IAppLogService<PricePollingService> logger) : BackgroundService
{
    /// <summary>
    /// Enabled sources in failover order, for the coverage log. Same ordering
    /// <see cref="FailoverPriceFeed"/> uses.
    /// </summary>
    private readonly IReadOnlyList<PriceSourceOptions> _enabled =
        options.Value.EnabledInFailoverOrder();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogBudgetCoverage(polling.Value.PollInterval);

        // Awaited here, not a hosted service of its own, so start order cannot break it (D-16).
        // Two reads, because a Sample cannot rebuild a quote (D-17).
        if (!await TryWarmAsync(cache.EnsureWarmAsync, "Latest-quote cache", stoppingToken)
            || !await TryWarmAsync(deltas.EnsureWarmAsync, "Price-move history", stoppingToken))
        {
            return;
        }

        using var timer = new PeriodicTimer(polling.Value.PollInterval, clock);

        // Poll once immediately, then on the cadence.
        do
        {
            try
            {
                await PollOnceAsync(stoppingToken);
            }
            catch (AllSourcesFailedException ex)
                when (ex.AllQuotaExhausted && ex.EarliestResetsAt is { } resetsAt)
            {
                // Every source is out of budget. Sleep to the EARLIEST reset, or funded sources sit idle.
                var wait = resetsAt - clock.GetUtcNow();
                await logger.LogErrorAsync("PricePollingService",
                    ex,
                    details: $"Every source is out of quota; pausing polling for {wait} until {resetsAt:O}.",
                    logType: LogType.SystemLog,
                    ct: stoppingToken
                );

                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, clock, stoppingToken);
                }
            }
            catch (AllSourcesFailedException ex)
            {
                // Faults or open circuits clear in minutes, so stay on the cadence.
                await logger.LogErrorAsync("PricePollingService",
                    ex,
                    details: "Every source failed this poll; will retry on the next interval.",
                    logType: LogType.SystemLog,
                    ct: stoppingToken
                );
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                await logger.LogErrorAsync("PricePollingService",
                    ex,
                    details: "Price poll failed; will retry on the next interval.",
                    logType: LogType.SystemLog,
                    ct: stoppingToken
                );
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Runs one warm-up. Returns false only when the host is stopping.
    /// </summary>
    /// <remarks>
    /// Best effort: an unhandled exception would stop the host over a convenience (D-16, D-17).
    /// </remarks>
    private async Task<bool> TryWarmAsync(
        Func<CancellationToken, Task> warm, string what, CancellationToken stoppingToken)
    {
        try
        {
            await warm(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            await logger.LogErrorAsync("PricePollingService",
                ex,
                details: $"{what} warm-up failed; it fills from the first poll instead.",
                logType: LogType.SystemLog,
                ct: stoppingToken
            );
        }

        return true;
    }

    /// <summary>
    /// Reports, once per start, how long each backup's budget lasts if it has to serve every poll.
    /// </summary>
    /// <remarks>
    /// The only place the cost of exempting backups from the startup check is visible (D-10).
    /// </remarks>
    private void LogBudgetCoverage(TimeSpan pollInterval)
    {
        // Every attempt is charged, so a poll costs up to MaxAttempts requests (D-15).
        var attempts = resilience.Value.MaxAttempts;
        var primary = _enabled[0];
        var polls = PriceSourcesOptionsValidator.LongestPeriod / pollInterval;

        // Discarded, not awaited: this method is synchronous and AppLogService only queues.
        _ = logger.LogAsync(LogType.SystemLog,
            "PricePollingBudgetCoverage",
            $"Primary {primary.SourceCode} at {pollInterval}: {polls:F0} polls, up to {polls * attempts:F0} of {primary.MonthlyRequestLimit} requests per period.",
            level: LogLevel.Information
        );

        foreach (var backup in _enabled.Skip(1))
        {
            // Worst case: everything above it is down.
            var coverage = pollInterval * backup.MonthlyRequestLimit;
            _ = logger.LogAsync(LogType.SystemLog,
                "PricePollingBudgetCoverage",
                $"Backup {backup.SourceCode}: {backup.MonthlyRequestLimit} requests = {coverage.TotalDays:F1} days of full outage coverage at one try per poll, {coverage.TotalDays / attempts:F1} at {attempts}.",
                level: LogLevel.Information
            );
        }
    }

    private async Task PollOnceAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var services = scope.ServiceProvider;
        var feed = services.GetRequiredService<IPriceFeed>();
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var ticks = services.GetRequiredService<IPriceTickRepository>();
        var sources = services.GetRequiredService<IPriceSourceRepository>();

        PriceFeedResult result;
        try
        {
            result = await feed.GetLatestQuoteAsync(SupportedSymbol.Gold, ct);
        }
        catch (AllSourcesFailedException ex)
        {
            // Save before rethrowing: price_sources is where an operator sees why the feed is dark.
            await RecordAttemptsAsync(sources, ex.Attempts, ct);
            await unitOfWork.SaveChangesAsync(ct);
            throw;
        }

        // Memory before the database, so a failed save cannot hide a fetched price (D-16).
        cache.Record(result);
        deltas.Record(result.Quote);

        // One save for the tick and the source stamps.
        ticks.AddRange(result.Quote.ToTick());
        await RecordAttemptsAsync(sources, result.Attempts, ct);
        await unitOfWork.SaveChangesAsync(ct);

        // After the save, so an app is never told a price the database does not hold (D-19).
        await TryPublishAsync(result.Quote.Symbol, ct);

        // After the save, so a poll whose tick fails to save writes no event. A later poll's event can
        // still start or end on that price, because the buffer keeps it (D-18).
        await SaveEventsAsync(
            services.GetRequiredService<IPriceEventRepository>(),
            services.GetRequiredService<IPriceMoveRepository>(),
            services.GetRequiredService<IExplanationRepository>(),
            unitOfWork,
            result.Quote.Symbol,
            ct);

        if (result.UsedFallback)
        {
            await logger.LogAsync(LogType.SystemLog,
                "UsedFallback",
                $"Primary {result.PrimarySourceCode} did not serve this poll; {result.Quote.SourceCode} did after {string.Join(" -> ", result.AttemptedSources)}.",
                level: LogLevel.Warning,
                ct: ct);
        }

        await logger.LogAsync(LogType.SystemLog,
            "Tick",
            $"Tick {result.Quote.Symbol} mid={result.Quote.Mid} from {result.Quote.SourceCode}, {(result.Quote.ReceivedAt - result.Quote.ObservedAt).TotalMilliseconds}ms stale.",
            ct: ct);
    }

    /// <summary>
    /// Sends the symbol's held price and moves to subscribed apps.
    /// </summary>
    /// <remarks>
    /// Its own catch: a failed send must not skip the events that follow (D-19).
    /// </remarks>
    private async Task TryPublishAsync(string symbol, CancellationToken ct)
    {
        try
        {
            await broadcaster.PublishAsync(symbol, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await logger.LogErrorAsync(nameof(TryPublishAsync),
                ex,
                details: $"Sending {symbol} to live clients failed; the poll carries on.",
                logType: LogType.SystemLog,
                ct: ct);
        }
    }

    /// <summary>
    /// Classifies the symbol's current moves, saves each one that crossed its threshold, and groups
    /// it into a price move (D-32).
    /// </summary>
    /// <remarks>
    /// The whole poll's events go in one transaction, so a failed grouping saves no event: an event
    /// left without a move would never be explained. A failure throws into the poll's catch; the
    /// next poll measures again. Logged after the commit, so a rolled-back event is never logged.
    /// </remarks>
    private async Task SaveEventsAsync(
        IPriceEventRepository events,
        IPriceMoveRepository moves,
        IExplanationRepository explanations,
        IUnitOfWork unitOfWork,
        string symbol,
        CancellationToken ct)
    {
        if (deltas.GetSnapshot(symbol) is not { } snapshot)
        {
            return;
        }

        var options = significance.Value;
        var classified = SignificanceClassifier.Classify(snapshot, options).ToList();
        if (classified.Count == 0)
        {
            return;
        }

        // From the poll's scope, like the repositories: one context, so one transaction.
        var saved = await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            // Built inside the delegate: a retry of the transaction starts the list again.
            var written = new List<NewPriceEvent>();

            foreach (var priceEvent in classified)
            {
                // The classifier only returns windows that have a threshold, so the key is present.
                var cooldown = options.Windows[priceEvent.WindowCode].Cooldown;
                var now = clock.GetUtcNow();

                if (await events.InsertUnlessRecentAsync(priceEvent, cooldown, now, token) is { } eventId)
                {
                    // Joins this transaction rather than opening its own.
                    await PriceMoveGrouping.AttachAsync(
                        moves, explanations, events, unitOfWork, eventId, priceEvent, options, now, token);
                    written.Add(priceEvent);
                }
            }

            return written;
        }, ct);

        foreach (var priceEvent in saved)
        {
            await logger.LogAsync(LogType.SystemLog,
                "PriceEvent",
                $"Price event {priceEvent.Symbol} {priceEvent.WindowCode} {priceEvent.Direction} {priceEvent.DeltaPercent}% ({priceEvent.TriggeredRule}).",
                ct: ct);
        }
    }

    /// <summary>
    /// Writes one poll's per-source outcomes onto <c>price_sources</c> for operators. Saved by the
    /// caller.
    /// </summary>
    /// <remarks>
    /// A skipped source writes nothing, so the fault that opened its circuit is kept.
    /// </remarks>
    private Task RecordAttemptsAsync(
        IPriceSourceRepository sources, IReadOnlyList<SourceAttempt> attempts, CancellationToken ct)
    {
        var recorded = attempts
            .Where(a => a.Outcome is SourceAttemptOutcome.Success
                or SourceAttemptOutcome.Faulted
                or SourceAttemptOutcome.QuotaExhausted)
            .Select(a => new PriceSourceAttempt(
                a.SourceCode, a.Outcome == SourceAttemptOutcome.Success, a.FailureReason))
            .ToList();

        return sources.RecordAttemptsAsync(recorded, clock.GetUtcNow(), ct);
    }
}
