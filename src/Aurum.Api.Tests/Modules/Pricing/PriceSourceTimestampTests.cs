using System.Net;
using System.Text;
using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// How each source reads the provider's timestamp.
/// </summary>
/// <remarks>
/// An unreadable one must be a <see cref="PriceSourceException"/>: <c>FailoverPriceFeed</c> takes
/// an <see cref="ArgumentException"/> for an invalid symbol and never tries the backups.
/// </remarks>
public class PriceSourceTimestampTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 18, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string, long> ImpossibleTimestamps()
    {
        var data = new TheoryData<string, long>();
        foreach (var code in new[] { ApiNinjasSource.SourceCode, GoldApiIoSource.SourceCode, MetalPriceApiSource.SourceCode })
        {
            data.Add(code, long.MaxValue);
            data.Add(code, Now.ToUnixTimeMilliseconds()); // milliseconds sent as seconds
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(ImpossibleTimestamps))]
    public async Task A_timestamp_too_large_to_be_a_date_is_a_bad_response(string code, long timestamp)
    {
        var ex = await Assert.ThrowsAsync<PriceSourceException>(
            () => Source(code, timestamp).GetLatestQuoteAsync(SupportedSymbol.Gold, CancellationToken.None));

        Assert.Equal(code, ex.SourceCode);
        Assert.Contains(timestamp.ToString(), ex.Message);
    }

    [Theory]
    [InlineData(ApiNinjasSource.SourceCode)]
    [InlineData(GoldApiIoSource.SourceCode)]
    [InlineData(MetalPriceApiSource.SourceCode)]
    public async Task A_valid_timestamp_becomes_the_observed_time(string code)
    {
        var observedAt = Now.AddMinutes(-15);

        var quote = await Source(code, observedAt.ToUnixTimeSeconds())
            .GetLatestQuoteAsync(SupportedSymbol.Gold, CancellationToken.None);

        Assert.Equal(observedAt, quote.ObservedAt);
    }

    private static IPriceSource Source(string code, long timestamp)
    {
        var clock = new FakeTimeProvider(Now);

        return code switch
        {
            ApiNinjasSource.SourceCode => new ApiNinjasSource(
                Client($$"""{"price":4349.5,"updated":{{timestamp}}}"""), clock, new ListAppLog<ApiNinjasSource>()),
            GoldApiIoSource.SourceCode => new GoldApiIoSource(
                Client($$"""{"price":4349.5,"timestamp":{{timestamp}}}"""), clock, new ListAppLog<GoldApiIoSource>()),
            _ => new MetalPriceApiSource(
                Client($$$"""{"success":true,"timestamp":{{{timestamp}}},"rates":{"USD":4349.5}}"""), clock, new ListAppLog<MetalPriceApiSource>()),
        };
    }

    private static HttpClient Client(string json) =>
        new(new CountingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        }))
        {
            BaseAddress = new Uri("https://price.test/"),
        };
}
