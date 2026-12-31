using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;

namespace Aurum.App.ServiceRegistration;

/// <summary>
/// Limits on reading a reply's body. HttpClient reads it after the resilience pipeline has finished,
/// so no pipeline timeout covers it (D-13).
/// </summary>
internal static class ReplyLimits
{
    /// <summary>
    /// How much longer the client's timeout is than the pipeline's total, so it never cuts a retry short.
    /// </summary>
    internal static readonly TimeSpan BodyMargin = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Call after <c>AddStandardResilienceHandler</c>, which switches the client's timeout off.
    /// </summary>
    internal static void AddReplyLimits(this IHttpClientBuilder builder, int maxMegabytes) =>
        builder.ConfigureHttpClient(http =>
        {
            http.Timeout = new HttpStandardResilienceOptions().TotalRequestTimeout.Timeout + BodyMargin;
            http.MaxResponseContentBufferSize = maxMegabytes * 1024 * 1024;
        });
}
