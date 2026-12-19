namespace Aysa.SessionTracker.Core;

/// <summary>
/// Forex week: open Sunday 17:00 New York → Friday 17:00 New York.
/// A trading day starts at 18:00 New York the evening before (the 17:00–18:00 hour belongs to the new day too).
/// </summary>
public static class MarketHours
{
    public static readonly TimeOnly CloseTime = new(17, 0);

    /// <summary>Trading day of an instant: New York time + 7 h, so everything from 17:00 NY (the daily close; the new day trades from 18:00) belongs to the next day.</summary>
    public static DateOnly TradingDay(DateTimeOffset utc)
    {
        var ny = TimeZones.ToZone(utc, TimeZones.NewYork).DateTime;
        return DateOnly.FromDateTime(ny.AddHours(7)); // 17:00 NY + 7 h = 00:00 next day
    }

    /// <summary>Closed windows (Fri 17:00 NY → Sun 17:00 NY) overlapping [from, to).</summary>
    public static IEnumerable<Interval> ClosedBetween(DateTimeOffset from, DateTimeOffset to)
    {
        var nyFrom = DateOnly.FromDateTime(TimeZones.ToZone(from, TimeZones.NewYork).DateTime).AddDays(-7);
        var nyTo = DateOnly.FromDateTime(TimeZones.ToZone(to, TimeZones.NewYork).DateTime).AddDays(7);
        for (var d = nyFrom; d <= nyTo; d = d.AddDays(1))
        {
            if (d.DayOfWeek != DayOfWeek.Friday) continue;
            var close = TimeZones.FromLocal(d, CloseTime, TimeZones.NewYork);
            var open = TimeZones.FromLocal(d.AddDays(2), CloseTime, TimeZones.NewYork);
            var i = new Interval(close, open);
            if (i.End > from && i.Start < to) yield return i;
        }
    }

    public static bool IsOpen(DateTimeOffset utc) => !ClosedBetween(utc, utc.AddTicks(1)).Any();

    /// <summary>The next instant the market opens (or now if open).</summary>
    public static DateTimeOffset NextOpen(DateTimeOffset utc)
    {
        foreach (var c in ClosedBetween(utc, utc.AddTicks(1))) return c.End;
        return utc;
    }

    public static DateTimeOffset NextClose(DateTimeOffset utc)
    {
        foreach (var c in ClosedBetween(utc, utc.AddDays(8)).OrderBy(c => c.Start))
            if (c.Start > utc) return c.Start;
        return utc;
    }

    /// <summary>Parts of an interval during which the market is open.</summary>
    public static IEnumerable<Interval> OpenParts(Interval span) =>
        span.SplitBy(ClosedBetween(span.Start, span.End)).Where(p => !p.Inside).Select(p => p.Part);
}
