using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.PastMoves;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Data.Entities.Macro;
using Aurum.App.Infrastructure.Data.Repositories.Macro;
using Aurum.App.Infrastructure.Data.Repositories.PastMoves;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Macro;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.PastMoves;

/// <summary>One seed pass against the real Postgres, with <see cref="FakeOllamaClient"/> for embeddings (D-33).</summary>
[Collection(PostgresCollection.Name)]
public sealed class PastMoveSeederTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private const string Model = "nomic-embed-text";
    private static readonly DateOnly HistoryStart = new(2006, 1, 1);
    private static readonly FakeTimeProvider Clock = new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    // The 1d threshold is 2.00%.
    private const string Csv = """
        Date,Open,High,Low,Close,Volume
        2005-12-29,1000,1000,1000,1000,0
        2005-12-30,1030,1030,1030,1030,0
        2006-01-03,1030,1030,1030,1030,0
        2006-01-04,1050.6,1050.6,1050.6,1050.6,0
        2006-01-05,1071,1071,1071,1071,0
        2006-01-06,1028.16,1028.16,1028.16,1028.16,0
        """;
    // +3.0% before HistoryStart, 0%, +2.0% (exactly the threshold), +1.94%, -4.0%.
    private static readonly DateOnly[] Qualifying = [new(2006, 1, 4), new(2006, 1, 6)];

    private readonly string _path = Path.GetTempFileName();
    private readonly ListAppLog<PastMoveSeeder> _log = new();

    public async Task InitializeAsync()
    {
        await File.WriteAllTextAsync(_path, Csv);
        await ClearAsync();
    }

    public async Task DisposeAsync()
    {
        File.Delete(_path);
        await ClearAsync();
    }

    // Deleting the series cascades to its observations.
    private Task ClearAsync() => fixture.ClearAsync("move_embeddings", "macro_series");

    /// <summary>One figure per series in the first year, which is what the seeder waits for.</summary>
    private async Task SeedMacroHistoryAsync()
    {
        await using var db = fixture.CreateDbContext();
        foreach (var series in FredSeries.All)
        {
            db.MacroSeries.Add(new MacroSeries
            {
                Provider = FredSeries.Provider,
                Code = series.Code,
                Title = series.Title,
                Units = series.Units,
                Frequency = series.Frequency,
                Observations =
                [
                    new MacroObservation
                    {
                        ObservedOn = new DateOnly(2006, 1, 2),
                        Value = 4.2m,
                        ReleasedAt = series.IsRelease ? new DateTimeOffset(2006, 1, 2, 13, 30, 0, TimeSpan.Zero) : null,
                    },
                ],
            });
        }
        await db.SaveChangesAsync(Ct);
    }

    private async Task RunAsync(string? path = null, TimeProvider? clock = null)
    {
        clock ??= Clock;

        var significance = new SignificanceOptions();
        significance.Windows[DeltaWindow.OneDay.Code] = new() { MinPercent = 2.00m, Cooldown = TimeSpan.FromDays(1) };

        var ollamaOptions = new OllamaOptions();
        ollamaOptions.Jobs[OllamaJob.Embed] = new() { Model = Model, ContextWindow = 2048 };

        var ollama = new FakeOllamaClient();
        ollama.EmbedAny(Enumerable.Repeat(0.1f, 768).ToArray());

        await using var scope = fixture.CreateScope(clock);
        var services = scope.ServiceProvider;
        var seeder = new PastMoveSeeder(
            services.GetRequiredService<AurumDbContext>(),
            services.GetRequiredService<IMoveEmbeddingRepository>(),
            services.GetRequiredService<IMacroRepository>(),
            ollama, clock,
            Options.Create(new PastMovesOptions { SeedFile = path ?? _path }),
            Options.Create(significance),
            Options.Create(new MacroPollingOptions { HistoryStart = HistoryStart }),
            Options.Create(ollamaOptions),
            _log);

        await seeder.RunAsync(Ct);
    }

    private async Task<HashSet<DateTimeOffset>> StoredAsync()
    {
        await using var scope = fixture.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IMoveEmbeddingRepository>().SeedTimesAsync(Model, Ct);
    }

    [Fact]
    public async Task Only_days_at_or_over_the_1d_threshold_are_stored()
    {
        await SeedMacroHistoryAsync();

        await RunAsync();

        Assert.Equal(Qualifying.Select(MoveFacts.DailyCloseAt).Order(), (await StoredAsync()).Order());
        var seeded = Assert.Single(_log.Entries, e => e.Action == "PastMovesSeeded");
        Assert.StartsWith("2 seed moves added, 0 already stored", seeded.Details);
    }

    [Fact]
    public async Task Days_before_HistoryStart_are_skipped()
    {
        await SeedMacroHistoryAsync();

        await RunAsync();

        // 2005-12-30 rose 3%, over the threshold, but has no economic figures to go with it.
        Assert.DoesNotContain(MoveFacts.DailyCloseAt(new DateOnly(2005, 12, 30)), await StoredAsync());
    }

    [Fact]
    public async Task A_day_not_yet_closed_is_skipped()
    {
        await SeedMacroHistoryAsync();

        // One minute before 2006-01-06's 17:00 New York close: its -4.0% is only part of the day.
        var beforeClose = new FakeTimeProvider(MoveFacts.DailyCloseAt(new DateOnly(2006, 1, 6)).AddMinutes(-1));
        await RunAsync(clock: beforeClose);

        Assert.Equal([MoveFacts.DailyCloseAt(Qualifying[0])], await StoredAsync());
    }

    [Fact]
    public async Task A_second_run_adds_nothing()
    {
        await SeedMacroHistoryAsync();

        await RunAsync();
        await RunAsync();

        Assert.Equal(2, (await StoredAsync()).Count);
        var second = _log.Entries.Where(e => e.Action == "PastMovesSeeded").Last();
        Assert.StartsWith("0 seed moves added, 2 already stored", second.Details);
    }

    [Fact]
    public async Task A_missing_file_logs_a_warning_and_stores_nothing()
    {
        await SeedMacroHistoryAsync();

        await RunAsync(path: Path.Combine(Path.GetTempPath(), "no-such-xauusd_d.csv"));

        Assert.Empty(await StoredAsync());
        var entry = Assert.Single(_log.Entries);
        Assert.Equal(("PastMoveSeedFileMissing", LogLevel.Warning), (entry.Action, entry.Level));
    }

    [Fact]
    public async Task No_macro_history_logs_waiting_and_stores_nothing()
    {
        await RunAsync();

        Assert.Empty(await StoredAsync());
        var entry = Assert.Single(_log.Entries);
        Assert.Equal(("PastMoveSeedWaiting", LogLevel.Information), (entry.Action, entry.Level));
    }
}
