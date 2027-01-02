using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aurum.App.Application.PastMoves;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.Pricing.Cache;
using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.Sources;
using Aurum.App.SharedKernel.Constants;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// The test host boots from the real <c>Program.cs</c> and cannot reach a price service.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class AurumApiFactoryTests(PostgresFixture postgres, RedisFixture redis) : IAsyncLifetime
{
    private readonly AurumApiFactory _factory = new(postgres, redis);

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public void The_test_host_has_no_poller_and_no_real_price_source()
    {
        var services = _factory.Services;

        Assert.DoesNotContain(services.GetServices<IHostedService>(), s => s is PricePollingService);
        Assert.DoesNotContain(services.GetServices<IHostedService>(), s => s is MacroPollingService);
        Assert.DoesNotContain(services.GetServices<IHostedService>(), s => s is NewsPollingService);
        Assert.All(services.GetServices<IPriceSource>(), s => Assert.IsType<ScriptedPriceSource>(s));
        Assert.Equal(AurumApiFactory.SourceCodes.Order(), services.GetServices<IPriceSource>().Select(s => s.Code).Order());
    }

    [Fact]
    public void The_test_host_has_no_real_Ollama()
    {
        var services = _factory.Services;

        Assert.DoesNotContain(services.GetServices<IHostedService>(), s => s is OllamaStartupCheck);
        Assert.DoesNotContain(services.GetServices<IHostedService>(), s => s is PastMoveSeedService);
        // The same instance, so what a test sets up on the factory is what the app's code calls.
        Assert.Same(_factory.Ollama, services.GetRequiredService<IOllamaClient>());
    }

    [Fact]
    public void The_past_move_seeder_resolves_from_the_app_container()
    {
        // The test host drops PastMoveSeedService, so nothing else checks the app registers what the seeder takes.
        using var scope = _factory.Services.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<PastMoveSeeder>());
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:15:00")]
    public void A_non_positive_news_interval_stops_the_app(string interval)
    {
        // Task.Delay with a zero interval would re-read every feed in a tight loop.
        using var factory = _factory.WithWebHostBuilder(b => b.UseSetting("News:Polling:Interval", interval));

        var ex = Assert.Throws<OptionsValidationException>(() => factory.Services);
        Assert.Contains("News:Polling:Interval", ex.Message);
    }

    [Theory]
    [InlineData("PricePolling:PollInterval")]
    [InlineData("Macro:Polling:RefreshInterval")]
    [InlineData("News:Polling:Interval")]
    [InlineData("Explanations:PollInterval")]
    public void An_interval_too_long_for_a_timer_stops_the_app(string setting)
    {
        using var factory = _factory.WithWebHostBuilder(b => b.UseSetting(setting, "60.00:00:00"));

        // Any: a long price interval breaks other settings' checks too, and those arrive as one AggregateException.
        var ex = Assert.ThrowsAny<Exception>(() => factory.Services);
        Assert.Contains($"{setting} must be more than zero and at most 49 days.", ex.Message);
    }

    [Fact]
    public async Task Live_price_is_503_until_a_quote_is_held_then_serves_it()
    {
        var client = await _factory.CreateSignedInClientAsync();

        var before = await client.GetAsync("/api/v1/price/live");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, before.StatusCode);

        var at = DateTimeOffset.UtcNow;
        var quote = new PriceQuote(SupportedSymbol.Gold, at, at, null, null, 4_321.5m, ApiNinjasSource.SourceCode);
        _factory.Services.GetRequiredService<ILatestQuoteCache>()
            .Record(new PriceFeedResult(quote, ApiNinjasSource.SourceCode, []));

        var body = await client.GetFromJsonAsync<JsonElement>("/api/v1/price/live");
        Assert.Equal(4_321.5m, body.GetProperty("data").GetProperty("mid").GetDecimal());
    }

    [Fact]
    public async Task Ready_check_reaches_postgres_and_redis()
    {
        var response = await _factory.CreateClient().GetAsync("/health/ready");

        // Unhealthy is 503, so a broken Redis wiring fails here, not at the first sign-in.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_is_open_and_offers_the_bearer_scheme()
    {
        // Swagger's Authorize button reads this; the document must load before anyone signs in.
        var response = await _factory.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var scheme = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
    }

    [Fact]
    public async Task Swagger_UI_is_open()
    {
        // Pins the middleware order: the UI is static files, so the sign-in fallback policy blocks it
        // if it comes after UseAuthorization.
        var response = await _factory.CreateClient().GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Liveness_check_is_open()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Sources_lists_every_configured_source_in_priority_order()
    {
        var body = await (await _factory.CreateSignedInClientAsync()).GetFromJsonAsync<JsonElement>("/api/v1/price/sources");

        var codes = body.GetProperty("data").EnumerateArray().Select(s => s.GetProperty("sourceCode").GetString());
        Assert.Equal(AurumApiFactory.SourceCodes, codes);
    }
}
