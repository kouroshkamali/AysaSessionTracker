using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.Tests;

public class MarketTests
{
    [Fact]
    public void Weekend_closed_window()
    {
        Assert.True(MarketHours.IsOpen(H.Ny(2026, 12, 18, 16, 59)));
        Assert.False(MarketHours.IsOpen(H.Ny(2026, 12, 18, 17, 0)));
        Assert.False(MarketHours.IsOpen(H.Ny(2026, 12, 19, 9, 12)));
        Assert.False(MarketHours.IsOpen(H.Ny(2026, 12, 20, 16, 59)));
        Assert.True(MarketHours.IsOpen(H.Ny(2026, 12, 20, 17, 0)));
        Assert.Equal(H.Ny(2026, 12, 20, 17, 0), MarketHours.NextOpen(H.Ny(2026, 12, 19, 9, 12)));
        // Friday 17:00 NY = Saturday 01:30 Tehran (mockup).
        Assert.Equal(H.Thr(2026, 12, 19, 1, 30), MarketHours.NextClose(H.Ny(2026, 12, 18, 9, 0)));
    }

    [Fact]
    public void Trading_day_rolls_at_ny_evening()
    {
        Assert.Equal(DayOfWeek.Monday, MarketHours.TradingDay(H.Ny(2026, 12, 20, 20, 0)).DayOfWeek); // Sun 20:00 NY
        Assert.Equal(DayOfWeek.Saturday, MarketHours.TradingDay(H.Ny(2026, 12, 18, 20, 0)).DayOfWeek); // Fri 20:00 NY
        Assert.Equal(DayOfWeek.Wednesday, MarketHours.TradingDay(H.Ny(2026, 12, 16, 9, 12)).DayOfWeek);
        Assert.Equal(DayOfWeek.Thursday, MarketHours.TradingDay(H.Ny(2026, 12, 16, 18, 0)).DayOfWeek);
    }

    [Fact]
    public void Asian_killzone_sunday_counts_as_monday_and_friday_is_inactive()
    {
        var s = Defaults.Create();
        var clock = new TradingClock(s);
        var kz = s.Ranges.Single(r => r.Id == Defaults.Ids.KzAsian);
        var sunday = clock.ActiveSpans(kz, H.Ny(2026, 12, 20, 12), H.Ny(2026, 12, 21, 6)).ToList();
        Assert.Single(sunday);
        Assert.Equal(DayOfWeek.Monday, sunday[0].TradingDay.DayOfWeek);
        var friday = clock.ActiveSpans(kz, H.Ny(2026, 12, 18, 12), H.Ny(2026, 12, 19, 6)).ToList();
        Assert.Empty(friday);
    }

    [Fact]
    public void Sydney_monday_session_is_clipped_to_the_open()
    {
        var s = Defaults.Create();
        var clock = new TradingClock(s);
        var syd = s.Sessions.Single(x => x.Id == Defaults.Ids.FfSydney);
        // Sydney Mon 07:00 AEDT = Sun 15:00 EST, but the market opens Sun 17:00 EST.
        var spans = clock.ActiveSpans(syd, H.Ny(2026, 12, 20, 0), H.Ny(2026, 12, 21, 6)).ToList();
        var first = spans.OrderBy(x => x.Span.Start).First();
        Assert.Equal(H.Ny(2026, 12, 20, 17, 0), first.Span.Start);
    }
}
