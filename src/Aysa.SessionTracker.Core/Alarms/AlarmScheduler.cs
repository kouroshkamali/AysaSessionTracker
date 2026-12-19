using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;

namespace Aysa.SessionTracker.Core.Alarms;

public sealed record AlarmFire(AlarmConfig Alarm, DateTimeOffset AtUtc, string Detail);

/// <summary>Computes alarm fire instants. Stateless: the app asks for fires in (from, to].</summary>
public sealed class AlarmScheduler
{
    /// <summary>A fire later than this when noticed is reported as missed instead of ringing.</summary>
    public static readonly TimeSpan LateTolerance = TimeSpan.FromSeconds(60);
    /// <summary>How far back missed alarms are reported after the app was closed.</summary>
    public static readonly TimeSpan MissedLookback = TimeSpan.FromHours(12);

    /// <summary>
    /// True when a fire should ring with sound. A fire from before the app started (it came due while the app was
    /// closed) never rings, however close it is: it is shown as missed, silently. Otherwise it rings unless it is
    /// noticed more than <see cref="LateTolerance"/> late (sleep, clock jump).
    /// </summary>
    public static bool ShouldRing(DateTimeOffset fireAtUtc, DateTimeOffset nowUtc, DateTimeOffset appStartUtc) =>
        fireAtUtc >= appStartUtc && nowUtc - fireAtUtc <= LateTolerance;

    private readonly TradingClock _clock;
    private readonly IReadOnlyList<NewsEvent> _news;

    public AlarmScheduler(TradingClock clock, IReadOnlyList<NewsEvent> news)
    {
        _clock = clock;
        _news = news;
    }

    /// <summary>All fires with from &lt; at &lt;= to, ordered by time.</summary>
    public IReadOnlyList<AlarmFire> FiresBetween(DateTimeOffset from, DateTimeOffset to)
    {
        var list = new List<AlarmFire>();
        foreach (var a in _clock.Settings.Alarms.Where(a => a.Enabled))
            list.AddRange(Candidates(a, from, to).Where(f => f.AtUtc > from && f.AtUtc <= to));
        // One alarm rings once per moment: e.g. a news alarm with two releases at the same time (10:00 ET
        // "UoM Consumer Sentiment" + "UoM Inflation Expectations") gives one fire listing both, not two popups.
        return list
            .GroupBy(f => (f.Alarm, f.AtUtc))
            .Select(g => g.Count() == 1 ? g.First() : g.First() with { Detail = string.Join("\n", g.Select(f => f.Detail).Distinct()) })
            .OrderBy(f => f.AtUtc).ToList();
    }

    public AlarmFire? Next(AlarmConfig alarm, DateTimeOffset after) =>
        alarm.Enabled ? Candidates(alarm, after, after.AddDays(8)).Where(f => f.AtUtc > after).OrderBy(f => f.AtUtc).FirstOrDefault() : null;

    public IReadOnlyList<AlarmFire> Upcoming(DateTimeOffset now, int count) =>
        _clock.Settings.Alarms.Select(a => Next(a, now)).OfType<AlarmFire>().OrderBy(f => f.AtUtc).Take(count).ToList();

    private IEnumerable<AlarmFire> Candidates(AlarmConfig a, DateTimeOffset from, DateTimeOffset to)
    {
        switch (a.Trigger)
        {
            case AlarmTrigger.FixedTime:
            {
                if (!TimeZones.TryGet(a.ZoneId, out _)) yield break;
                var d0 = DateOnly.FromDateTime(TimeZones.ToZone(from, a.ZoneId).DateTime).AddDays(-1);
                var d1 = DateOnly.FromDateTime(TimeZones.ToZone(to, a.ZoneId).DateTime).AddDays(1);
                for (var d = d0; d <= d1; d = d.AddDays(1))
                {
                    if (!a.Days.Has(d.DayOfWeek)) continue;
                    yield return new AlarmFire(a, TimeZones.FromLocal(d, a.Time, a.ZoneId), a.Name);
                }
                break;
            }
            case AlarmTrigger.Relative:
            {
                var w = _clock.FindWindow(a.TargetId);
                if (w is null) yield break;
                var offset = TimeSpan.FromMinutes(a.OffsetMinutes);
                // Search spans whose edge + offset may land in the window.
                var pad = offset.Duration() + TimeSpan.FromDays(1);
                foreach (var span in _clock.ActiveSpans(w, from - pad, to + pad))
                {
                    if (!a.Days.Has(span.TradingDay.DayOfWeek)) continue;
                    var edge = a.Edge == Edge.Start ? span.Span.Start : span.Span.End;
                    // Skip artificial edges created by clipping to a day boundary inside ActiveSpans (none) or
                    // by contiguous parts; market close/open edges are real and kept.
                    yield return new AlarmFire(a, edge + offset, $"{a.Name} · {w.Name} {(a.Edge == Edge.Start ? "start" : "end")}");
                }
                break;
            }
            case AlarmTrigger.News:
            {
                var before = TimeSpan.FromMinutes(Math.Max(0, a.NewsMinutesBefore));
                foreach (var n in NewsFilter.Apply(_news, _clock.Settings.News))
                {
                    if (!a.Days.Has(MarketHours.TradingDay(n.TimeUtc).DayOfWeek)) continue;
                    yield return new AlarmFire(a, n.TimeUtc - before, $"{n.Currency} {n.Title} in {a.NewsMinutesBefore} min");
                }
                break;
            }
        }
    }
}
