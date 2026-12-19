using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.Tests;

public class CountdownAndTimelineTests
{
    [Fact]
    public void Mockup_moment_countdowns()
    {
        var clock = new TradingClock(Defaults.Create());
        var now = H.Thr(2026, 12, 16, 17, 42) + TimeSpan.FromSeconds(8);
        var c = clock.Countdowns(now);
        Assert.Equal(3, c.Count);
        Assert.Equal(TradingClock.CountdownKind.KeyRangeActive, c[0].Kind);
        Assert.Equal(new TimeSpan(1, 17, 52), c[0].Remaining);
        Assert.Equal("ends in", c[0].Caption);
    }

    [Fact]
    public void Market_closed_countdown_on_saturday()
    {
        var clock = new TradingClock(Defaults.Create());
        var now = H.Thr(2026, 12, 19, 17, 42);
        var c = clock.Countdowns(now);
        Assert.Equal(TradingClock.CountdownKind.MarketClosed, c[0].Kind);
        Assert.Equal(new TimeSpan(31, 48, 0), c[0].Remaining);
        Assert.Equal(TradingClock.CountdownKind.KeyRangeNext, c[1].Kind);
        Assert.Equal(new TimeSpan(47, 48, 0), c[1].Remaining);
    }

    [Fact]
    public void Timeline_mockup_geometry()
    {
        var s = Defaults.Create();
        var clock = new TradingClock(s);
        var now = H.Thr(2026, 12, 16, 17, 42);
        var t = TimelineBuilder.Build(clock, now, []);
        Assert.Equal(17.7 / 24, t.Now, 0.0001);
        // Key range 09:00–10:30 NY = 17:30–19:00 Tehran → 72.917% .. 79.167%
        var band = Assert.Single(t.KeyBands);
        Assert.Equal(0.72917, band.From, 4);
        Assert.Equal(0.79167, band.To, 4);
        var london = t.Lanes.First(l => l.Label == "London" && l.GroupTitle.StartsWith("FOREX"));
        var seg = Assert.Single(london.Segments);
        Assert.Equal(11.5 / 24, seg.From, 4); // 08:00 GMT = 11:30 Tehran
        Assert.Equal(20.5 / 24, seg.To, 4);
        Assert.True(seg.Active);
    }

    [Fact]
    public void Timeline_saturday_is_grey_after_friday_close()
    {
        var s = Defaults.Create();
        var clock = new TradingClock(s);
        var t = TimelineBuilder.Build(clock, H.Thr(2026, 12, 19, 17, 42), []);
        var ny = t.Lanes.First(l => l.Label == "New York");
        Assert.Contains(ny.Segments, x => x.Active && x.From == 0 && Math.Abs(x.To - 1.5 / 24) < 1e-6);
        Assert.All(ny.Segments.Where(x => x.From >= 1.5 / 24 - 1e-9), x => Assert.False(x.Active));
        Assert.Empty(t.KeyBands);
        Assert.Contains(t.MarketEdges, e => Math.Abs(e - 1.5 / 24) < 1e-6);
    }

    [Fact]
    public void Tehran_day_on_dst_change_still_spans_24h_local()
    {
        // US DST day in NY timeline: 23 hours.
        var s = Defaults.Create();
        s.Clocks.ForEach(c => c.IsHome = c.ZoneId == TimeZones.NewYork);
        var t = TimelineBuilder.Build(new TradingClock(s), H.Ny(2027, 3, 14, 12), []);
        Assert.Equal(TimeSpan.FromHours(23), t.DayEndUtc - t.DayStartUtc);
    }
}
