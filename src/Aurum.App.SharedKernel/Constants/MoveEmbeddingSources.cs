namespace Aurum.App.SharedKernel.Constants;

/// <summary>
/// The values stored in <c>move_embeddings.Source</c>. A CHECK constraint ties each to <c>MoveId</c>:
/// a seed row has none, a live row has one.
/// </summary>
public static class MoveEmbeddingSources
{
    /// <summary>A past day loaded by <c>PastMoveSeeder</c>.</summary>
    public const string Seed = "seed";

    /// <summary>A move the app found itself, a row in <c>price_moves</c>.</summary>
    public const string Live = "live";
}
