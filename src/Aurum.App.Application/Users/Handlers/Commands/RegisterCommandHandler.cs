using Aurum.App.Application.Users.Commands;
using Aurum.App.Application.Users.DTOs;
using Aurum.App.Infrastructure.Auth.Passwords;
using Aurum.App.Infrastructure.Data.Entities.Users;
using Aurum.App.Infrastructure.Data.Repositories;
using Aurum.App.Infrastructure.Data.Repositories.Users;
using Aurum.App.SharedKernel.Constants;
using MediatR;

namespace Aurum.App.Application.Users.Handlers.Commands;

public sealed class RegisterCommandHandler(IUserRepository users, IPasswordService passwords, IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterCommand, RegisterResult>
{
    public async Task<RegisterResult> Handle(RegisterCommand command, CancellationToken ct)
    {
        // Held until commit, so two registers on an empty table can't both find it empty and both
        // become Admin: the second waits, then finds a user and needs an Admin caller.
        await users.LockUserAdministrationAsync(ct);

        string role;
        if (!await users.AnyAsync(ct))
        {
            // The first account must be able to manage the rest, whatever role was asked for.
            role = UserRoles.Admin;
        }
        else if (command.CallerRole != UserRoles.Admin)
        {
            return new RegisterResult(UserCommandOutcome.Forbidden);
        }
        else
        {
            role = command.Role ?? UserRoles.User;
        }

        if (await users.UserNameExistsAsync(command.UserName, ct))
        {
            return new RegisterResult(UserCommandOutcome.NameTaken);
        }

        var userName = command.UserName.Trim();
        var user = new User
        {
            UserName = userName,
            NormalizedUserName = User.NormalizeUserName(userName),
            PasswordHash = passwords.Hash(command.Password),
            Role = role,
            Status = UserStatuses.Active,
        };
        users.Add(user);

        // Saved here, inside the transaction, because the reply needs the new Id and CreatedAt.
        await unitOfWork.SaveChangesAsync(ct);

        return new RegisterResult(
            UserCommandOutcome.Done, new UserDto(user.Id, user.UserName, user.Role, user.Status, user.CreatedAt));
    }
}
