using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.PastMoves;
using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.Infrastructure.Data.Repositories.PastMoves;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.Api.Tests.Modules.PastMoves;

/// <summary><see cref="MoveEmbeddingRepository"/>'s raw SQL against <c>move_embeddings</c> (D-33), on the real pgvector.</summary>
[Collection(PostgresCollection.Name)]
public class MoveEmbeddingRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private const string Model = "nomic-embed-text";
    private static readonly DateTimeOffset Day1 = new(2013, 4, 15, 21, 0, 0, TimeSpan.Zero);

    // Emptied after too: other classes delete price_moves, which a live row here would block.
    public Task InitializeAsync() => fixture.ClearAsync("move_embeddings");

    public Task DisposeAsync() => fixture.ClearAsync("move_embeddings");

    /// <summary>768 numbers, zero except the given two, so the angle between vectors is easy to read.</summary>
    private static float[] Vector(float x, float y)
    {
        var vector = new float[768];
        vector[0] = x;
        vector[1] = y;
        return vector;
    }

    private async Task<bool> InsertSeedAsync(DateTimeOffset at, float[] vector, string model = Model)
    {
        await using var db = fixture.CreateDbContext();
        var row = NewMoveEmbedding.Seed(at, $"seed {at:u}", model, vector);
        return await new MoveEmbeddingRepository(db).InsertAsync(row, Day1, Ct);
    }

    private async Task<List<NearestMove>> NearestAsync(float[] vector, long excludeMoveId = -1)
    {
        await using var db = fixture.CreateDbContext();
        return await new MoveEmbeddingRepository(db).FindNearestAsync(vector, Model, limit: 5, excludeMoveId, Ct);
    }

    [Fact]
    public async Task Nearest_returns_closest_first_by_cosine_distance()
    {
        await InsertSeedAsync(Day1, Vector(0, 1));              // 90° away
        await InsertSeedAsync(Day1.AddDays(1), Vector(1, 0.1f)); // closest
        await InsertSeedAsync(Day1.AddDays(2), Vector(1, 1));    // 45° away

        var nearest = await NearestAsync(Vector(1, 0));

        Assert.Equal([Day1.AddDays(1), Day1.AddDays(2), Day1], nearest.Select(n => n.OccurredAt));
        Assert.True(nearest[0].Distance < nearest[1].Distance);
        Assert.Equal(1, nearest[2].Distance, precision: 5);
    }

    [Fact]
    public async Task Nearest_ignores_rows_from_another_model()
    {
        await InsertSeedAsync(Day1, Vector(1, 0), model: "another-model");
        await InsertSeedAsync(Day1.AddDays(1), Vector(0, 1));

        var nearest = await NearestAsync(Vector(1, 0));

        Assert.Equal(Day1.AddDays(1), Assert.Single(nearest).OccurredAt);
    }

    [Fact]
    public async Task Nearest_leaves_out_the_move_itself()
    {
        long moveId;
        await using (var db = fixture.CreateDbContext())
        {
            var move = new PriceMove
            {
                Direction = PriceEventDirection.Up,
                StartedAt = Day1,
                FirstEventAt = Day1,
                LastEventAt = Day1,
            };
            db.PriceMoves.Add(move);
            await db.SaveChangesAsync(Ct);
            moveId = move.Id;

            var live = NewMoveEmbedding.Live(moveId, Day1, "live", Model, Vector(1, 0));
            Assert.True(await new MoveEmbeddingRepository(db).InsertAsync(live, Day1, Ct));
        }

        await InsertSeedAsync(Day1.AddDays(-1), Vector(1, 1));

        var nearest = await NearestAsync(Vector(1, 0), excludeMoveId: moveId);

        // The seed row stays although its MoveId is null.
        Assert.Equal(MoveEmbeddingSources.Seed, Assert.Single(nearest).Source);

        await fixture.ClearAsync("move_embeddings");
        await using var cleanup = fixture.CreateDbContext();
        await cleanup.PriceMoves.Where(m => m.Id == moveId).ExecuteDeleteAsync(Ct);
    }

    [Fact]
    public async Task A_second_seed_row_for_the_same_day_and_model_is_skipped()
    {
        Assert.True(await InsertSeedAsync(Day1, Vector(1, 0)));
        Assert.False(await InsertSeedAsync(Day1, Vector(0, 1)));
        Assert.True(await InsertSeedAsync(Day1, Vector(0, 1), model: "another-model"));

        Assert.Single(await NearestAsync(Vector(1, 0)));
    }

    [Fact]
    public async Task The_HNSW_index_exists()
    {
        var definition = await fixture.IndexDefinitionAsync("IX_move_embeddings_Embedding");

        Assert.NotNull(definition);
        Assert.Contains("ON public.move_embeddings ", definition);
        Assert.Contains("USING hnsw", definition);
        Assert.Contains("vector_cosine_ops", definition);
    }
}
