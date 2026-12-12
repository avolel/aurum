using Aurum.App.Infrastructure.Data.Entities.Explanations;

namespace Aurum.App.Infrastructure.Data.Repositories.Explanations;

/// <summary>Writes <c>explanations</c>.</summary>
public interface IExplanationRepository
{
    /// <summary>Queues the move's explanation, waiting for the AI model. Saved by the caller's unit of work.</summary>
    void AddWaiting(long moveId);
}

/// <inheritdoc />
public sealed class ExplanationRepository(AurumDbContext db) : IExplanationRepository
{
    public void AddWaiting(long moveId) => db.Explanations.Add(new Explanation { MoveId = moveId });
}
