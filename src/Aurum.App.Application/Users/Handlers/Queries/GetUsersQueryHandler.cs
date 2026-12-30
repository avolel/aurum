using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Queries;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Queries;

public sealed class GetUsersQueryHandler(IUserRepository users) : IRequestHandler<GetUsersQuery, IReadOnlyList<UserDto>>
{
    public async Task<IReadOnlyList<UserDto>> Handle(GetUsersQuery query, CancellationToken ct) =>
        await users.ListAsync(ct);
}
