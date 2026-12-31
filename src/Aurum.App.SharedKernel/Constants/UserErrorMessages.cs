namespace Aurum.App.SharedKernel.Constants;

public static class UserErrorMessages
{
    // One message for every refusal, so the reply never says whether the name exists.
    public const string SignInFailedMessage = "The user name or password is wrong, or the account can't sign in.";

    public const string UserNotFoundMessage = "No user has that id.";

    public const string RegisterNeedsAdminMessage = "Only an Admin can create users once the first account exists.";

    public const string UserNameTakenMessage = "That user name is already in use.";

    public const string WrongCurrentPasswordMessage = "The current password is wrong.";

    public const string LastActiveAdminMessage =
        "This is the only active Admin. Make another user an Admin before locking or deactivating this one.";

    public const string UserDeactivatedMessage = "The user is deactivated. Reactivate the account first.";

    public const string SetupNotNeededMessage = "This account is already set up. Change the password on the Account page.";

    public const string SamePasswordMessage = "The new password must be different from the temporary one.";
}
