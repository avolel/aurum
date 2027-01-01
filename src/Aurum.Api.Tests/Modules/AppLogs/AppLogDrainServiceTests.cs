using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Logging;
using Aurum.App.DTOs.Logging;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aurum.Api.Tests.Modules.AppLogs;

/// <summary>
/// The drain's write timing: rows reach <c>app_logs</c> while the app runs, and a shutdown loses none.
/// </summary>
/// <remarks>
/// No test queues an exact multiple of a full batch: there, a drain that only writes full batches
/// looks correct.
/// </remarks>
[Collection(PostgresCollection.Name)]
public class AppLogDrainServiceTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    /// <summary>Bounds a thread-pool hop and one insert, not a batch timer.</summary>
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    private const string Action = "AppLogDrainServiceTests";

    public Task InitializeAsync() => fixture.ClearAsync("app_logs");

    public Task DisposeAsync() => Task.CompletedTask;

    private (AppLogDrainService Drain, AppLogQueue Queue) Build(IInterceptor? interceptor = null)
    {
        // The drain opens a scope per batch, with its own repository and unit of work.
        var scopes = fixture.CreateScopeFactory(interceptor: interceptor);

        var queue = new AppLogQueue(NullLogger<AppLogQueue>.Instance);
        var drain = new AppLogDrainService(queue, scopes, NullLogger<AppLogDrainService>.Instance);
        return (drain, queue);
    }

    private static void Enqueue(AppLogQueue queue, int count, string round)
    {
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < count; i++)
        {
            queue.TryEnqueue(new NewAppLog(
                LogType.ActionLog.ToString(),
                nameof(Microsoft.Extensions.Logging.LogLevel.Information),
                Action,
                now,
                Details: round));
        }
    }

    private async Task WaitForRowsAsync(string round, int expected)
    {
        var deadline = DateTime.UtcNow + WaitTimeout;
        var seen = 0;

        while (DateTime.UtcNow < deadline)
        {
            seen = (await fixture.AppLogsAsTextAsync()).Count(row => row.Contains(Action) && row.Contains(round));
            if (seen == expected)
            {
                return;
            }

            await Task.Delay(25, Ct);
        }

        Assert.Fail($"Expected {expected} '{round}' rows in app_logs while running, saw {seen}.");
    }

    [Fact]
    public async Task ExecuteAsync_WithAPartialBatch_WritesItWithoutShutdown()
    {
        var (drain, queue) = Build();
        await drain.StartAsync(Ct);

        try
        {
            Enqueue(queue, 3, "first");
            await WaitForRowsAsync("first", 3);

            // A second round: a drain that writes once and then returns passes the first.
            Enqueue(queue, 3, "second");
            await WaitForRowsAsync("second", 3);
        }
        finally
        {
            await drain.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task ExecuteAsync_WithMoreThanABatch_WritesEveryRow()
    {
        var (drain, queue) = Build();

        // Queued before start, so the drain finds them all waiting at once.
        Enqueue(queue, 250, "burst");
        await drain.StartAsync(Ct);

        try
        {
            await WaitForRowsAsync("burst", 250);
        }
        finally
        {
            await drain.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task ExecuteAsync_StoresTheLogCallTime_NotTheSaveTime()
    {
        var (drain, queue) = Build();
        var loggedAt = new DateTimeOffset(2020, 1, 1, 12, 0, 0, TimeSpan.Zero);   // far from the save time
        queue.TryEnqueue(new NewAppLog(
            LogType.ActionLog.ToString(),
            nameof(Microsoft.Extensions.Logging.LogLevel.Information),
            Action,
            loggedAt,
            Details: "timed"));
        await drain.StartAsync(Ct);

        try
        {
            await WaitForRowsAsync("timed", 1);
        }
        finally
        {
            await drain.StopAsync(Ct);
        }

        var stamps = await fixture.QueryAsync<DateTimeOffset>(
            $"""SELECT "CreatedAt" AS "Value" FROM app_logs UNION ALL SELECT "UpdatedAt" FROM app_logs""");
        Assert.Equal([loggedAt, loggedAt], stamps);
    }

    [Fact]
    public async Task ExecuteAsync_RowWithALongUserAgent_DoesNotLoseItsBatch()
    {
        var (drain, queue) = Build();
        var service = new AppLogService<AppLogDrainServiceTests>(
            queue,
            new FixedRequestContext(new RequestContext(UserAgent: new string('x', 10_000))),
            TimeProvider.System);

        // Queued before start, so the long row shares one batch with the three normal ones.
        Enqueue(queue, 3, "neighbors");
        await service.LogAsync(LogType.ActionLog, Action, "neighbors", ct: Ct);
        await drain.StartAsync(Ct);

        try
        {
            await WaitForRowsAsync("neighbors", 4);
        }
        finally
        {
            await drain.StopAsync(Ct);
        }
    }

    [Fact]
    public async Task StopAsync_DuringASave_WritesEveryRow()
    {
        var gate = new SaveGate();
        var (drain, queue) = Build(gate);
        Enqueue(queue, 250, "shutdown");
        await drain.StartAsync(Ct);

        // Stop only once a save is running: any earlier, the final drain writes every row anyway.
        await gate.Reached.Task.WaitAsync(WaitTimeout);
        var stopping = drain.StopAsync(Ct);
        gate.Open.SetResult();
        await stopping.WaitAsync(WaitTimeout);

        var saved = (await fixture.AppLogsAsTextAsync()).Count(row => row.Contains("shutdown"));
        Assert.Equal(250, saved);
    }

    /// <summary>Holds every save until opened, or until the save's own token is cancelled.</summary>
    private sealed class SaveGate : SaveChangesInterceptor
    {
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Open { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            Reached.TrySetResult();
            await Open.Task.WaitAsync(cancellationToken);
            return result;
        }
    }
}
