namespace Aurum.Api.Auth;

/// <summary>
/// Lets a user who hasn't finished first-login setup call this action. Every other signed-in endpoint
/// refuses them with a 403, so a new endpoint is closed to them unless marked on purpose.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class AllowDuringSetupAttribute : Attribute;
