using Aurum.App.Infrastructure.Data.Entities.Explanations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// Fails any save that adds an explanation, so a new move's grouping fails part way through.
/// </summary>
public sealed class FailingExplanationSaveInterceptor : SaveChangesInterceptor
{
    // RunContinuationsAsynchronously: the test's await must not resume on the poller's thread
    // before the throw below has happened.
    private readonly TaskCompletionSource _tripped = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when the failing save is reached.</summary>
    public Task Tripped => _tripped.Task;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var failing = eventData.Context!.ChangeTracker.Entries<Explanation>()
            .Any(x => x.State == EntityState.Added);

        if (!failing)
        {
            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        _tripped.TrySetResult();
        throw new DbUpdateException("Explanation save failed on purpose.");
    }
}
