namespace Aurum.App.Application.Explanations;

/// <summary>
/// Whether <see cref="ExplanationWorker"/> stopped on a bug. Singleton: the worker writes it, and the
/// "explanations" health check reads it, so <c>/health/ready</c> shows a dead queue.
/// </summary>
public sealed class ExplanationWorkerState
{
    // Written by the worker's thread, read by health requests.
    private volatile string? _stoppedReason;

    /// <summary>The bug's message, or null while the worker runs.</summary>
    public string? StoppedReason => _stoppedReason;

    public void MarkStopped(string reason) => _stoppedReason = reason;
}
