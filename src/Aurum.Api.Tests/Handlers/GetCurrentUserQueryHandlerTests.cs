using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Application.Users.Handlers.Queries;
using Aurum.App.Application.Users.Queries;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Handlers;

[Collection(PostgresCollection.Name)]
public class GetCurrentUserQueryHandlerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    public Task InitializeAsync() => fixture.ClearAsync("users");

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Handle_WithExistingId_ReturnsDto()
    {
        long id;
        await using (var scope = fixture.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            users.Add(new NewUser("Alice", "hash", UserRoles.Admin, false));
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(Ct);
            id = (await users.FindByUserNameAsync("Alice", Ct))!.Id;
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
