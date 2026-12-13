using System.Collections.Concurrent;
using Aurum.App.Application.Explanations;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>Records every ready message, or throws <see cref="Throw"/> when it is set.</summary>
public sealed class RecordingExplanationBroadcaster : IExplanationBroadcaster
{
    public sealed record Ready(string Symbol, long ExplanationId, string Status);

    private readonly ConcurrentQueue<Ready> _sent = new();

    public IReadOnlyCollection<Ready> Sent => _sent;

    public Exception? Throw { get; set; }

    public Task PublishReadyAsync(string symbol, long explanationId, string status, CancellationToken ct)
    {
        if (Throw is not null)
        {
            throw Throw;
        }

        _sent.Enqueue(new(symbol, explanationId, status));
        return Task.CompletedTask;
    }
}
