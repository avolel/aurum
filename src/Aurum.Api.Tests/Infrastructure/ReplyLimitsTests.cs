using System.Net;
using Aurum.App.Infrastructure.Pricing.Macro;
using Aurum.App.Infrastructure.Pricing.News;
using Aurum.App.ServiceRegistration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// The time and size limits on the news, FRED and BLS clients, through their production registrations.
/// The price sources' limits are in <c>ResilienceWiringTests</c>.
/// </summary>
public class ReplyLimitsTests
{
    private static ServiceProvider BuildProvider(HttpMessageHandler? transport = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Macro:Fred:BaseUrl"] = "https://fred.test/",
                ["Macro:Fred:ApiKey"] = "test-key",
                ["Macro:Bls:BaseUrl"] = "https://bls.test/",
                ["Macro:Bls:ApiKey"] = "test-key",
            }).Build());
        services.AddLogging();
        services.AddAurumNews();
        services.AddAurumMacro();

        if (transport is not null)
        {
            services.ConfigureHttpClientDefaults(b => b.ConfigurePrimaryHttpMessageHandler(() => transport));
        }

        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData(nameof(RssClient), 1)]
    [InlineData(nameof(FredClient), 5)]
    [InlineData(nameof(BlsClient), 1)]
    public void Client_HasATimeAndASizeLimit(string clientName, int megabytes)
    {
        using var provider = BuildProvider();
        using var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        // AddStandardResilienceHandler switches the timeout off, so this also fails if the limits are
        // registered before it. 30 s is its total for all attempts; the rest is the margin.
        Assert.Equal(TimeSpan.FromSeconds(35), http.Timeout);
        Assert.Equal(megabytes * 1024 * 1024, http.MaxResponseContentBufferSize);
    }

    [Fact]
    public async Task OversizedFeed_IsRefusedAndNotRetried()
    {
        var transport = new CountingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(new byte[1024 * 1024 + 1]),
        });
        await using var provider = BuildProvider(transport);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => provider.GetRequiredService<RssClient>().GetAsync(NewsFeed.FxStreet, CancellationToken.None));

        Assert.Equal(1, transport.CallCount);
    }
}
