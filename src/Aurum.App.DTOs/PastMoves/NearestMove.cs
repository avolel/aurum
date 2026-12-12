namespace Aurum.App.DTOs.PastMoves;

/// <summary>One row from <c>IMoveEmbeddingRepository.FindNearestAsync</c>. A class: EF fills it by property name.</summary>
public sealed class NearestMove
{
    public long Id { get; init; }
    public long? MoveId { get; init; }
    public string Source { get; init; } = "";
    public DateTimeOffset OccurredAt { get; init; }
    public string Text { get; init; } = "";

    /// <summary>Cosine distance: 0 is the same direction, 2 the opposite.</summary>
    public double Distance { get; init; }
}
