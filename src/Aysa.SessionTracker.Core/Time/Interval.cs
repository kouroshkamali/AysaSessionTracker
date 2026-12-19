namespace Aysa.SessionTracker.Core;

/// <summary>Half-open interval [Start, End) of UTC instants.</summary>
public readonly record struct Interval(DateTimeOffset Start, DateTimeOffset End)
{
    public TimeSpan Duration => End - Start;
    public bool IsEmpty => End <= Start;
    public bool Contains(DateTimeOffset t) => t >= Start && t < End;
    public bool Overlaps(Interval o) => Start < o.End && o.Start < End;

    public Interval? Intersect(Interval o)
    {
        var s = Start > o.Start ? Start : o.Start;
        var e = End < o.End ? End : o.End;
        return e > s ? new Interval(s, e) : null;
    }

    /// <summary>Splits this interval by a set of sorted, non-overlapping "inside" intervals.</summary>
    public IEnumerable<(Interval Part, bool Inside)> SplitBy(IEnumerable<Interval> insides)
    {
        var cursor = Start;
        foreach (var inside in insides.OrderBy(i => i.Start))
        {
            if (inside.End <= cursor) continue;
            if (inside.Start >= End) break;
            var s = inside.Start > cursor ? inside.Start : cursor;
            if (s > cursor) yield return (new Interval(cursor, s), false);
            var e = inside.End < End ? inside.End : End;
            yield return (new Interval(s, e), true);
            cursor = e;
            if (cursor >= End) yield break;
        }
        if (cursor < End) yield return (new Interval(cursor, End), false);
    }
}
