namespace Aurum.App.SharedKernel.Constants;

public static class PriceTickConstants
{
    /// <summary>
    /// How long TimescaleDB keeps ticks. The migration's <c>INTERVAL '30 days'</c> cannot refer to
    /// this, so <c>SchemaTests</c> checks the two agree.
    /// </summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);
}
