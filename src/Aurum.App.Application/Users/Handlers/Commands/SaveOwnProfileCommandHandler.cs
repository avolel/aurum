using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Commands;

public sealed class SaveOwnProfileCommandHandler(IUserRepository users)
    : IRequestHandler<SaveOwnProfileCommand, UserCommandOutcome>
{
    public async Task<UserCommandOutcome> Handle(SaveOwnProfileCommand command, CancellationToken ct)
    {
        await users.SaveProfileAsync(command.UserId, command.Profile, ct);
        return UserCommandOutcome.Done;
    }
}
