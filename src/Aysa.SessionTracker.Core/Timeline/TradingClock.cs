using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core;

/// <summary>A concrete window instance clipped to "active" time: market open and (for ranges) trading day enabled.</summary>
public sealed record ActiveSpan(IDailyWindow Window, Interval Span, DateOnly TradingDay);

/// <summary>Pure calculations over the settings at a given instant. No UI or OS dependencies.</summary>
public sealed class TradingClock
{
    private readonly AppSettings _s;

    public TradingClock(AppSettings settings) => _s = settings;

    public AppSettings Settings => _s;

    public IEnumerable<SessionConfig> VisibleSessions =>
        _s.Sessions.Where(x => x.Group == SessionGroup.ForexFactory ? _s.General.ShowForexFactorySessions : _s.General.ShowMySessions);

    public IEnumerable<RangeConfig> EnabledRanges(RangeKind kind) => _s.Ranges.Where(r => r.Enabled && r.Kind == kind);

    public IDailyWindow? FindWindow(string? id) =>
        id is null ? null : (IDailyWindow?)_s.Sessions.FirstOrDefault(x => x.Id == id) ?? _s.Ranges.FirstOrDefault(x => x.Id == id);

    /// <summary>Is the occurrence's trading day enabled? Sessions have no day filter.</summary>
    public static bool DayEnabled(Occurrence o) => o.Window is not RangeConfig r || r.Days.Has(o.TradingDay.DayOfWeek);

    /// <summary>Active spans of a window overlapping [from, to): occurrence ∩ market open, enabled days only.</summary>
    public IEnumerable<ActiveSpan> ActiveSpans(IDailyWindow w, DateTimeOffset from, DateTimeOffset to)
    {
        if (w is RangeConfig { Enabled: false }) yield break;
        foreach (var o in Occurrences.Between(w, from, to))
        {
            if (!DayEnabled(o)) continue;
            foreach (var part in MarketHours.OpenParts(o.Span))
                if (part.End > from && part.Start < to)
                    yield return new ActiveSpan(w, part, o.TradingDay);
        }
    }

    public bool IsSessionOpen(string sessionId, DateTimeOffset now)
    {
        var w = _s.Sessions.FirstOrDefault(x => x.Id == sessionId);
        return w is not null && ActiveSpans(w, now, now.AddTicks(1)).Any();
    }

    public ActiveSpan? ActiveKeyRange(DateTimeOffset now) =>
        EnabledRanges(RangeKind.KeyRange).SelectMany(r => ActiveSpans(r, now, now.AddTicks(1)))
            .OrderBy(a => a.Span.End).FirstOrDefault();

    public ActiveSpan? NextKeyRange(DateTimeOffset now) =>
        EnabledRanges(RangeKind.KeyRange).SelectMany(r => ActiveSpans(r, now, now.AddDays(8)))
            .Where(a => a.Span.Start > now).OrderBy(a => a.Span.Start).FirstOrDefault();

    public sealed record SessionEvent(SessionConfig Session, DateTimeOffset At, bool Opens);

    /// <summary>Upcoming open/close events of the visible sessions (market-closed time removed), nearest first.</summary>
    public IEnumerable<SessionEvent> UpcomingSessionEvents(DateTimeOffset now, int count)
    {
        var events = new List<SessionEvent>();
        foreach (var s in VisibleSessions)
        {
            foreach (var a in ActiveSpans(s, now.AddDays(-1), now.AddDays(8)))
            {
                if (a.Span.Start > now) events.Add(new SessionEvent(s, a.Span.Start, true));
                if (a.Span.End > now) events.Add(new SessionEvent(s, a.Span.End, false));
            }
        }
        // Merge back-to-back spans of the same session (e.g. Friday close of one span vs next open is a real gap, keep).
        return events
            .GroupBy(e => (e.Session.Id, e.At)).Where(g => g.Count() == 1).SelectMany(g => g)
            .OrderBy(e => e.At).ThenBy(e => e.Opens).Take(count);
    }

