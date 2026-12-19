namespace Aysa.SessionTracker.Core;

public sealed record DstChange(string ZoneId, string Label, DateTimeOffset AtUtc, TimeSpan OldOffset, TimeSpan NewOffset);

public static class DstWatcher
{
    /// <summary>Offset changes in the given zones within <paramref name="window"/> after now.</summary>
    public static IReadOnlyList<DstChange> Upcoming(DateTimeOffset nowUtc, IEnumerable<(string ZoneId, string Label)> zones, TimeSpan window)
    {
        var result = new List<DstChange>();
        foreach (var (zoneId, label) in zones.DistinctBy(z => z.ZoneId))
        {
            if (!TimeZones.TryGet(zoneId, out var zone)) continue;
            var a = zone.GetUtcOffset(nowUtc);
            var end = nowUtc + window;
            var b = zone.GetUtcOffset(end);
            if (a == b) continue;
            // Binary search the change instant to the minute.
            var lo = nowUtc; var hi = end;
            while (hi - lo > TimeSpan.FromMinutes(1))
            {
                var mid = lo + (hi - lo) / 2;
                if (zone.GetUtcOffset(mid) == a) lo = mid; else hi = mid;
            }
            var at = new DateTimeOffset(hi.Year, hi.Month, hi.Day, hi.Hour, hi.Minute, 0, TimeSpan.Zero);
            result.Add(new DstChange(zoneId, label, at, a, b));
        }
        return result.OrderBy(r => r.AtUtc).ToList();
    }
}
