using System.Globalization;
using System.Security.Claims;

namespace Aurum.Api.Auth;

/// <summary>Reads what <see cref="SessionAuthenticationHandler"/> put on a signed-in request.</summary>
/// <remarks>
/// Only for actions that require sign-in: a missing claim there means the handler changed, so it
/// throws and the action's catch turns it into a 500.
/// </remarks>
internal static class SessionClaims
{
    /// <summary>Gets the user ID from the claims.</summary>
    /// <remarks>
    /// Throws if the user is not signed in or the claim is missing.
    /// </remarks>
    public static long UserId(this ClaimsPrincipal user) =>
        long.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!, CultureInfo.InvariantCulture);
   
    public static string SessionHash(this ClaimsPrincipal user) =>
        user.FindFirstValue(SessionAuthenticationHandler.SessionHashClaim)
        ?? throw new InvalidOperationException("The signed-in request has no session claim.");
}
