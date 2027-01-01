using Aurum.App.DTOs.Logging;
using Aurum.App.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Aurum.Api.Tests.Modules.AppLogs;

/// <summary>A full queue drops the newest row and says so. No container.</summary>
public class AppLogQueueTests
{
    [Fact]
    public void TryEnqueue_WhenFull_DropsTheNewRowAndReturnsFalse()
    {
        var queue = new AppLogQueue(NullLogger<AppLogQueue>.Instance);
        for (var i = 0; i < 10_000; i++)
        {
            Assert.True(queue.TryEnqueue(Row("kept")));
        }

        Assert.False(queue.TryEnqueue(Row("dropped")));

        var held = new List<string>();
        while (queue.TryRead(out var entry))
        {
            held.Add(entry.Action);
        }

        Assert.Equal(10_000, held.Count);
        Assert.DoesNotContain("dropped", held);
    }

    private static NewAppLog Row(string action) =>
        new("ActionLog", "Information", action, DateTimeOffset.UnixEpoch);
}
