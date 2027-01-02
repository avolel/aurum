namespace Aurum.App.SharedKernel.Constants;

public static class QuotaConstants
{
    /// <summary>
    /// Requests left at which <c>QuotaHandler</c> starts warning: about 5 minutes of polls at the
    /// shipped 1-minute interval.
    /// </summary>
    public const int NearlyExhaustedAt = 5;
}
