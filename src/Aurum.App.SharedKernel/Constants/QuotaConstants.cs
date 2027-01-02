namespace Aurum.App.SharedKernel.Constants;

public static class QuotaConstants
{
    /// <summary>
    /// Requests left at which <c>QuotaHandler</c> starts warning: about 75 minutes of polls at the
    /// default 15-minute interval.
    /// </summary>
    public const int NearlyExhaustedAt = 5;
}
