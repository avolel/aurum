using System.Linq.Expressions;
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
/// The <c>ForUpdate</c> reads keep the user's row locked until the caller's transaction ends. That
/// is what stops a sign-in racing a lock, deactivate or password change: the second to reach the
/// row waits for the first to commit. A command that ends sessions must load its user this way
/// <b>before</b> calling <c>RevokeAllAsync</c>. Without a transaction the lock is released at once.
/// The <c>Set</c> methods, <see cref="DeactivateAsync"/> and <see cref="SaveProfileAsync"/> write at
/// once, inside the caller's transaction, and stamp <c>UpdatedAt</c> themselves.
/// </remarks>
public interface IUserRepository
{
    /// <summary>Locked (see remarks). Null if no such id.</summary>
    Task<UserCredentials?> GetByIdForUpdateAsync(long id, CancellationToken ct = default);

    /// <summary>Locked (see remarks). Null if no such name.</summary>
    Task<UserCredentials?> GetByUserNameForUpdateAsync(string userName, CancellationToken ct = default);

    /// <summary>Every user's id, in order, each row locked (see remarks). For signing everyone out.</summary>
    Task<List<long>> GetAllIdsForUpdateAsync(CancellationToken ct = default);

    /// <summary>
    /// Waits until no other transaction holds the user-administration lock, then holds it until this
    /// one ends. Register and status changes take it first, so their check-then-write steps (is the
    /// table empty, is this the last active Admin) can't interleave.
    /// </summary>
    Task LockUserAdministrationAsync(CancellationToken ct = default);

    /// <summary>Not locked. Null if no such name.</summary>
    Task<UserDto?> FindByUserNameAsync(string userName, CancellationToken ct = default);

    /// <summary>Not locked. Null if no such id.</summary>
    Task<UserDto?> FindByIdAsync(long id, CancellationToken ct = default);

    /// <summary>Not locked. Every user, oldest first, for the Admin's user list.</summary>
    Task<List<UserDto>> ListAsync(CancellationToken ct = default);

    /// <summary>False only before the first account, the one that may register without signing in.</summary>
    Task<bool> AnyAsync(CancellationToken ct = default);

    /// <summary>For the guard that refuses to lock or deactivate the last one.</summary>
    Task<int> CountActiveAdminsAsync(CancellationToken ct = default);

    /// <summary>Saved by the caller's unit of work.</summary>
    void Add(NewUser user);

    /// <param name="mustChangePassword">True when an Admin chose the password, false when the user did.</param>
    Task SetPasswordHashAsync(long id, string passwordHash, bool mustChangePassword, CancellationToken ct = default);

    /// <summary>
    /// The status and the two fields that go with a lock. Also clears <c>DeactivatedAt</c>, so use
    /// <see cref="DeactivateAsync"/> to deactivate. Sign-in and status changes use it.
    /// </summary>
    Task SetStatusAsync(long id, string status, int failedLoginCount, DateTimeOffset? lockedUntil,
        CancellationToken ct = default);

    /// <summary>Also clears any lock end time.</summary>
    Task DeactivateAsync(long id, DateTimeOffset deactivatedAt, CancellationToken ct = default);

    /// <summary>
    /// Creates or replaces the user's profile. Trims every value, and stores a blank display name or
    /// email as null.
    /// </summary>
    Task SaveProfileAsync(long userId, UserProfileDto profile, CancellationToken ct = default);
}

/// <inheritdoc />
public sealed class UserRepository(AurumDbContext db, TimeProvider clock) : IUserRepository
{
    // Any fixed number, unique among the app's advisory locks (this is the only one).
    private const long UserAdministrationLockKey = 4_207_310_001;

    // An expression, so EF turns it into SQL and reads only these columns.
    private static readonly Expression<Func<User, UserDto>> ToDto = u => new UserDto(
        u.Id, u.UserName, u.Role, u.Status, u.CreatedAt, u.MustChangePassword,
        u.Profile == null
            ? null
            : new UserProfileDto(u.Profile.FirstName, u.Profile.LastName, u.Profile.DisplayName, u.Profile.Email));

    public Task<UserCredentials?> GetByIdForUpdateAsync(long id, CancellationToken ct = default) =>
        SingleForUpdateAsync(db.Users.FromSql($"""SELECT * FROM users WHERE "Id" = {id} FOR UPDATE"""), ct);

