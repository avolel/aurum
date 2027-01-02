using Aurum.Api.Tests.Infrastructure;
using Aurum.App.Infrastructure.Pricing;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.Infrastructure.Pricing.Sources;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// The configuration in the repository must satisfy its own validator.
/// </summary>
/// <remarks>
/// Every other test builds configuration in memory, which tests the rules and not the file; that
/// gap once shipped a cadence the primary could not fund (D-10). Keys are supplied by an override
/// layer standing in for <c>.env</c>, because the file ships them empty on purpose (D-9).
/// </remarks>
public class ShippedConfigurationTests
{
    /// <summary>Linked from the API project by the test csproj; see the comment there.</summary>
    private const string ShippedSettingsFile = "appsettings.shipped.json";

    /// <summary>
    /// The real file, plus credentials, must pass the validator that gates host startup.
    /// </summary>
    [Fact]
    public void Shipped_appsettings_passes_validation()
    {
        using var host = BuildHost();

        // Throws the boot failure, with its message, if the shipped file does not validate.
        _ = host.GetRequiredService<IOptions<PriceSourcesOptions>>().Value;
    }

    /// <summary>
    /// Every enabled source's TotalTimeout must fit the shipped MaxAttempts and its backoff.
    /// </summary>
    /// <remarks>
    /// All three sources once shipped 35s, leaving out the 2s + 4s of backoff. Asserted against the
    /// validator's own formula rather than a literal, so the two cannot drift.
    /// </remarks>
    [Fact]
    public void Shipped_total_timeouts_fit_the_shipped_attempt_count()
    {
        using var host = BuildHost();
        var options = host.GetRequiredService<IOptions<PriceSourcesOptions>>().Value;
        var resilience = host.GetRequiredService<IOptions<PriceFeedResilienceOptions>>().Value;

        foreach (var source in options.Sources.Values.Where(source => source.Enabled))
        {
            var required = PriceSourcesOptionsValidator.MinimumTotalTimeout(
                source.RequestTimeout, resilience.MaxAttempts, resilience.RetryBackoffBase);

            Assert.True(
                source.TotalTimeout >= required,
                $"'{source.SourceCode}' ships TotalTimeout {source.TotalTimeout} but "
              + $"MaxAttempts {resilience.MaxAttempts} at RequestTimeout {source.RequestTimeout} "
              + $"needs {required}.");
        }
    }

    /// <summary>
    /// The validator enforces this at boot; naming the codes here makes a source added without
    /// configuration fail in CI rather than at startup.
    /// </summary>
    [Fact]
    public void Shipped_appsettings_configures_every_registered_source()
    {
        using var host = BuildHost();
        var options = host.GetRequiredService<IOptions<PriceSourcesOptions>>().Value;

        Assert.NotNull(options.RequireByCode(GoldApiIoSource.SourceCode));
        Assert.NotNull(options.RequireByCode(ApiNinjasSource.SourceCode));
        Assert.NotNull(options.RequireByCode(MetalPriceApiSource.SourceCode));
    }

    /// <summary>
    /// GoldAPI Pro has no monthly limit, so its 429 must not stop prices for the month. The free
    /// plans do have one (D-48).
    /// </summary>
    [Fact]
    public void Shipped_appsettings_lets_only_the_free_plans_end_the_month_on_429()
    {
        using var host = BuildHost();
        var options = host.GetRequiredService<IOptions<PriceSourcesOptions>>().Value;

        Assert.False(options.RequireByCode(GoldApiIoSource.SourceCode).TooManyRequestsEndsMonth);
        Assert.True(options.RequireByCode(ApiNinjasSource.SourceCode).TooManyRequestsEndsMonth);
        Assert.True(options.RequireByCode(MetalPriceApiSource.SourceCode).TooManyRequestsEndsMonth);
    }

