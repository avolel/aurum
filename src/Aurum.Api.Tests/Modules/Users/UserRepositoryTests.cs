using Aurum.Api.Tests.Infrastructure;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Data;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace Aurum.Api.Tests.Modules.Users;

/// <remarks>Each step uses a fresh <c>DbContext</c>, as each request would.</remarks>
[Collection(PostgresCollection.Name)]
public class UserRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));

    public async Task InitializeAsync()
    {
        await using var db = fixture.CreateDbContext();
        await db.Users.ExecuteDeleteAsync(Ct);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private UserRepository Repository(AurumDbContext db) => new(db, _clock);

    private async Task<long> SeedAsync(string userName, string role = UserRoles.User, string status = UserStatuses.Active)
    {
        await using var db = fixture.CreateDbContext(_clock);
        var users = Repository(db);
        users.Add(new NewUser(userName, "not-a-real-hash", role, MustChangePassword: true));
        await db.SaveChangesAsync(Ct);

        var id = (await users.FindByUserNameAsync(userName, Ct))!.Id;
        if (status != UserStatuses.Active)
        {
            await users.SetStatusAsync(id, status, 0, null, Ct);
        }

        return id;
    }

    private async Task<(string Hash, string Status, int Failed, DateTimeOffset? Until, DateTimeOffset? DeactivatedAt, DateTimeOffset UpdatedAt)>
        RowAsync(long id)
    {
        await using var db = fixture.CreateDbContext();
        var u = await db.Users.AsNoTracking().SingleAsync(u => u.Id == id, Ct);
        return (u.PasswordHash, u.Status, u.FailedLoginCount, u.LockedUntil, u.DeactivatedAt, u.UpdatedAt);
    }

    [Fact]
    public async Task Add_NewUser_StoresNormalizedNameAndStartsActive()
    {
        var id = await SeedAsync("Alice", UserRoles.Admin);
        await using var db = fixture.CreateDbContext();

        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == id, Ct);

        Assert.Equal(("Alice", "ALICE", UserRoles.Admin, UserStatuses.Active, _clock.GetUtcNow()),
            (user.UserName, user.NormalizedUserName, user.Role, user.Status, user.CreatedAt));
    }

    [Fact]
    public async Task DeleteUser_WithProfile_DeletesTheProfileToo()
    {
        // Test cleanup relies on this: it deletes from users alone.
        var id = await SeedAsync("alice");
        await using var db = fixture.CreateDbContext(_clock);
        db.UserProfiles.Add(new UserProfile { UserId = id, FirstName = "Alice", LastName = "Smith" });
        await db.SaveChangesAsync(Ct);
        Assert.Equal("Alice", (await db.Users.AsNoTracking().Include(u => u.Profile).SingleAsync(Ct)).Profile!.FirstName);

        await db.Users.ExecuteDeleteAsync(Ct);

        Assert.False(await db.UserProfiles.AnyAsync(Ct));
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_DifferentCaseAndSpaces_FindsUser()
    {
        var id = await SeedAsync("Admin");
        await using var db = fixture.CreateDbContext();

        var user = await Repository(db).GetByUserNameForUpdateAsync("  aDMIN ", Ct);

        Assert.Equal(new UserCredentials(id, UserRoles.User, UserStatuses.Active, "not-a-real-hash", 0, null, true), user);
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_UnknownName_ReturnsNull()
    {
        await using var db = fixture.CreateDbContext();

        Assert.Null(await Repository(db).GetByUserNameForUpdateAsync("nobody", Ct));
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_InOpenTransaction_OtherWriterWaitsForCommit()
    {
        // The guarantee sign-in relies on: a lock command's UPDATE can't land until sign-in commits.
        var id = await SeedAsync("alice");
        await using var signIn = fixture.CreateDbContext();
        await using var transaction = await signIn.Database.BeginTransactionAsync(Ct);
        await Repository(signIn).GetByUserNameForUpdateAsync("alice", Ct);

        await using var lockCommand = fixture.CreateDbContext();
        var update = lockCommand.Users.Where(u => u.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Status, UserStatuses.Locked), Ct);

        // Long enough for an unblocked UPDATE on a one-row table to finish many times over.
        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Assert.False(update.IsCompleted, "The UPDATE ran while the row should have been locked.");

        await transaction.CommitAsync(Ct);
        Assert.Equal(1, await update.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Add_SameNameDifferentCase_UniqueIndexRejects()
    {
        await SeedAsync("Admin");

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync("admin"));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_LockedAdmin_ReturnsTheLockState()
    {
        var until = _clock.GetUtcNow().AddMinutes(15);
        var id = await SeedAsync("alice", UserRoles.Admin);
        await using var db = fixture.CreateDbContext();
        var users = Repository(db);
        await users.SetStatusAsync(id, UserStatuses.Locked, 5, until, Ct);

        var user = await users.GetByIdForUpdateAsync(id, Ct);

        Assert.Equal(new UserCredentials(id, UserRoles.Admin, UserStatuses.Locked, "not-a-real-hash", 5, until, true), user);
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_UnknownId_ReturnsNull()
    {
        await using var db = fixture.CreateDbContext();

        Assert.Null(await Repository(db).GetByIdForUpdateAsync(-1, Ct));
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_InOpenTransaction_OtherWriterWaitsForCommit()
    {
        // Lock, deactivate and password changes rely on this: a sign-in's UPDATE waits for their commit.
        var id = await SeedAsync("alice");
        await using var command = fixture.CreateDbContext();
        await using var transaction = await command.Database.BeginTransactionAsync(Ct);
        await Repository(command).GetByIdForUpdateAsync(id, Ct);

        await using var signIn = fixture.CreateDbContext();
        var update = signIn.Users.Where(u => u.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedLoginCount, 0), Ct);

        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Assert.False(update.IsCompleted, "The UPDATE ran while the row should have been locked.");

        await transaction.CommitAsync(Ct);
        Assert.Equal(1, await update.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task GetAllIdsForUpdateAsync_SeveralUsers_ReturnsEveryIdInOrder()
    {
        var alice = await SeedAsync("alice");
        var admin = await SeedAsync("admin", UserRoles.Admin);
        var locked = await SeedAsync("locked", status: UserStatuses.Locked);
        await using var db = fixture.CreateDbContext();

        Assert.Equal([alice, admin, locked], await Repository(db).GetAllIdsForUpdateAsync(Ct));
    }

    [Fact]
    public async Task GetAllIdsForUpdateAsync_InOpenTransaction_OtherWriterWaitsForCommit()
    {
        // Signing everyone out relies on this: a sign-in under way on any row finishes first.
        await SeedAsync("alice");
        var bob = await SeedAsync("bob");
        await using var command = fixture.CreateDbContext();
        await using var transaction = await command.Database.BeginTransactionAsync(Ct);
        await Repository(command).GetAllIdsForUpdateAsync(Ct);

        await using var signIn = fixture.CreateDbContext();
        var update = signIn.Users.Where(u => u.Id == bob)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedLoginCount, 0), Ct);

        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Assert.False(update.IsCompleted, "The UPDATE ran while the row should have been locked.");

        await transaction.CommitAsync(Ct);
        Assert.Equal(1, await update.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task LockUserAdministrationAsync_HeldByOpenTransaction_SecondTakerWaitsForCommit()
    {
        // Register and status changes rely on this to run their check-then-write one at a time.
        await using var first = fixture.CreateDbContext();
        await using var firstTransaction = await first.Database.BeginTransactionAsync(Ct);
        await Repository(first).LockUserAdministrationAsync(Ct);

        await using var second = fixture.CreateDbContext();
        await using var secondTransaction = await second.Database.BeginTransactionAsync(Ct);
        var secondLock = Repository(second).LockUserAdministrationAsync(Ct);

        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Assert.False(secondLock.IsCompleted, "The second transaction took the lock while the first held it.");

        await firstTransaction.CommitAsync(Ct);
        await secondLock.WaitAsync(TimeSpan.FromSeconds(10));
        await secondTransaction.CommitAsync(Ct);
    }

    [Fact]
    public async Task FindByUserNameAsync_DifferentCase_FindsUserElseNull()
    {
        var id = await SeedAsync("alice");
        await using var db = fixture.CreateDbContext();
        var users = Repository(db);

        Assert.Equal(new UserDto(id, "alice", UserRoles.User, UserStatuses.Active, _clock.GetUtcNow(), true, null),
            await users.FindByUserNameAsync("ALICE", Ct));
        Assert.Null(await users.FindByUserNameAsync("bob", Ct));
    }

    [Fact]
    public async Task SetPasswordHashAsync_ExistingUser_WritesHashFlagAndUpdatedAt()
    {
        var id = await SeedAsync("alice");
        _clock.Advance(TimeSpan.FromHours(1));
        await using var db = fixture.CreateDbContext();

        await Repository(db).SetPasswordHashAsync(id, "new-hash", mustChangePassword: false, Ct);

        var row = await RowAsync(id);
        Assert.Equal(("new-hash", _clock.GetUtcNow()), (row.Hash, row.UpdatedAt));
        Assert.False((await Repository(db).FindByIdAsync(id, Ct))!.MustChangePassword);
    }

    [Fact]
    public async Task SetStatusAsync_ExistingUser_WritesTheLockFieldsAndUpdatedAt()
    {
        var id = await SeedAsync("alice");
        _clock.Advance(TimeSpan.FromHours(1));
        var until = _clock.GetUtcNow().AddMinutes(15);
        await using var db = fixture.CreateDbContext();

        await Repository(db).SetStatusAsync(id, UserStatuses.Locked, 5, until, Ct);

        var row = await RowAsync(id);
        Assert.Equal((UserStatuses.Locked, 5, until, _clock.GetUtcNow()), (row.Status, row.Failed, row.Until, row.UpdatedAt));
    }

    [Fact]
    public async Task DeactivateAsync_AutoLockedUser_ClearsTheEndTimeAndStampsBoth()
    {
        var id = await SeedAsync("alice");
        await using var db = fixture.CreateDbContext();
        var users = Repository(db);
        await users.SetStatusAsync(id, UserStatuses.Locked, 5, _clock.GetUtcNow().AddMinutes(15), Ct);
        _clock.Advance(TimeSpan.FromHours(1));
        var at = _clock.GetUtcNow().AddMinutes(-5);

        await users.DeactivateAsync(id, at, Ct);

        var row = await RowAsync(id);
        Assert.Equal((UserStatuses.Deactivated, 5, null, at, _clock.GetUtcNow()),
            (row.Status, row.Failed, row.Until, row.DeactivatedAt, row.UpdatedAt));
    }

    [Fact]
    public async Task SetStatusAsync_DeactivatedUser_ClearsDeactivatedAt()
    {
        var id = await SeedAsync("alice");
        await using var db = fixture.CreateDbContext();
        var users = Repository(db);
        await users.DeactivateAsync(id, _clock.GetUtcNow(), Ct);

        await users.SetStatusAsync(id, UserStatuses.Active, 0, null, Ct);

        var row = await RowAsync(id);
        Assert.Equal((UserStatuses.Active, null), (row.Status, row.DeactivatedAt));
    }

    [Fact]
    public async Task SaveProfileAsync_Twice_AddsThenReplacesAndKeepsCreatedAt()
    {
        var id = await SeedAsync("alice");
        await using var db = fixture.CreateDbContext();
        var users = Repository(db);
        var createdAt = _clock.GetUtcNow();

        await users.SaveProfileAsync(id, new UserProfileDto(" Alice ", " Smith ", " Al ", " alice@example.com "), Ct);
        Assert.Equal(new UserProfileDto("Alice", "Smith", "Al", "alice@example.com"), (await users.FindByIdAsync(id, Ct))!.Profile);

        _clock.Advance(TimeSpan.FromHours(1));
        await users.SaveProfileAsync(id, new UserProfileDto("Alicia", "Jones", " ", ""), Ct);

        Assert.Equal(new UserProfileDto("Alicia", "Jones", null, null), (await users.FindByIdAsync(id, Ct))!.Profile);
        var row = await db.UserProfiles.AsNoTracking().SingleAsync(Ct);
        Assert.Equal((createdAt, _clock.GetUtcNow()), (row.CreatedAt, row.UpdatedAt));
    }

    [Fact]
    public async Task SaveProfileAsync_TwoUsersSameEmail_BothSaved()
    {
        var alice = await SeedAsync("alice");
        var bob = await SeedAsync("bob");
        await using var db = fixture.CreateDbContext();
        var users = Repository(db);

        await users.SaveProfileAsync(alice, new UserProfileDto("Alice", "Smith", null, "home@example.com"), Ct);
        await users.SaveProfileAsync(bob, new UserProfileDto("Bob", "Smith", null, "home@example.com"), Ct);

        Assert.Equal(["Alice", "Bob"], (await users.ListAsync(Ct)).Select(u => u.Profile!.FirstName));
    }

    [Fact]
    public async Task AnyAsync_EmptyThenOneUser_FalseThenTrue()
    {
        await using (var db = fixture.CreateDbContext())
        {
            Assert.False(await Repository(db).AnyAsync(Ct));
        }

        await SeedAsync("alice");

        await using var after = fixture.CreateDbContext();
        Assert.True(await Repository(after).AnyAsync(Ct));
    }

    [Fact]
    public async Task CountActiveAdminsAsync_MixedUsers_CountsOnlyActiveAdmins()
    {
        await SeedAsync("admin1", UserRoles.Admin);
        await SeedAsync("admin2", UserRoles.Admin);
        await SeedAsync("locked-admin", UserRoles.Admin, UserStatuses.Locked);
        await SeedAsync("gone-admin", UserRoles.Admin, UserStatuses.Deactivated);
        await SeedAsync("alice");
        await using var db = fixture.CreateDbContext();

        Assert.Equal(2, await Repository(db).CountActiveAdminsAsync(Ct));
    }
}
