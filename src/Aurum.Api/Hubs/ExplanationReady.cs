namespace Aurum.Api.Hubs;

/// <summary>A move's explanation was saved. Only the id: the text is fetched over HTTP.</summary>
/// <param name="Status"><c>Published</c> or <c>AwaitingConfirmation</c>.</param>
public sealed record ExplanationReady(string Symbol, long ExplanationId, string Status);
