using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core;

/// <summary>One concrete occurrence of a daily window.</summary>
public sealed record Occurrence(IDailyWindow Window, Interval Span, DateOnly TradingDay)
{
    public DateTimeOffset Start => Span.Start;
    public DateTimeOffset End => Span.End;
}

public static class Occurrences
{
    /// <summary>All occurrences of a daily window that overlap [from, to).</summary>
    public static IEnumerable<Occurrence> Between(IDailyWindow w, DateTimeOffset from, DateTimeOffset to)
    {
        if (!TimeZones.TryGet(w.ZoneId, out _)) yield break;
        var crosses = w.End <= w.Start; // equal = full 24 h
        var firstDate = DateOnly.FromDateTime(TimeZones.ToZone(from, w.ZoneId).DateTime).AddDays(-2);
        var lastDate = DateOnly.FromDateTime(TimeZones.ToZone(to, w.ZoneId).DateTime).AddDays(1);
        for (var d = firstDate; d <= lastDate; d = d.AddDays(1))
        {
            var start = TimeZones.FromLocal(d, w.Start, w.ZoneId);
            var end = TimeZones.FromLocal(crosses ? d.AddDays(1) : d, w.End, w.ZoneId);
            if (end <= start) continue;
            var span = new Interval(start, end);
            if (span.End <= from || span.Start >= to) continue;
            yield return new Occurrence(w, span, MarketHours.TradingDay(start));
        }
    }
}
