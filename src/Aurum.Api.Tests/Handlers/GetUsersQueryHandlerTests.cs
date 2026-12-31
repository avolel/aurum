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
public class GetUsersQueryHandlerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private static CancellationToken Ct => CancellationToken.None;

    public Task InitializeAsync() => fixture.ClearAsync("users");

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Handle_WithUsers_ReturnsEveryOneOldestFirst()
    {
        await using (var scope = fixture.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            users.Add(new NewUser("Alice", "hash", UserRoles.Admin, false));
            await unitOfWork.SaveChangesAsync(Ct);
            users.Add(new NewUser("Bob", "hash", UserRoles.User, false));
            await unitOfWork.SaveChangesAsync(Ct);
        }

        var list = await HandleAsync();

        Assert.Equal(
            [("Alice", UserRoles.Admin, UserStatuses.Active), ("Bob", UserRoles.User, UserStatuses.Active)],
            list.Select(u => (u.UserName, u.Role, u.Status)));
    }

    [Fact]
    public async Task Handle_WithNoUsers_ReturnsAnEmptyList()
    {
        Assert.Empty(await HandleAsync());
    }

    private async Task<IReadOnlyList<UserDto>> HandleAsync()
    {
        await using var scope = fixture.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        return await new GetUsersQueryHandler(users).Handle(new GetUsersQuery(), Ct);
    }
}
