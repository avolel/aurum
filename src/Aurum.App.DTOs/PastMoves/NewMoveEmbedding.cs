using Aurum.App.SharedKernel.Constants;

namespace Aurum.App.DTOs.PastMoves;

/// <summary>
/// A row to add to <c>move_embeddings</c>. Built only through <see cref="Seed"/> or <see cref="Live"/>,
/// so <see cref="Source"/> and <see cref="MoveId"/> always agree.
/// </summary>
public sealed record NewMoveEmbedding
{
    private NewMoveEmbedding(
        long? moveId, string source, DateTimeOffset occurredAt, string text, string model, float[] embedding)
    {
        MoveId = moveId;
        Source = source;
        OccurredAt = occurredAt;
        Text = text;
        Model = model;
        Embedding = embedding;
    }

    /// <summary>The live <c>price_moves</c> row; null for a seed row.</summary>
    public long? MoveId { get; }

    /// <summary>One of <see cref="MoveEmbeddingSources"/>.</summary>
    public string Source { get; }

    public DateTimeOffset OccurredAt { get; }

    /// <summary>Exactly what was embedded, so it can be embedded again with another model.</summary>
    public string Text { get; }

    public string Model { get; }

    public float[] Embedding { get; }

    public static NewMoveEmbedding Seed(DateTimeOffset occurredAt, string text, string model, float[] embedding) =>
        new(null, MoveEmbeddingSources.Seed, occurredAt, text, model, embedding);

    public static NewMoveEmbedding Live(
        long moveId, DateTimeOffset occurredAt, string text, string model, float[] embedding) =>
        new(moveId, MoveEmbeddingSources.Live, occurredAt, text, model, embedding);
}
