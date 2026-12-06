using Aurum.App.Infrastructure.Data.Entities.Pricing;
using Aurum.App.Infrastructure.Pricing.Deltas;
using Aurum.App.SharedKernel.Constants;

namespace Aurum.Api.Tests.Modules.Pricing;

/// <summary>
/// The joining rule (D-32) on hand-built moves and events. No container, no clock.
/// </summary>
public class PriceMoveGroupingTests
{
    // When the move's first event ended.
    private static readonly DateTimeOffset Opened = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

    private static SignificanceOptions Options() => new()
    {
        ThresholdProfile = "test-v1",
        CrossSourceMagnitudeMultiplier = 2m,
        MoveJoinGap = TimeSpan.FromMinutes(30),
        MoveMaxLength = TimeSpan.FromHours(2),
    };

    // A rising move opened by a 15m event at Opened, last joined at lastEventAt.
    private static PriceMove Move(DateTimeOffset lastEventAt, string direction = PriceEventDirection.Up) => new()
    {
        Symbol = SupportedSymbol.Gold,
        Direction = direction,
        StartedAt = Opened - DeltaWindow.FifteenMinutes.Length,
        FirstEventAt = Opened,
        LastEventAt = lastEventAt,
    };

    // Only the fields the rule may read are set, plus a realistic start time.
    private static PriceEvent Event(DeltaWindow window, DateTimeOffset endedAt, string direction = PriceEventDirection.Up) => new()
    {
        Symbol = SupportedSymbol.Gold,
        Direction = direction,
        WindowCode = window.Code,
        WindowStartedAt = endedAt - window.Length,
        WindowEndedAt = endedAt,
    };

    [Fact]
    public void Nested_windows_in_one_poll_join_one_move()
    {
        // The 15m event opened the move; the 1h event from the same poll ends on the same sample.
        Assert.True(PriceMoveGrouping.Joins(Move(Opened), Event(DeltaWindow.OneHour, Opened), Options()));
    }

    [Fact]
    public void Event_on_the_next_poll_joins_the_open_move()
    {
        var nextPoll = Opened.AddMinutes(15);
        Assert.True(PriceMoveGrouping.Joins(Move(Opened), Event(DeltaWindow.FifteenMinutes, nextPoll), Options()));
    }

    [Fact]
    public void Event_exactly_one_join_gap_later_joins()
    {
        var atGap = Opened.AddMinutes(30);
        Assert.True(PriceMoveGrouping.Joins(Move(Opened), Event(DeltaWindow.FifteenMinutes, atGap), Options()));
    }

    [Fact]
    public void Event_past_the_join_gap_starts_a_new_move()
    {
        var pastGap = Opened.AddMinutes(30).AddSeconds(1);
        Assert.False(PriceMoveGrouping.Joins(Move(Opened), Event(DeltaWindow.FifteenMinutes, pastGap), Options()));
    }

    [Fact]
    public void Event_exactly_the_max_length_after_the_first_joins()
    {
        // Gap is only 15 minutes; the length is exactly 2 hours.
        var move = Move(Opened.AddMinutes(105));
        Assert.True(PriceMoveGrouping.Joins(move, Event(DeltaWindow.FifteenMinutes, Opened.AddHours(2)), Options()));
    }

    [Fact]
    public void Long_trend_starts_a_new_move_after_the_max_length()
    {
        // Gap is still only 15 minutes, so only the length limit can refuse it.
        var move = Move(Opened.AddHours(2));
        var e = Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(135));
        Assert.False(PriceMoveGrouping.Joins(move, e, Options()));
    }

    [Fact]
    public void Max_length_is_measured_from_the_first_event_not_the_window_start()
    {
        // A move opened by a 1d event: StartedAt is 24 hours back, FirstEventAt is Opened.
        var move = Move(Opened);
        move.StartedAt = Opened - DeltaWindow.OneDay.Length;
        Assert.True(PriceMoveGrouping.Joins(move, Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(15)), Options()));
    }

    [Fact]
    public void One_day_event_does_not_join_a_move_that_ended_hours_ago()
    {
        // Its 24-hour window covers the move, but it ended 3 hours after the move's last event.
        var e = Event(DeltaWindow.OneDay, Opened.AddHours(3));
        Assert.False(PriceMoveGrouping.Joins(Move(Opened), e, Options()));
    }

    [Fact]
    public void Fall_after_a_rise_starts_a_new_move()
    {
        var e = Event(DeltaWindow.FifteenMinutes, Opened.AddMinutes(15), PriceEventDirection.Down);
        Assert.False(PriceMoveGrouping.Joins(Move(Opened), e, Options()));
    }
}
