using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Users;

/// <summary>
/// The user reads and writes the session and user commands need. Names are matched by
/// <see cref="User.NormalizeUserName"/>, so callers pass the name as typed.
/// </summary>
public interface IUserRepository
{
    /// <summary>Tracked, because every caller changes the user it loads. Null if no such id.</summary>
    Task<User?> GetByIdAsync(long id, CancellationToken ct = default);

    /// <summary>
    /// Tracked, and the row stays locked (<c>FOR UPDATE</c>) until the caller's transaction ends.
    /// Null if no such name.
    /// </summary>
    /// <remarks>
    /// The lock is what stops a sign-in racing a lock or deactivate: whichever writes the row second
    /// waits for the first to commit, so it sees the other's result. Without a transaction it is
    /// released at once.
    /// </remarks>
    Task<User?> GetByUserNameForUpdateAsync(string userName, CancellationToken ct = default);

    Task<bool> UserNameExistsAsync(string userName, CancellationToken ct = default);

    /// <summary>False only before the first account, the one that may register without signing in.</summary>
    Task<bool> AnyAsync(CancellationToken ct = default);

    /// <summary>For the guard that refuses to lock or deactivate the last one.</summary>
    Task<int> CountActiveAdminsAsync(CancellationToken ct = default);

    /// <summary>Saved by the caller's unit of work.</summary>
    void Add(User user);
}

/// <inheritdoc />
public sealed class UserRepository(AurumDbContext db) : IUserRepository
{
    public Task<User?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<User?> GetByUserNameForUpdateAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);

        // Not composed with FirstOrDefault: EF would wrap the query, and the lock belongs on this SELECT.
        var rows = await db.Users
            .FromSql($"""SELECT * FROM users WHERE "NormalizedUserName" = {normalized} FOR UPDATE""")
            .ToListAsync(ct);
        return rows.SingleOrDefault();
    }

    public Task<bool> UserNameExistsAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);
        return db.Users.AsNoTracking().AnyAsync(u => u.NormalizedUserName == normalized, ct);
    }

    public Task<bool> AnyAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking().AnyAsync(ct);

    public Task<int> CountActiveAdminsAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .CountAsync(u => u.Role == UserRoles.Admin && u.Status == UserStatuses.Active, ct);

    public void Add(User user) => db.Users.Add(user);
}
