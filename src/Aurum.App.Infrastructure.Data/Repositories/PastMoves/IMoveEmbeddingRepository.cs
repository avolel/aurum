using System.Globalization;
using Aurum.App.DTOs.PastMoves;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.PastMoves;

/// <summary>
/// The only SQL that touches <c>move_embeddings</c>. Raw, because EF can't map a <c>vector</c>
/// column without another package (D-33). Raw SQL bypasses <c>ApplyAuditFields</c>, so the time is passed in.
/// </summary>
public interface IMoveEmbeddingRepository
{
    /// <summary>Returns false when the row was already there for that model (same seed day, or same live move).</summary>
    Task<bool> InsertAsync(NewMoveEmbedding row, DateTimeOffset now, CancellationToken ct = default);

    /// <summary>
    /// The <paramref name="limit"/> rows made by <paramref name="model"/> nearest to
    /// <paramref name="vector"/>, closest first, leaving out <paramref name="excludeMoveId"/>'s own row.
    /// </summary>
    Task<List<NearestMove>> FindNearestAsync(
        float[] vector, string model, int limit, long excludeMoveId, CancellationToken ct = default);

    /// <summary>The seed days already stored for <paramref name="model"/>, as their <c>OccurredAt</c>.</summary>
    Task<HashSet<DateTimeOffset>> SeedTimesAsync(string model, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class MoveEmbeddingRepository(AurumDbContext db) : IMoveEmbeddingRepository
{
    public async Task<bool> InsertAsync(NewMoveEmbedding row, DateTimeOffset now, CancellationToken ct = default)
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

    public Task<List<NearestMove>> FindNearestAsync(
        float[] vector, string model, int limit, long excludeMoveId, CancellationToken ct = default)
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

    public async Task<HashSet<DateTimeOffset>> SeedTimesAsync(string model, CancellationToken ct = default) =>
        (await db.Database.SqlQuery<DateTimeOffset>($"""
            SELECT "OccurredAt" AS "Value" FROM move_embeddings
             WHERE "Source" = {MoveEmbeddingSources.Seed} AND "Model" = {model}
            """).ToListAsync(ct)).ToHashSet();

    // pgvector's text form, [0.1,0.2]. Invariant, so a comma is never a decimal point.
    private static string ToVectorText(float[] vector) =>
        "[" + string.Join(",", vector.Select(v => v.ToString("R", CultureInfo.InvariantCulture))) + "]";
}
