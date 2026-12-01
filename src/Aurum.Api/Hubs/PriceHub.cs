using Aurum.App.Infrastructure.Pricing.Cache;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Aurum.Api.Hubs;

/// <summary>
/// Apps subscribe here, one group per symbol, and get every new price for it.
/// </summary>
/// <remarks>
/// Reads the cache and the delta engine directly, not through MediatR: a read-only query would be a
/// pass-through handler (D-19, kept by D-20). Sign-in required (D-31); the fallback policy would
/// require it anyway, and the attribute says so where the hub is read.
/// </remarks>
[Authorize]
public sealed class PriceHub(ILatestQuoteCache cache, IDeltaEngine deltas) : Hub<IPriceClient>
{
    public static string GroupName(string symbol) => $"price:{symbol}";

    /// <summary>Joins the symbol's group, then sends the held price and moves to the caller.</summary>
    public async Task Subscribe(string symbol)
    {
        var known = Resolve(symbol);

        // Join first. Sending first leaves a gap where a broadcast misses this caller.
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(known), Context.ConnectionAborted);
        await Clients.Caller.PriceUpdated(PriceUpdate.From(known, cache.Get(known), deltas.GetSnapshot(known)));
    }

    public Task Unsubscribe(string symbol) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(Resolve(symbol)), Context.ConnectionAborted);

    // Group names are case-sensitive, so use the stored spelling or "xauusd" becomes its own silent group.
    private static string Resolve(string symbol) =>
        SupportedSymbol.Find(symbol)
        ?? throw new HubException(
            $"Unknown symbol '{symbol}'. Supported: {string.Join(", ", SupportedSymbol.All)}.");
}
