using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;

namespace Aysa.SessionTracker.Core;

public sealed record TimelineSegment(double From, double To, string Color, string Label, bool Active);

public sealed record TimelineLane(string GroupTitle, string Label, IReadOnlyList<TimelineSegment> Segments, bool IsNews = false);

public sealed record NewsMark(double At, Impact Impact, bool Past, string Tooltip, NewsEvent? Event = null);

public sealed record TimelineModel(
    DateTimeOffset DayStartUtc,
    DateTimeOffset DayEndUtc,
    string ZoneId,
    double Now,
    IReadOnlyList<TimelineLane> Lanes,
    IReadOnlyList<(double From, double To)> KeyBands,
    IReadOnlyList<double> MarketEdges,
    IReadOnlyList<NewsMark> News,
    IReadOnlyList<(double At, string Label)> Ticks);

public static class TimelineBuilder
{
    public const string GreyFill = "#262C35";

    /// <summary>Builds today's 24 h (home-zone local day; 23 h/25 h on DST days) timeline.</summary>
    public static TimelineModel Build(TradingClock clock, DateTimeOffset now, IReadOnlyList<NewsEvent> news)
    {
        var s = clock.Settings;
        var zoneId = s.HomeClock.ZoneId;
        var localDate = DateOnly.FromDateTime(TimeZones.ToZone(now, zoneId).DateTime);
        var dayStart = TimeZones.FromLocal(localDate, TimeOnly.MinValue, zoneId);
        var dayEnd = TimeZones.FromLocal(localDate.AddDays(1), TimeOnly.MinValue, zoneId);
        var day = new Interval(dayStart, dayEnd);
        var len = (dayEnd - dayStart).TotalSeconds;
        double F(DateTimeOffset t) => Math.Clamp((t - dayStart).TotalSeconds / len, 0, 1);

        var closed = MarketHours.ClosedBetween(dayStart, dayEnd).ToList();
        var lanes = new List<TimelineLane>();

        IReadOnlyList<TimelineSegment> SegmentsOf(IDailyWindow w, string color)
        {
            // Key ranges are labelled by their start time (as in the mockups); everything else by name.
            var label = w is RangeConfig { Kind: RangeKind.KeyRange } kr ? kr.Start.ToString("HH:mm") : w.Name;
            var segs = new List<TimelineSegment>();
            foreach (var o in Occurrences.Between(w, dayStart, dayEnd))
            {
                var clip = o.Span.Intersect(day);
                if (clip is null) continue;
                var dayOn = TradingClock.DayEnabled(o);
                var first = true;
                foreach (var (part, inside) in clip.Value.SplitBy(closed))
                {
                    var active = dayOn && !inside;
                    // Label only the first piece that is wide enough; the UI truncates.
                    segs.Add(new TimelineSegment(F(part.Start), F(part.End), active ? color : GreyFill, first ? label : "", active));
                    first = false;
                }
            }
            return segs;
        }

        if (s.General.ShowForexFactorySessions)
            foreach (var x in s.Sessions.Where(x => x.Group == SessionGroup.ForexFactory))
                lanes.Add(new TimelineLane("FOREX FACTORY", x.Name, SegmentsOf(x, x.Color)));
        if (s.General.ShowMySessions)
            foreach (var x in s.Sessions.Where(x => x.Group == SessionGroup.Mine))
                lanes.Add(new TimelineLane("MY SESSIONS · DAY STARTS 18:00 NY", x.Name, SegmentsOf(x, x.Color)));

        var keyBands = new List<(double, double)>();
        if (s.General.ShowKeyRanges)
        {
            var keys = s.Ranges.Where(r => r.Enabled && r.Kind == RangeKind.KeyRange).ToList();
            if (keys.Count > 0)
                lanes.Add(new TimelineLane("RANGES", keys.Count == 1 ? keys[0].Name : "Key ranges",
                    keys.SelectMany(k => SegmentsOf(k, k.Color)).ToList()));
            foreach (var k in keys)
                foreach (var a in clock.ActiveSpans(k, dayStart, dayEnd))
                    keyBands.Add((F(a.Span.Start), F(a.Span.End)));
        }
        if (s.General.ShowKillzones)
        {
            var kz = s.Ranges.Where(r => r.Enabled && r.Kind == RangeKind.Killzone).ToList();
            if (kz.Count > 0)
                lanes.Add(new TimelineLane(s.General.ShowKeyRanges ? "RANGES" : "RANGES", "Killzones",
                    kz.SelectMany(k => SegmentsOf(k, k.Color)).ToList()));
        }

        var marks = new List<NewsMark>();
        if (s.General.ShowNewsLane && s.News.Enabled)
        {
            foreach (var n in NewsFilter.Apply(news, s.News).Where(n => day.Contains(n.TimeUtc)))
                marks.Add(new NewsMark(F(n.TimeUtc), n.Impact, n.TimeUtc <= now,
                    $"{TimeZones.ToZone(n.TimeUtc, zoneId):HH:mm} {n.Currency} {n.Title}", n));
            lanes.Add(new TimelineLane("", NewsFilter.LaneLabel(s.News), [], IsNews: true));
        }

        var edges = closed.SelectMany(c => new[] { c.Start, c.End }).Where(t => t > dayStart && t < dayEnd).Select(F).ToList();

        var ticks = new List<(double, string)>();
        for (var h = 0; h < 24; h += 3)
        {
            var t = TimeZones.FromLocal(localDate, new TimeOnly(h, 0), zoneId);
            ticks.Add((F(t), h.ToString("00")));
        }

        return new TimelineModel(dayStart, dayEnd, zoneId, F(now), lanes, keyBands, edges, marks, ticks);
    }
}
