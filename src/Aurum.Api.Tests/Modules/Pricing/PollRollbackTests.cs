using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using Aurum.App.Infrastructure.Pricing;
using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// A poll's events, move and waiting explanation commit together or not at all (D-32), with the
/// registrations from <c>Program.cs</c>.
/// </summary>
/// <remarks>
/// Mutation-checked by giving <see cref="PriceMoveGrouping"/> repositories and a unit of work from
/// a second scope: the move and its waiting row then commit, and so does the event, with no move.
/// </remarks>
[Collection(PostgresCollection.Name)]
public sealed class PollRollbackTests(PostgresFixture postgres, RedisFixture redis)
{
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);
    private const string Trigger = "aurum_test_raise";

    [Fact]
    public async Task Failed_poll_leaves_no_event_move_or_waiting_row()
    {
        await postgres.ClearAsync("explanation_sources", "explanation_factors", "explanations", "price_events", "price_moves", "price_ticks", "app_logs");

        // 4,000 five minutes before the poll's 4,020: +0.5%, over the shipped 0.25% 5m threshold.
        // The poller's warm-up reads this tick, so the first poll makes an event and a move.
        var observedAt = PostgresFixture.RecentMinute;
        await postgres.SeedTicksAsync((SupportedSymbol.Gold, observedAt - TimeSpan.FromMinutes(5), 4_000m, ApiNinjasSource.SourceCode));

        var feed = new ScriptedPriceFeed(_ => new PriceFeedResult(
            PriceQuote.Normalize(SupportedSymbol.Gold, observedAt, observedAt, null, null, 4_020m, ApiNinjasSource.SourceCode),
            ApiNinjasSource.SourceCode,
            [new SourceAttempt(ApiNinjasSource.SourceCode, SourceAttemptOutcome.Success)]));

        await using var factory = new AurumApiFactory(postgres, redis).WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPriceFeed>();
            services.AddSingleton<IPriceFeed>(feed);
        }));

        // The poll's last write: pointing the event at its move.
        await postgres.AddRaiseTriggerAsync("price_events", """NEW."MoveId" IS NOT NULL""");
        try
        {
            // The test host drops the poller, so it is built from the app's own registrations.
            var poller = ActivatorUtilities.CreateInstance<PricePollingService>(factory.Services);
            await poller.StartAsync(CancellationToken.None);
            try
            {
                // "No rows" holds from the start, so wait for the poll to end: its failure, or the
                // tick line logged only when the whole poll succeeds.
                await WaitForLogAsync(Trigger, $"Tick {SupportedSymbol.Gold} mid=");
            }
            finally
            {
                await poller.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            await postgres.DropTriggerAsync("price_events");
        }

        // The tick was saved before the events, so it stays (D-18).
        using var scope = factory.Services.CreateScope();
        var latest = await scope.ServiceProvider.GetRequiredService<IPriceTickRepository>().GetLatestAsync(SupportedSymbol.Gold);
        Assert.Equal(observedAt, latest?.ObservedAt);

        Assert.Equal(0, await postgres.CountRowsAsync("price_events"));
        Assert.Equal(0, await postgres.CountRowsAsync("price_moves"));
        Assert.Equal(0, await postgres.CountRowsAsync("explanations"));

        // Otherwise a poll that made no event at all would pass.
        Assert.Contains(await postgres.AppLogsAsTextAsync(), row => row.Contains(Trigger, StringComparison.Ordinal));
    }

    private async Task WaitForLogAsync(params string[] texts)
    {
        var deadline = DateTime.UtcNow + CallTimeout;

        while (DateTime.UtcNow < deadline)
        {
            var rows = await postgres.AppLogsAsTextAsync();
            if (rows.Any(row => texts.Any(text => row.Contains(text, StringComparison.Ordinal))))
            {
                return;
            }

            await Task.Delay(25);
        }

        Assert.Fail($"Timed out waiting for a log row containing any of: {string.Join(", ", texts)}.");
    }
}