    /// <summary>
    /// The shipped break must outlast the shipped cadence, or the host refuses to start.
    /// </summary>
    /// <remarks>
    /// Both once defaulted to 15 minutes, which this validator rejects: a break that ends by the
    /// next poll never skips one. Runs the real validator so the rule and this test cannot drift.
    /// </remarks>
    [Fact]
    public void Shipped_circuit_break_outlasts_the_shipped_cadence()
    {
        var config = BuildConfiguration();
        var polling = config.GetSection(PricePollingOptions.SectionName).Get<PricePollingOptions>()!;
        var circuit = config.GetSection(PriceFeedCircuitOptions.SectionName).Get<PriceFeedCircuitOptions>()
            ?? new PriceFeedCircuitOptions();

        var result = new PriceFeedCircuitOptionsValidator(Options.Create(polling)).Validate(null, circuit);

        Assert.True(result.Succeeded, result.FailureMessage);
    }

    /// <summary>
    /// The shipped buffer must hold one day plus slack at the shipped cadence, or the 1d window
    /// never has a starting price.
    /// </summary>
    [Fact]
    public void Shipped_delta_buffer_covers_the_one_day_window()
    {
        var config = BuildConfiguration();
        var polling = config.GetSection(PricePollingOptions.SectionName).Get<PricePollingOptions>()!;
        var deltas = config.GetSection(DeltaEngineOptions.SectionName).Get<DeltaEngineOptions>()
            ?? new DeltaEngineOptions();

        Assert.True(
            DeltaEngineOptions.BufferCoversLongestWindow(deltas, polling.PollInterval),
            $"MaxSamplesPerSymbol {deltas.MaxSamplesPerSymbol} is below the "
          + $"{deltas.RequiredSamples(polling.PollInterval)} needed at PollInterval {polling.PollInterval}.");
    }

    /// <summary>
    /// The shipped thresholds pass the boot rules, cover every window, and keep BR-02's one fixed
    /// number: a 0.25% move over 5 minutes.
    /// </summary>
    [Fact]
    public void Shipped_significance_thresholds_are_valid_and_match_BR02()
    {
        var options = BuildConfiguration().GetSection(SignificanceOptions.SectionName).Get<SignificanceOptions>()!;

        Assert.True(SignificanceOptions.WindowKeysAreKnown(options));
        Assert.True(SignificanceOptions.ValuesAreInRange(options));
        Assert.False(string.IsNullOrWhiteSpace(options.ThresholdProfile));
        Assert.Equal(DeltaWindow.All.Count, options.Windows.Count);
        Assert.Equal(0.25m, options.Windows[DeltaWindow.FiveMinutes.Code].MinPercent);
    }

    /// <summary>
    /// The shipped move limits pass the boot rules at the shipped cadence (D-32). Without them in
    /// appsettings.json they bind to zero and nearly every event starts its own move.
    /// </summary>
    [Fact]
    public void Shipped_move_limits_are_valid_at_the_shipped_cadence()
    {
        var config = BuildConfiguration();
        var options = config.GetSection(SignificanceOptions.SectionName).Get<SignificanceOptions>()!;
        var polling = config.GetSection(PricePollingOptions.SectionName).Get<PricePollingOptions>()!;

        Assert.True(SignificanceOptions.MoveLimitsAreInRange(options),
            $"MoveJoinGap {options.MoveJoinGap}, MoveMaxLength {options.MoveMaxLength}.");
        Assert.True(SignificanceOptions.JoinGapCoversPollInterval(options, polling.PollInterval),
            $"MoveJoinGap {options.MoveJoinGap} is below PollInterval {polling.PollInterval}.");
    }

    /// <summary>
    /// The shipped file, then the credentials an operator supplies through <c>.env</c>. The
    /// in-memory layer comes second so it overrides the empty keys.
    /// </summary>
    private static IConfigurationRoot BuildConfiguration() =>
        new ConfigurationBuilder()
            .AddJsonFile(ShippedSettingsFile, optional: false)
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PriceSources:GoldApiIo:ApiKey"] = "test-key",
                ["PriceSources:ApiNinjas:ApiKey"] = "test-key",
                ["PriceSources:MetalpriceApi:ApiKey"] = "test-key",
            })
            .Build();

    /// <summary>Registers what <c>AddAurumPricing</c> registers; the validator refuses either side missing.</summary>
    private static ServiceProvider BuildHost() =>
        PricingOptionsHost.Build(
            BuildConfiguration(),
            GoldApiIoSource.SourceCode, ApiNinjasSource.SourceCode, MetalPriceApiSource.SourceCode);
}
