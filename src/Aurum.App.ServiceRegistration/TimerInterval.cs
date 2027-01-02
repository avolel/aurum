namespace Aurum.App.ServiceRegistration;

/// <summary>The startup check for every setting that a background timer waits on.</summary>
internal static class TimerInterval
{
    internal const string Rule = "must be more than zero and at most 49 days.";

    /// <summary>
    /// <c>PeriodicTimer</c> and <c>Task.Delay</c> throw above about 49.7 days, which would stop the
    /// host after it had started.
    /// </summary>
    internal static bool IsValid(TimeSpan interval) =>
        interval > TimeSpan.Zero && interval <= TimeSpan.FromDays(49);
}
