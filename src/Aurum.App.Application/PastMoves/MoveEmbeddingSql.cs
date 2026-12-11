using System.Globalization;
using Aurum.App.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Application.PastMoves;

/// <param name="MoveId">The live <c>price_moves</c> row; null for a seed row.</param>
/// <param name="Text">Exactly what was embedded, so it can be embedded again with another model.</param>
public sealed record NewMoveEmbedding(
    long? MoveId, string Source, DateTimeOffset OccurredAt, string Text, string Model, float[] Embedding);

/// <summary>One row from <see cref="MoveEmbeddingSql.FindNearestAsync"/>. A class: EF fills it by property name.</summary>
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

/// <summary>
/// The only SQL that touches <c>move_embeddings</c>. Raw, because EF can't map a <c>vector</c>
/// column without another package (D-33). Raw SQL bypasses <c>ApplyAuditFields</c>, so the time is passed in.
/// </summary>
public static class MoveEmbeddingSql
{
    public const string SeedSource = "seed";
    public const string LiveSource = "live";

    /// <summary>Returns false when the row was already there for that model (same seed day, or same live move).</summary>
    public static async Task<bool> InsertAsync(
        AurumDbContext db, NewMoveEmbedding row, DateTimeOffset now, CancellationToken ct)
    {
        var vector = ToVectorText(row.Embedding);

        // No conflict target: either partial unique index counts.
        var inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO move_embeddings
                ("MoveId", "Source", "OccurredAt", "Text", "Model", "Embedding", "CreatedAt", "UpdatedAt")
            VALUES ({row.MoveId}, {row.Source}, {row.OccurredAt}, {row.Text}, {row.Model},
                    CAST({vector} AS vector), {now}, {now})
            ON CONFLICT DO NOTHING
            """, ct);

        return inserted == 1;
    }

    /// <summary>
    /// The <paramref name="limit"/> rows made by <paramref name="model"/> nearest to
    /// <paramref name="vector"/>, closest first, leaving out <paramref name="excludeMoveId"/>'s own row.
    /// </summary>
    public static Task<List<NearestMove>> FindNearestAsync(
        AurumDbContext db, float[] vector, string model, int limit, long excludeMoveId, CancellationToken ct)
    {
        var query = ToVectorText(vector);

        // IS DISTINCT FROM keeps seed rows, whose MoveId is null; <> would drop them.
        return db.Database.SqlQuery<NearestMove>($"""
            SELECT "Id", "MoveId", "Source", "OccurredAt", "Text",
                   "Embedding" <=> CAST({query} AS vector) AS "Distance"
              FROM move_embeddings
             WHERE "Model" = {model} AND "MoveId" IS DISTINCT FROM {excludeMoveId}
             ORDER BY "Embedding" <=> CAST({query} AS vector)
             LIMIT {limit}
            """).ToListAsync(ct);
    }

    /// <summary>The seed days already stored for <paramref name="model"/>, as their <c>OccurredAt</c>.</summary>
    public static async Task<HashSet<DateTimeOffset>> SeedTimesAsync(
        AurumDbContext db, string model, CancellationToken ct) =>
        (await db.Database.SqlQuery<DateTimeOffset>($"""
            SELECT "OccurredAt" AS "Value" FROM move_embeddings
             WHERE "Source" = {SeedSource} AND "Model" = {model}
            """).ToListAsync(ct)).ToHashSet();

    // pgvector's text form, [0.1,0.2]. Invariant, so a comma is never a decimal point.
    private static string ToVectorText(float[] vector) =>
        "[" + string.Join(",", vector.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + "]";
}
