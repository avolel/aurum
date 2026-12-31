namespace Aurum.App.SharedKernel.Constants;

public static class UserConstants
{
    // The column lengths. The user validators will read the same numbers, so an over-long name is a
    // 400 rather than a database error.
    public const int MaxUserNameLength = 64;

    // PasswordHasher's current format is 84 characters; the room is for a later format.
    public const int MaxPasswordHashLength = 256;

    public const int MaxRoleLength = 16;
    public const int MaxStatusLength = 16;

    // First, last and display name.
    public const int MaxProfileNameLength = 64;

    // The longest address email can deliver to.
    public const int MaxEmailLength = 254;
}
