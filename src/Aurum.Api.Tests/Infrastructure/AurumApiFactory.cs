using System.Net.Http.Headers;
using Aurum.App.Application.Explanations;
using Aurum.App.Application.PastMoves;
using Aurum.App.Infrastructure.AI.Ollama;
using Aurum.App.Infrastructure.Auth.Sessions;
using Aurum.App.SharedKernel.Constants;
using Aurum.App.Infrastructure.Pricing.Jobs;
using Aurum.App.Infrastructure.Pricing.Sources;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Aurum.Api.Tests.Infrastructure;

/// <summary>
/// The whole API from <c>Program.cs</c>, over the collection's Postgres, with the pollers and the
/// Ollama startup check removed, every price source replaced by one that fails without touching
/// the network, and Ollama replaced by <see cref="FakeOllamaClient"/>.
/// </summary>
/// <remarks>
/// A poller inside a test makes results depend on when its timer fires, and spends real requests
/// against a 100-request month. With it gone nothing fills the cache: a test that needs a held
/// price records one into <c>ILatestQuoteCache</c> itself.
/// </remarks>
public sealed class AurumApiFactory(PostgresFixture postgres, RedisFixture redis) : WebApplicationFactory<Program>
{
    public static readonly string[] SourceCodes =
        [GoldApiIoSource.SourceCode, ApiNinjasSource.SourceCode, MetalPriceApiSource.SourceCode];

    /// <summary>The host's <see cref="IOllamaClient"/>. A test sets up its answers here.</summary>
    public FakeOllamaClient Ollama { get; } = new();

    /// <summary>
    /// A client signed in as a User, for tests of protected endpoints that aren't about signing in.
    /// The session goes straight into the store: the Session handler reads only Redis, so no
    /// <c>users</c> row is needed.
    /// </summary>
    public async Task<HttpClient> CreateSignedInClientAsync(string role = UserRoles.User, bool setupPending = false)
    {
        var session = await Services.GetRequiredService<ISessionStore>().CreateAsync(userId: 1, role, setupPending);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Token);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // UseSetting, not ConfigureAppConfiguration: Program.cs reads the connection string before
        // Build(), and only host settings are visible that early.
        builder.UseSetting("ConnectionStrings:DefaultConnection", postgres.ConnectionString);
        builder.UseSetting("Redis:ConnectionString", redis.ConnectionString);

        // The shipped file leaves every key blank, which fails boot (D-9). Keyed by config key, not code.
        foreach (var configKey in new[] { "GoldApiIo", "ApiNinjas", "MetalpriceApi" })
        {
            builder.UseSetting($"PriceSources:{configKey}:ApiKey", "test-key");
        }
        builder.UseSetting("Macro:Fred:ApiKey", "test-key");
        builder.UseSetting("Macro:Bls:ApiKey", "test-key");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IOllamaClient>();
            services.AddSingleton<IOllamaClient>(Ollama);

            services.RemoveAll<IPriceSource>();
            foreach (var code in SourceCodes)
            {
                services.AddSingleton<IPriceSource>(ScriptedPriceSource.Faulting(code, "no network in tests"));
            }

            // The Ollama check would reach a real Ollama: appsettings.json points at localhost:11434.
            foreach (var job in new[]
                     {
                         typeof(PricePollingService), typeof(MacroPollingService), typeof(NewsPollingService),
                         typeof(OllamaStartupCheck), typeof(PastMoveSeedService), typeof(ExplanationWorker),
                     })
            {
                services.Remove(services.Single(d =>
                    d.ServiceType == typeof(IHostedService) && d.ImplementationType == job));
            }
        });
    }
}
