using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Aurum.Api.Tests.Modules.Users;

/// <remarks>Each step uses a fresh <c>DbContext</c>, as each request would.</remarks>
[Collection(PostgresCollection.Name)]
public class UserRepositoryTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    public async Task InitializeAsync()
    {
        await using var db = fixture.CreateDbContext();
        await db.Users.ExecuteDeleteAsync(Ct);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static User NewUser(string userName, string role = UserRoles.User, string status = UserStatuses.Active) => new()
    {
        UserName = userName,
        NormalizedUserName = User.NormalizeUserName(userName),
        PasswordHash = "not-a-real-hash",
        Role = role,
        Status = status,
    };

    private async Task<long> SeedAsync(User user)
    {
        await using var db = fixture.CreateDbContext();
        new UserRepository(db).Add(user);
        await db.SaveChangesAsync(Ct);
        return user.Id;
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_DifferentCaseAndSpaces_FindsUser()
    {
        await SeedAsync(NewUser("Admin"));
        await using var db = fixture.CreateDbContext();

        var user = await new UserRepository(db).GetByUserNameForUpdateAsync("  aDMIN ", Ct);

        Assert.NotNull(user);
        Assert.Equal("Admin", user.UserName);
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_UnknownName_ReturnsNull()
    {
        await using var db = fixture.CreateDbContext();

        Assert.Null(await new UserRepository(db).GetByUserNameForUpdateAsync("nobody", Ct));
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_ChangedUser_SavesWithoutAttach()
    {
        // Sign-in changes the failure count on the user it loads, so it must come back tracked.
        var id = await SeedAsync(NewUser("alice"));

        await using (var db = fixture.CreateDbContext())
        {
            var user = await new UserRepository(db).GetByUserNameForUpdateAsync("alice", Ct);
            user!.FailedLoginCount = 2;
            await db.SaveChangesAsync(Ct);
        }

        await using var check = fixture.CreateDbContext();
        Assert.Equal(2, (await check.Users.AsNoTracking().SingleAsync(u => u.Id == id, Ct)).FailedLoginCount);
    }

    [Fact]
    public async Task GetByUserNameForUpdateAsync_InOpenTransaction_OtherWriterWaitsForCommit()
    {
        // The guarantee sign-in relies on: a lock command's UPDATE can't land until sign-in commits.
        var id = await SeedAsync(NewUser("alice"));
        await using var signIn = fixture.CreateDbContext();
        await using var transaction = await signIn.Database.BeginTransactionAsync(Ct);
        await new UserRepository(signIn).GetByUserNameForUpdateAsync("alice", Ct);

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
        await SeedAsync(NewUser("Admin"));

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync(NewUser("admin")));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_ChangedUser_SavesWithoutAttach()
    {
        // Sign-in and the status command change the user they load, so it must come back tracked.
        var id = await SeedAsync(NewUser("alice"));

        await using (var db = fixture.CreateDbContext())
        {
            var user = await new UserRepository(db).GetByIdForUpdateAsync(id, Ct);
            user!.FailedLoginCount = 3;
            await db.SaveChangesAsync(Ct);
        }

        await using var check = fixture.CreateDbContext();
        Assert.Equal(3, (await check.Users.AsNoTracking().SingleAsync(u => u.Id == id, Ct)).FailedLoginCount);
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_UnknownId_ReturnsNull()
    {
        await using var db = fixture.CreateDbContext();

        Assert.Null(await new UserRepository(db).GetByIdForUpdateAsync(-1, Ct));
    }

    [Fact]
    public async Task GetByIdForUpdateAsync_InOpenTransaction_OtherWriterWaitsForCommit()
    {
        // Lock, deactivate and password changes rely on this: a sign-in's UPDATE waits for their commit.
        var id = await SeedAsync(NewUser("alice"));
        await using var command = fixture.CreateDbContext();
        await using var transaction = await command.Database.BeginTransactionAsync(Ct);
        await new UserRepository(command).GetByIdForUpdateAsync(id, Ct);

        await using var signIn = fixture.CreateDbContext();
        var update = signIn.Users.Where(u => u.Id == id)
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
        await new UserRepository(first).LockUserAdministrationAsync(Ct);

        await using var second = fixture.CreateDbContext();
        await using var secondTransaction = await second.Database.BeginTransactionAsync(Ct);
        var secondLock = new UserRepository(second).LockUserAdministrationAsync(Ct);

        await Task.Delay(TimeSpan.FromMilliseconds(500));
        Assert.False(secondLock.IsCompleted, "The second transaction took the lock while the first held it.");

        await firstTransaction.CommitAsync(Ct);
        await secondLock.WaitAsync(TimeSpan.FromSeconds(10));
        await secondTransaction.CommitAsync(Ct);
    }

    [Fact]
    public async Task UserNameExistsAsync_DifferentCase_ReturnsTrue()
    {
        await SeedAsync(NewUser("alice"));
        await using var db = fixture.CreateDbContext();
        var users = new UserRepository(db);

        Assert.True(await users.UserNameExistsAsync("ALICE", Ct));
        Assert.False(await users.UserNameExistsAsync("bob", Ct));
    }

    [Fact]
    public async Task AnyAsync_EmptyThenOneUser_FalseThenTrue()
    {
        await using (var db = fixture.CreateDbContext())
        {
            Assert.False(await new UserRepository(db).AnyAsync(Ct));
        }

        await SeedAsync(NewUser("alice"));

        await using var after = fixture.CreateDbContext();
        Assert.True(await new UserRepository(after).AnyAsync(Ct));
    }

    [Fact]
    public async Task CountActiveAdminsAsync_MixedUsers_CountsOnlyActiveAdmins()
    {
        await SeedAsync(NewUser("admin1", UserRoles.Admin));
        await SeedAsync(NewUser("admin2", UserRoles.Admin));
        await SeedAsync(NewUser("locked-admin", UserRoles.Admin, UserStatuses.Locked));
        await SeedAsync(NewUser("gone-admin", UserRoles.Admin, UserStatuses.Deactivated));
        await SeedAsync(NewUser("alice"));
        await using var db = fixture.CreateDbContext();

        Assert.Equal(2, await new UserRepository(db).CountActiveAdminsAsync(Ct));
    }
}
