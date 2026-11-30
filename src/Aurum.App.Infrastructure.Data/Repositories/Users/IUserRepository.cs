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

    /// <summary>Tracked, because sign-in updates the failure count. Null if no such name.</summary>
    Task<User?> GetByUserNameAsync(string userName, CancellationToken ct = default);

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

    public Task<User?> GetByUserNameAsync(string userName, CancellationToken ct = default)
    {
        var normalized = User.NormalizeUserName(userName);
        return db.Users.FirstOrDefaultAsync(u => u.NormalizedUserName == normalized, ct);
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
