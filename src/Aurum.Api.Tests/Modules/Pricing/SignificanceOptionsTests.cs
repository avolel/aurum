using System.ComponentModel.DataAnnotations;
using Aurum.App.Infrastructure.Pricing.Deltas;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// The <c>Significance</c> rules <c>AddAurumPricing</c> runs at boot. Calls the same methods the host does.
/// </summary>
public class SignificanceOptionsTests
{
    [Fact]
    public void A_valid_configuration_passes_every_rule()
    {
        var options = Valid();

        Assert.True(SignificanceOptions.WindowKeysAreKnown(options));
        Assert.True(SignificanceOptions.ValuesAreInRange(options));
        Assert.True(SignificanceOptions.MoveLimitsAreInRange(options));
        Assert.True(SignificanceOptions.JoinGapCoversPollInterval(options, TimeSpan.FromMinutes(15)));
        Assert.True(Validator.TryValidateObject(options, new ValidationContext(options), null, true));
    }

    [Theory]
    [InlineData("00:00:00")] // what a missing setting binds to
    [InlineData("-00:30:00")]
    public void A_non_positive_join_gap_is_refused(string gap)
    {
        var options = Valid();
        options.MoveJoinGap = TimeSpan.Parse(gap, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(SignificanceOptions.MoveLimitsAreInRange(options));
    }

    [Theory]
    [InlineData("02:00:00", true)]
    [InlineData("00:30:00", true)]  // equal to the gap: a move can still take one join
    [InlineData("00:29:59", false)] // shorter than one gap
    [InlineData("00:00:00", false)]
    public void Max_length_must_be_at_least_the_join_gap(string maxLength, bool valid)
    {
        var options = Valid();
        options.MoveMaxLength = TimeSpan.Parse(maxLength, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(valid, SignificanceOptions.MoveLimitsAreInRange(options));
    }

    [Theory]
    [InlineData("00:15:00", true)]
    [InlineData("00:30:00", true)]  // equal to the gap: the next poll still joins
    [InlineData("00:30:01", false)] // every poll would start a new move
    [InlineData("00:00:00", true)]  // left to the PricePolling validator, which refuses it
    public void Join_gap_must_cover_the_poll_interval(string pollInterval, bool valid)
    {
        var options = Valid(); // MoveJoinGap is 30 minutes

        Assert.Equal(valid, SignificanceOptions.JoinGapCoversPollInterval(
            options, TimeSpan.Parse(pollInterval, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    [InlineData("5min")] // a typo would switch the 5m window off silently
    [InlineData("2d")]
    public void An_unknown_window_key_is_refused(string key)
    {
        var options = Valid();
        options.Windows[key] = new SignificanceWindowOptions { MinPercent = 0.25m, Cooldown = TimeSpan.FromMinutes(5) };

        Assert.False(SignificanceOptions.WindowKeysAreKnown(options));
    }

    [Fact]
    public void Window_keys_match_ignoring_case()
    {
        var options = Valid();
        options.Windows["1H"] = options.Windows["1h"];
        options.Windows.Remove("1h");

        Assert.True(SignificanceOptions.WindowKeysAreKnown(options));
    }

    [Fact]
    public void A_missing_window_is_allowed()
    {
        var options = Valid();
        options.Windows.Remove("1m");

        Assert.True(SignificanceOptions.WindowKeysAreKnown(options));
        Assert.True(SignificanceOptions.ValuesAreInRange(options));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-0.25")]
    public void A_non_positive_threshold_is_refused(string minPercent)
    {
        var options = Valid();
        options.Windows["5m"].MinPercent = decimal.Parse(minPercent, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(SignificanceOptions.ValuesAreInRange(options));
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:05:00")]
    public void A_non_positive_cooldown_is_refused(string cooldown)
    {
        var options = Valid();
        options.Windows["5m"].Cooldown = TimeSpan.Parse(cooldown, System.Globalization.CultureInfo.InvariantCulture);

        Assert.False(SignificanceOptions.ValuesAreInRange(options));
    }

    [Theory]
    [InlineData("1", true)]      // same bar as a same-source move
    [InlineData("0.99", false)]  // would make a cross-source move easier to fire
    [InlineData("0", false)]
    public void Multiplier_must_be_at_least_one(string multiplier, bool valid)
    {
        var options = Valid();
        options.CrossSourceMagnitudeMultiplier = decimal.Parse(multiplier, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(valid, SignificanceOptions.ValuesAreInRange(options));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_profile_is_refused(string profile)
    {
        var options = Valid();
        options.ThresholdProfile = profile;

        Assert.False(Validator.TryValidateObject(options, new ValidationContext(options), null, true));
    }

    private static SignificanceOptions Valid()
    {
        var options = new SignificanceOptions
        {
            ThresholdProfile = "test-v1",
            CrossSourceMagnitudeMultiplier = 2m,
            MoveJoinGap = TimeSpan.FromMinutes(30),
            MoveMaxLength = TimeSpan.FromHours(2),
        };
        foreach (var window in DeltaWindow.All)
        {
            options.Windows[window.Code] = new SignificanceWindowOptions { MinPercent = 0.25m, Cooldown = window.Length };
        }

        return options;
    }
}