    /// <summary>Open/close instants of the visible sessions in (from, to]. A close and re-open at the same instant cancel out.</summary>
    public IReadOnlyList<SessionEvent> SessionEdgesBetween(DateTimeOffset from, DateTimeOffset to)
    {
        if (to <= from) return [];
        var events = new List<SessionEvent>();
        foreach (var s in VisibleSessions)
        {
            foreach (var a in ActiveSpans(s, from.AddDays(-1), to.AddDays(1)))
            {
                if (a.Span.Start > from && a.Span.Start <= to) events.Add(new SessionEvent(s, a.Span.Start, true));
                if (a.Span.End > from && a.Span.End <= to) events.Add(new SessionEvent(s, a.Span.End, false));
            }
        }
        return events.GroupBy(e => (e.Session.Id, e.At)).Where(g => g.Count() == 1).SelectMany(g => g).OrderBy(e => e.At).ToList();
    }

    /// <summary>
    /// Start and end instants of enabled ranges with Ding on, in (from, to]. Back-to-back ranges (one ends when the
    /// next starts) give one instant, so they ding once.
    /// </summary>
    public IReadOnlyList<DateTimeOffset> RangeEdgesBetween(DateTimeOffset from, DateTimeOffset to)
    {
        if (to <= from) return [];
        var list = new List<DateTimeOffset>();
        foreach (var r in _s.Ranges.Where(r => r.Enabled && r.DingOn))
            foreach (var a in ActiveSpans(r, from.AddDays(-1), to.AddDays(1)))
            {
                if (a.Span.Start > from && a.Span.Start <= to) list.Add(a.Span.Start);
                if (a.Span.End > from && a.Span.End <= to) list.Add(a.Span.End);
            }
        return list.Distinct().Order().ToList();
    }

    public sealed record Countdown(string Title, string Caption, TimeSpan Remaining, string Color, CountdownKind Kind);

    public enum CountdownKind { KeyRangeActive, KeyRangeNext, MarketClosed, SessionOpen, SessionClose, None }

    public IReadOnlyList<Countdown> Countdowns(DateTimeOffset now, int count = 3)
    {
        var list = new List<Countdown>();
        if (!MarketHours.IsOpen(now))
        {
            var open = MarketHours.NextOpen(now);
            list.Add(new Countdown("MARKET CLOSED", "opens in · Sun 17:00 NY", open - now, "#C9D1D9", CountdownKind.MarketClosed));
            var next = NextKeyRange(now);
            if (next is not null)
                list.Add(new Countdown($"{next.Window.Name.ToUpperInvariant()} · {next.TradingDay.DayOfWeek.ToString()[..3].ToUpperInvariant()}",
                    "starts in", next.Span.Start - now, ColorOf(next.Window), CountdownKind.KeyRangeNext));
        }
        else
        {
            var active = ActiveKeyRange(now);
            if (active is not null)
                list.Add(new Countdown($"{active.Window.Name.ToUpperInvariant()} · ACTIVE", "ends in", active.Span.End - now, ColorOf(active.Window), CountdownKind.KeyRangeActive));
            else
            {
                var next = NextKeyRange(now);
                if (next is not null)
                    list.Add(new Countdown(next.Window.Name.ToUpperInvariant(), "starts in", next.Span.Start - now, ColorOf(next.Window), CountdownKind.KeyRangeNext));
            }
        }
        foreach (var e in UpcomingSessionEvents(now, count))
        {
            if (list.Count >= count) break;
            var group = e.Session.Group == SessionGroup.Mine ? " (MY)" : "";
            list.Add(new Countdown(e.Session.Name.ToUpperInvariant() + group, e.Opens ? "opens in" : "closes in", e.At - now, e.Session.Color,
                e.Opens ? CountdownKind.SessionOpen : CountdownKind.SessionClose));
        }
        return list;
    }

    private static string ColorOf(IDailyWindow w) => w switch
    {
        RangeConfig r => r.Color,
        SessionConfig s => s.Color,
        _ => "#E6EDF3",
    };
}
