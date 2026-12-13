using Aurum.App.Application.Explanations;
using Microsoft.AspNetCore.SignalR;

namespace Aurum.Api.Hubs;

/// <summary>Sends to the symbol's <see cref="PriceHub"/> group from outside the hub.</summary>
internal sealed class SignalRExplanationBroadcaster(IHubContext<PriceHub, IPriceClient> hub) : IExplanationBroadcaster
{
    // Typed client methods take no token; a group send only queues into each connection's buffer.
    public Task PublishReadyAsync(string symbol, long explanationId, string status, CancellationToken ct) =>
        hub.Clients.Group(PriceHub.GroupName(symbol)).ExplanationReady(new(symbol, explanationId, status));
}