    public Task<UserCredentials?> GetByUserNameForUpdateAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);
        return SingleForUpdateAsync(
            db.Users.FromSql($"""SELECT * FROM users WHERE "NormalizedUserName" = {normalized} FOR UPDATE"""), ct);
    }

    // In Id order, so two callers lock the rows in the same order and can't deadlock.
    // SqlQuery reads a scalar from a column named "Value".
    public Task<List<long>> GetAllIdsForUpdateAsync(CancellationToken ct = default) =>
        db.Database.SqlQuery<long>($"""SELECT "Id" AS "Value" FROM users ORDER BY "Id" FOR UPDATE""").ToListAsync(ct);

    // Mapped after the query, not in it: EF would wrap a composed query, and the lock belongs on this SELECT.
    private static async Task<UserCredentials?> SingleForUpdateAsync(IQueryable<User> forUpdate, CancellationToken ct) =>
        (await forUpdate.AsNoTracking().ToListAsync(ct))
        .Select(u => new UserCredentials(
            u.Id, u.Role, u.Status, u.PasswordHash, u.FailedLoginCount, u.LockedUntil, u.MustChangePassword))
        .SingleOrDefault();

    // Transaction-scoped: released at commit or rollback, so a failed command can't leave it held.
    public Task LockUserAdministrationAsync(CancellationToken ct = default) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({UserAdministrationLockKey})", ct);

    public Task<UserDto?> FindByUserNameAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);
        return db.Users.AsNoTracking()
            .Where(u => u.NormalizedUserName == normalized)
            .Select(ToDto)
            .FirstOrDefaultAsync(ct);
    }

    public Task<UserDto?> FindByIdAsync(long id, CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(ToDto)
            .FirstOrDefaultAsync(ct);

    public Task<List<UserDto>> ListAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .OrderBy(u => u.Id)
            .Select(ToDto)
            .ToListAsync(ct);

    public Task<bool> AnyAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking().AnyAsync(ct);

    public Task<int> CountActiveAdminsAsync(CancellationToken ct = default) =>
        db.Users.AsNoTracking()
            .CountAsync(u => u.Role == UserRoles.Admin && u.Status == UserStatuses.Active, ct);

    public void Add(NewUser user) => db.Users.Add(new User
    {
        UserName = user.UserName,
        NormalizedUserName = User.NormalizeUserName(user.UserName),
        PasswordHash = user.PasswordHash,
        Role = user.Role,
        Status = UserStatuses.Active,
        MustChangePassword = user.MustChangePassword,
    });

    public Task SetPasswordHashAsync(long id, string passwordHash, bool mustChangePassword, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        return db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.PasswordHash, passwordHash)
            .SetProperty(u => u.MustChangePassword, mustChangePassword)
            .SetProperty(u => u.UpdatedAt, now), ct);
    }

    public Task SetStatusAsync(long id, string status, int failedLoginCount, DateTimeOffset? lockedUntil,
        CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        return db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.Status, status)
            .SetProperty(u => u.FailedLoginCount, failedLoginCount)
            .SetProperty(u => u.LockedUntil, lockedUntil)
            .SetProperty(u => u.DeactivatedAt, (DateTimeOffset?)null)
            .SetProperty(u => u.UpdatedAt, now), ct);
    }

    public Task DeactivateAsync(long id, DateTimeOffset deactivatedAt, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        return db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.Status, UserStatuses.Deactivated)
            .SetProperty(u => u.LockedUntil, (DateTimeOffset?)null)
            .SetProperty(u => u.DeactivatedAt, deactivatedAt)
            .SetProperty(u => u.UpdatedAt, now), ct);
    }

    // One statement, so two first saves at once can't both find no row and both insert.
    public Task SaveProfileAsync(long userId, UserProfileDto profile, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        return db.Database.ExecuteSqlAsync($"""
            INSERT INTO user_profiles
                ("UserId", "FirstName", "LastName", "DisplayName", "Email", "CreatedAt", "UpdatedAt")
            VALUES ({userId}, {profile.FirstName.Trim()}, {profile.LastName.Trim()},
                    {TrimToNull(profile.DisplayName)}, {TrimToNull(profile.Email)}, {now}, {now})
            ON CONFLICT ("UserId") DO UPDATE
               SET "FirstName"   = EXCLUDED."FirstName",
                   "LastName"    = EXCLUDED."LastName",
                   "DisplayName" = EXCLUDED."DisplayName",
                   "Email"       = EXCLUDED."Email",
                   "UpdatedAt"   = EXCLUDED."UpdatedAt"
            """, ct);
    }

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
