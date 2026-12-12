using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.App.Infrastructure.Data.Repositories.Users;

/// <summary>
/// The user reads and writes the session and user commands need. Names are matched by
/// <see cref="User.NormalizeUserName"/>, so callers pass the name as typed.
/// </summary>
/// <remarks>
/// The <c>ForUpdate</c> reads return a tracked user and keep its row locked until the caller's
/// transaction ends. That is what stops a sign-in racing a lock, deactivate or password change: the
/// second to reach the row waits for the first to commit. A command that ends sessions must load
/// its user this way <b>before</b> calling <c>RevokeAllAsync</c>; its changes are saved only after
/// it returns, so the lock is what covers the gap. Without a transaction the lock is released at once.
/// </remarks>
public interface IUserRepository
{
    /// <summary>Locked (see remarks). Null if no such id.</summary>
    Task<User?> GetByIdForUpdateAsync(long id, CancellationToken ct = default);

    /// <summary>Locked (see remarks). Null if no such name.</summary>
    Task<User?> GetByUserNameForUpdateAsync(string userName, CancellationToken ct = default);

    /// <summary>
    /// Waits until no other transaction holds the user-administration lock, then holds it until this
    /// one ends. Register and status changes take it first, so their check-then-write steps (is the
    /// table empty, is this the last active Admin) can't interleave.
    /// </summary>
    Task LockUserAdministrationAsync(CancellationToken ct = default);

    Task<bool> UserNameExistsAsync(string userName, CancellationToken ct = default);

    /// <summary>Not locked. Null if no such id.</summary>
    Task<UserDto?> FindByIdAsync(long id, CancellationToken ct = default);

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
    // Any fixed number, unique among the app's advisory locks (this is the only one).
    private const long UserAdministrationLockKey = 4_207_310_001;

    // Not composed with FirstOrDefault: EF would wrap the query, and the lock belongs on this SELECT.
    public async Task<User?> GetByIdForUpdateAsync(long id, CancellationToken ct = default) =>
        (await db.Users.FromSql($"""SELECT * FROM users WHERE "Id" = {id} FOR UPDATE""").ToListAsync(ct))
        .SingleOrDefault();

    public async Task<User?> GetByUserNameForUpdateAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);
        return (await db.Users
                .FromSql($"""SELECT * FROM users WHERE "NormalizedUserName" = {normalized} FOR UPDATE""")
                .ToListAsync(ct))
            .SingleOrDefault();
    }

    // Transaction-scoped: released at commit or rollback, so a failed command can't leave it held.
    public Task LockUserAdministrationAsync(CancellationToken ct = default) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({UserAdministrationLockKey})", ct);

    public Task<bool> UserNameExistsAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);
        return db.Users.AsNoTracking().AnyAsync(u => u.NormalizedUserName == normalized, ct);
    }

    public Task<UserDto?> FindByIdAsync(long id, CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new UserDto(u.Id, u.UserName, u.Role, u.Status, u.CreatedAt))
            .FirstOrDefaultAsync(ct);

    public Task<bool> AnyAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking().AnyAsync(ct);

    public Task<int> CountActiveAdminsAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .CountAsync(u => u.Role == UserRoles.Admin && u.Status == UserStatuses.Active, ct);

    public void Add(User user) => db.Users.Add(user);
}
