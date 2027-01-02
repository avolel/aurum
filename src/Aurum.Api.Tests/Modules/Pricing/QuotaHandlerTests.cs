using System.Net;
using Aurum.App.Infrastructure.Pricing.Quota;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.Infrastructure.Data.Repositories.Quota;
using Aurum.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// What the HTTP boundary owes the ledger: two D-7 decisions enforced by nothing but the shape of
/// the code.
/// </summary>
/// <remarks>
/// Driven through a real <see cref="HttpClient"/>, which does its own exception handling, to prove
/// <see cref="QuotaExhaustedException"/> actually reaches <c>FailoverPriceFeed</c>'s catch clause.
/// </remarks>
[Collection(PostgresCollection.Name)]
public class QuotaHandlerTests(PostgresFixture fixture) : IAsyncLifetime
{
    private const string SourceCode = "test-handler-source";
    private static CancellationToken Ct => CancellationToken.None;
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero));

    public Task InitializeAsync() =>
        fixture.ExecuteSqlAsync($"""DELETE FROM api_quota_windows WHERE "SourceCode" = {SourceCode}""");

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>
    /// D-7, "Refunds on transport failure": a lease taken before a request that then fails in
    /// transit stays spent. An over-count costs one poll; an under-count can cost the month.
    /// </summary>
    /// <remarks>
    /// The executable form of a decision otherwise enforced by the absence of a catch block.
    /// </remarks>
    [Fact]
    public async Task Transport_failure_still_spends_the_lease()
    {
        using var client = NewClient(new CountingHandler(_ => throw new HttpRequestException("connection reset")));

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://example.invalid/price", Ct));

        Assert.Equal(1, await UsedAsync());
    }

    /// <summary>
    /// A provider 429 clamps the rest of the period and surfaces as the exception the poller
    /// sleeps on.
    /// </summary>
    [Fact]
    public async Task Provider_rejection_surfaces_as_QuotaExhausted()
    {
        var content = new DisposalTrackingContent();
        using var client = NewClient(new CountingHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = content,
        }));

        await Assert.ThrowsAsync<QuotaExhaustedException>(() => client.GetAsync("https://example.invalid/price", Ct));

        Assert.NotNull(Assert.Single(await WindowsAsync()).ProviderRejectedAt);

        // The handler throws instead of returning, so nothing downstream can dispose the response.
        Assert.True(content.Disposed);
    }

    /// <summary>
    /// On a plan with no monthly limit, a 429 comes back as an ordinary reply and the month stays
    /// open. The request still counts (D-48).
    /// </summary>
    [Fact]
    public async Task Too_many_requests_leaves_the_month_open_when_it_does_not_end_it()
    {
        using var client = NewClient(
            new CountingHandler(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)),
            tooManyRequestsEndsMonth: false);

        using var response = await client.GetAsync("https://example.invalid/price", Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(new StoredWindow(1, null), Assert.Single(await WindowsAsync()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Payment_required_always_ends_the_month(bool tooManyRequestsEndsMonth)
    {
        using var client = NewClient(
            new CountingHandler(_ => new HttpResponseMessage(HttpStatusCode.PaymentRequired)),
            tooManyRequestsEndsMonth);

        await Assert.ThrowsAsync<QuotaExhaustedException>(() => client.GetAsync("https://example.invalid/price", Ct));

        Assert.NotNull(Assert.Single(await WindowsAsync()).ProviderRejectedAt);
    }

    private HttpClient NewClient(HttpMessageHandler inner, bool tooManyRequestsEndsMonth = true)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(_clock);
        fixture.AddDatabase(services, _clock);
        services.AddScoped<IQuotaGovernor>(sp => new PostgresQuotaGovernor(
            sp.GetRequiredService<IQuotaWindowRepository>(), _clock, new ListAppLog<PostgresQuotaGovernor>(),
            TestPriceSources.For(SourceCode)));

        var provider = services.BuildServiceProvider();

        // As in PricingRegistration.AddPriceSource: a scope per request, because IHttpClientFactory pools
        // handlers far longer than a DbContext lives.
        var handler = new QuotaHandler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            SourceCode,
            tooManyRequestsEndsMonth,
            new ListAppLog<QuotaHandler>())
        {
            InnerHandler = inner,
        };

        return new HttpClient(handler);
    }

    private sealed record StoredWindow(int RequestsUsed, DateTimeOffset? ProviderRejectedAt);

    // By SQL: the repository's read needs the period key, which only the governor works out.
    private Task<List<StoredWindow>> WindowsAsync() => fixture.QueryAsync<StoredWindow>(
        $"""SELECT "RequestsUsed", "ProviderRejectedAt" FROM api_quota_windows WHERE "SourceCode" = {SourceCode}""");

    private async Task<int> UsedAsync() => (await WindowsAsync()).SingleOrDefault()?.RequestsUsed ?? 0;

    /// <summary>Content that records whether the handler disposed the response it discarded.</summary>
    private sealed class DisposalTrackingContent : HttpContent
    {
        public bool Disposed { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => Task.CompletedTask;

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
