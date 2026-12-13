namespace Aurum.App.Application.Explanations;

/// <summary>Tells connected apps an explanation is ready. Keeps SignalR out of this project (D-19).</summary>
public interface IExplanationBroadcaster
{
    /// <summary>Sends to the symbol's subscribers. The app fetches the explanation itself.</summary>
    /// <param name="status"><c>Published</c> or <c>AwaitingConfirmation</c>.</param>
    Task PublishReadyAsync(string symbol, long explanationId, string status, CancellationToken ct);
}
