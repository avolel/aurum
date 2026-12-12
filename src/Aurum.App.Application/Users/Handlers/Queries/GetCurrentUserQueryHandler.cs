using Aurum.App.DTOs.Users;
using Aurum.App.Application.Users.Queries;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Queries;

public sealed class GetCurrentUserQueryHandler(IUserRepository users) : IRequestHandler<GetCurrentUserQuery, UserDto?>
{
    public Task<UserDto?> Handle(GetCurrentUserQuery query, CancellationToken ct) =>
        users.FindByIdAsync(query.UserId, ct);
}
