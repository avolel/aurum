using Aurum.App.Application.Users.Commands;
using Aurum.App.DTOs.Users;
using Aurum.App.Infrastructure.Auth.Passwords;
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
        var isFirstAccount = !await users.AnyAsync(ct);
        if (isFirstAccount)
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

        if (await users.FindByUserNameAsync(command.UserName, ct) is not null)
        {
            return new RegisterResult(UserCommandOutcome.NameTaken);
        }

        var userName = command.UserName.Trim();
        // The first account chose its own password; an Admin chose every other one.
        users.Add(new NewUser(userName, passwords.Hash(command.Password), role, MustChangePassword: !isFirstAccount));

        // Saved here, inside the transaction, because the reply needs the new Id and CreatedAt.
        await unitOfWork.SaveChangesAsync(ct);

        var created = await users.FindByUserNameAsync(userName, ct)
            ?? throw new InvalidOperationException($"User '{userName}' was saved but can't be read back.");
        return new RegisterResult(UserCommandOutcome.Done, created);
    }
}
