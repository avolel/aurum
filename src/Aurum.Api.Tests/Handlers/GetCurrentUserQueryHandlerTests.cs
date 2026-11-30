using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Users.Handlers.Queries;
using Aurum.App.Application.Users.Queries;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;

namespace Aurum.Api.Tests.Handlers;

[Collection(PostgresCollection.Name)]
public class GetCurrentUserQueryHandlerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    public async Task InitializeAsync()
    {
        await using var db = fixture.CreateDbContext();
        await db.Users.ExecuteDeleteAsync(Ct);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Handle_WithExistingId_ReturnsDto()
    {
        long id;
        await using (var db = fixture.CreateDbContext())
        {
            var user = new User
            {
                UserName = "Alice",
                NormalizedUserName = "ALICE",
                PasswordHash = "hash",
                Role = UserRoles.Admin,
                Status = UserStatuses.Active,
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(Ct);
            id = user.Id;
        }

        await using var read = fixture.CreateDbContext();
        var dto = await new GetCurrentUserQueryHandler(read).Handle(new GetCurrentUserQuery(id), Ct);

        Assert.NotNull(dto);
        Assert.Equal((id, "Alice", UserRoles.Admin, UserStatuses.Active), (dto.Id, dto.UserName, dto.Role, dto.Status));
    }

    [Fact]
    public async Task Handle_WithMissingId_ReturnsNull()
    {
        await using var db = fixture.CreateDbContext();

        Assert.Null(await new GetCurrentUserQueryHandler(db).Handle(new GetCurrentUserQuery(-1), Ct));
    }
}
