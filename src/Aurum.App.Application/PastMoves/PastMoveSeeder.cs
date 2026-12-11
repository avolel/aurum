using Aurum.App.Application.Macro.Handlers.Queries;
using Aurum.App.Application.Macro.Queries;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Macro;
using Aurum.App.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aurum.App.Application.PastMoves;

/// <summary>
/// One pass over the daily price file: every day from <c>Macro:Polling:HistoryStart</c> whose close
/// moved at least the live 1d threshold is described, embedded and saved as a seed row (D-33).
/// </summary>
/// <remarks>
/// Each row is saved on its own, so a pass that stops halfway keeps what it saved and the next
/// one carries on. Scoped: it holds the scope's <see cref="AurumDbContext"/>.
/// </remarks>
public sealed class PastMoveSeeder(
    AurumDbContext db,
    IOllamaClient ollama,
    TimeProvider clock,
    IOptions<PastMovesOptions> options,
    IOptions<SignificanceOptions> significance,
    IOptions<MacroPollingOptions> macro,
    IOptions<OllamaOptions> ollamaOptions,
    IAppLogService<PastMoveSeeder> logger)
{
    public async Task RunAsync(CancellationToken ct)
    {
        var path = options.Value.SeedFile;
        if (!File.Exists(path))
        {
            await logger.LogAsync(LogType.SystemLog, "PastMoveSeedFileMissing",
                $"No price file at {path}, so the store of past moves isn't seeded. Download it from Stooq (D-33).",
                level: LogLevel.Warning, ct: ct);
            return;
        }

        // Checked at startup, so it is set.
        var historyStart = macro.Value.HistoryStart!.Value;
        if (!await MacroHistoryLoadedAsync(historyStart, ct))
        {
            await logger.LogAsync(LogType.SystemLog, "PastMoveSeedWaiting",
                $"The economic figures from {historyStart:yyyy} aren't all loaded yet; seeding at the next restart.",
                level: LogLevel.Information, ct: ct);
            return;
        }

        if (!significance.Value.Windows.TryGetValue(DeltaWindow.OneDay.Code, out var oneDay))
        {
            throw new InvalidOperationException(
                $"Significance:Windows has no {DeltaWindow.OneDay.Code} entry, so there is no threshold for a seed move.");
        }

        var model = ollamaOptions.Value.Jobs[OllamaJob.Embed].Model;
        var stored = await MoveEmbeddingSql.SeedTimesAsync(db, model, ct);
        var snapshot = new GetMacroSnapshotQueryHandler(db, clock);
        var closes = DailyPriceCsv.Read(path);
        var now = clock.GetUtcNow();
        int added = 0, alreadyThere = 0;

        for (var i = 1; i < closes.Count; i++)
        {
            var (previous, today) = (closes[i - 1], closes[i]);

            // A day not yet closed has a part-day price; stored now, a later file could never replace it.
            if (today.Day < historyStart
                || MoveFacts.DailyCloseAt(today.Day) > now
                || Math.Abs(MoveFacts.ChangePercent(previous.Close, today.Close)) < oneDay.MinPercent)
            {
                continue;
            }

            if (stored.Contains(MoveFacts.DailyCloseAt(today.Day)))
            {
                alreadyThere++;
                continue;
            }

            var figures = await snapshot.Handle(new GetMacroSnapshotQuery(MoveFacts.DailyCloseAt(today.Day)), ct);
            var facts = MoveFacts.FromDailyCloses(today.Day, previous.Close, today.Close, figures);
            var text = MoveText.Describe(facts);
            var vector = await ollama.EmbedAsync(text, ct);

            var row = new NewMoveEmbedding(null, MoveEmbeddingSql.SeedSource, facts.OccurredAt, text, model, vector);
            if (await MoveEmbeddingSql.InsertAsync(db, row, clock.GetUtcNow(), ct))
            {
                added++;
            }
            else
            {
                alreadyThere++;
            }
        }

        await logger.LogAsync(LogType.SystemLog, "PastMovesSeeded",
            $"{added} seed moves added, {alreadyThere} already stored, for {model} at {oneDay.MinPercent}% or more since {historyStart:yyyy-MM-dd}.",
            level: LogLevel.Information, ct: ct);
    }

    /// <summary>
    /// Every series has a figure from the first year. Not just one: the macro timer loads series one
    /// by one, and a seed run halfway through would save texts missing the rest for good.
    /// </summary>
    private async Task<bool> MacroHistoryLoadedAsync(DateOnly historyStart, CancellationToken ct)
    {
        var firstYearEnd = historyStart.AddYears(1);
        var loaded = await db.MacroObservations.AsNoTracking()
            .Where(o => o.Series.Provider == FredSeries.Provider && o.ObservedOn < firstYearEnd)
            .Select(o => o.Series.Code)
            .Distinct()
            .CountAsync(ct);

        return loaded == FredSeries.All.Count;
    }
}
