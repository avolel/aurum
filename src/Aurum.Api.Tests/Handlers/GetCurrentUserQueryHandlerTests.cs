using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Users.Handlers.Queries;
using Aurum.App.Application.Users.Queries;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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

        var dto = await HandleAsync(id);

        Assert.NotNull(dto);
        Assert.Equal((id, "Alice", UserRoles.Admin, UserStatuses.Active), (dto.Id, dto.UserName, dto.Role, dto.Status));
    }

    [Fact]
    public async Task Handle_WithMissingId_ReturnsNull()
    {
        Assert.Null(await HandleAsync(-1));
    }

    private async Task<UserDto?> HandleAsync(long id)
    {
        await using var scope = fixture.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        return await new GetCurrentUserQueryHandler(users).Handle(new GetCurrentUserQuery(id), Ct);
    }
}
