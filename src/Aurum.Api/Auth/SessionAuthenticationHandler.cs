using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.Logging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Aurum.Api.Auth;

/// <summary>
/// Signs a request in from its session token: <c>Authorization: Bearer &lt;token&gt;</c>, or
/// <c>?access_token=</c> on <c>/hubs/*</c> only, because a browser can't set headers on a WebSocket.
/// </summary>
/// <remarks>
/// One of the two places the raw token exists (the other is the sign-in reply). It is hashed straight
/// away and never logged; the <see cref="SessionHashClaim"/> claim holds the hash.
/// </remarks>
internal sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    ISessionStore sessions,
    IAppLogService<SessionAuthenticationHandler> appLogService)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    public const string SchemeName = "Session";

    /// <summary>The session's hash, never the token. Sign-out revokes by it.</summary>
    public const string SessionHashClaim = "sid";

    /// <summary>
    /// Present while the user hasn't finished first-login setup. The access rules then refuse every
    /// endpoint not marked <see cref="AllowDuringSetupAttribute"/>.
    /// </summary>
    public const string SetupPendingClaim = "setup_pending";

    private const string HubPathPrefix = "/hubs";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var token = ReadToken();
        if (token is null)
        {
            // No credentials: anonymous, and the fallback policy decides whether that is allowed.
            return AuthenticateResult.NoResult();
        }

        var session = await sessions.GetAndSlideAsync(token, Context.RequestAborted);
        if (session is null)
        {
            // Nothing that identifies the token goes in the row: no token, hash or header.
            _ = appLogService.LogAsync(
                LogType.SecurityLog, "InvalidSession", "A bearer token matched no session.", 401, level: LogLevel.Warning);
            return AuthenticateResult.Fail("Invalid session.");
        }

        ClaimsIdentity identity = new(
            [
                new(ClaimTypes.NameIdentifier, session.UserId.ToString(CultureInfo.InvariantCulture)),
                new(SessionHashClaim, session.SessionHash),
                // No role during setup: POST /users is open to anonymous callers, so it skips the
                // access rules and trusts the role claim alone.
                session.SetupPending ? new(SetupPendingClaim, "true") : new(ClaimTypes.Role, session.Role),
            ],
            SchemeName);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    // RFC 9110 requires a 401 to say which scheme to use.
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return base.HandleChallengeAsync(properties);
    }

    private string? ReadToken()
    {
        if (AuthenticationHeaderValue.TryParse(Request.Headers[HeaderNames.Authorization], out var header)
            && string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(header.Parameter))
        {
            return header.Parameter;
        }

        // Only the hub may take the token in the URL: a query string ends up in proxy and browser history.
        // Keep Serilog's Microsoft.AspNetCore override at Warning or above: at Information the hosting
        // log prints request URLs, this token included, to the console.
        if (Request.Path.StartsWithSegments(HubPathPrefix)
            && Request.Query["access_token"].ToString() is { Length: > 0 } queryToken)
        {
            return queryToken;
        }

        return null;
    }
}
