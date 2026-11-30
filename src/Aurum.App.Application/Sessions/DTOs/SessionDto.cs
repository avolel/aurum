namespace Aurum.App.Application.Sessions.DTOs;

/// <summary>The sign-in reply: the only place the raw token leaves the server.</summary>
/// <param name="ExpiresAt">When the session ends if no request arrives before then; each request moves it.</param>
public sealed record SessionDto(string Token, DateTimeOffset ExpiresAt)
{
    // A record prints every property; this keeps the token out of anything that prints the reply.
    public override string ToString() => $"{nameof(SessionDto)} {{ ExpiresAt = {ExpiresAt:O} }}";
}
