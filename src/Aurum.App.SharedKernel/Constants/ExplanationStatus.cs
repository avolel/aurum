namespace Aurum.App.SharedKernel.Constants;

public static class ExplanationStatus
{
    /// <summary>Queued, not yet explained. The only status the worker picks up.</summary>
    public const string Waiting = "Waiting";

    /// <summary>Explained, and the check passed.</summary>
    public const string Published = "Published";

    /// <summary>Explained, but shown with a warning: the check failed or there were too few articles (BR-13).</summary>
    public const string AwaitingConfirmation = "AwaitingConfirmation";

    /// <summary>Gave up after the last attempt. <c>Reason</c> says why.</summary>
    public const string Failed = "Failed";

    /// <summary>Every status above, for the list's <c>status</c> filter.</summary>
    public static readonly IReadOnlyList<string> All = [Waiting, Published, AwaitingConfirmation, Failed];

    /// <summary>The column's length. <see cref="AwaitingConfirmation"/> is the longest, at 20.</summary>
    public const int MaxLength = 24;
}
