using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.Tests;

public class TimeTests
{
    [Fact]
    public void Tehran_is_fixed_plus_3_30_and_matches_mockup_moment()
    {
        var t = H.Thr(2026, 12, 16, 17, 42);
        Assert.Equal(new TimeSpan(3, 30, 0), TimeZones.Get(TimeZones.Tehran).GetUtcOffset(t));
        var ny = TimeZones.ToZone(t, TimeZones.NewYork);
        Assert.Equal(new DateTime(2026, 12, 16, 9, 12, 0), ny.DateTime);
        Assert.Equal(new TimeSpan(3, 30, 0), TimeZones.Get(TimeZones.Tehran).GetUtcOffset(H.Thr(2027, 7, 1, 12)));
    }

    [Fact]
    public void Persian_date_matches_mockup()
    {
        Assert.Equal("25 Azar 1405", PersianDate.Format(new DateTime(2026, 12, 16)));
        Assert.Equal("1 Farvardin 1406", PersianDate.Format(new DateTime(2027, 3, 21)));
    }

    [Fact]
    public void Skipped_local_time_moves_forward_and_ambiguous_uses_earlier()
    {
        // US spring forward 2027-03-14 02:00 -> 03:00.
        var skipped = TimeZones.FromLocal(new DateOnly(2027, 3, 14), new TimeOnly(2, 30), TimeZones.NewYork);
        Assert.Equal(new DateTimeOffset(2027, 3, 14, 7, 0, 0, TimeSpan.Zero), skipped); // 03:00 EDT
        // US fall back 2027-11-07 01:30 occurs twice; earlier is EDT (05:30Z).
        var amb = TimeZones.FromLocal(new DateOnly(2027, 11, 7), new TimeOnly(1, 30), TimeZones.NewYork);
        Assert.Equal(new DateTimeOffset(2027, 11, 7, 5, 30, 0, TimeSpan.Zero), amb);
    }

    [Fact]
    public void Daily_window_crossing_midnight()
    {
        var w = new SessionConfig { Name = "Tokyo", Start = new(18, 0), End = new(0, 0), ZoneId = TimeZones.NewYork };
        var occ = Occurrences.Between(w, H.Ny(2026, 12, 16, 12), H.Ny(2026, 12, 17, 12)).ToList();
        Assert.Single(occ);
        Assert.Equal(H.Ny(2026, 12, 16, 18), occ[0].Start);
        Assert.Equal(H.Ny(2026, 12, 17, 0), occ[0].End);
        Assert.Equal(new DateOnly(2026, 12, 17), occ[0].TradingDay);
    }

    [Fact]
    public void Ny_range_keeps_ny_wall_time_across_us_dst()
    {
        var r = new RangeConfig { Name = "Key", Start = new(9, 0), End = new(10, 30) };
        var before = Occurrences.Between(r, H.Ny(2027, 3, 12, 0), H.Ny(2027, 3, 13, 0)).Single();
        var after = Occurrences.Between(r, H.Ny(2027, 3, 15, 0), H.Ny(2027, 3, 16, 0)).Single();
        // Friday before: 09:00 EST = 14:00Z; Monday after: 09:00 EDT = 13:00Z.
        Assert.Equal(14, before.Start.UtcDateTime.Hour);
        Assert.Equal(13, after.Start.UtcDateTime.Hour);
        // In Tehran that is 17:30 then 16:30.
        Assert.Equal(new TimeOnly(17, 30), TimeOnly.FromDateTime(TimeZones.ToZone(before.Start, TimeZones.Tehran).DateTime));
        Assert.Equal(new TimeOnly(16, 30), TimeOnly.FromDateTime(TimeZones.ToZone(after.Start, TimeZones.Tehran).DateTime));
    }

    [Fact]
    public void London_session_follows_uk_dst_not_us_dst()
    {
        var s = Defaults.DefaultSessions().Single(x => x.Id == Defaults.Ids.FfLondon);
        // Between US (Mar 14) and UK (Mar 28) changes London still opens 08:00 GMT = 08:00Z.
        var o = Occurrences.Between(s, H.At(TimeZones.London, 2027, 3, 17, 0), H.At(TimeZones.London, 2027, 3, 18, 0)).Single();
        Assert.Equal(8, o.Start.UtcDateTime.Hour);
        var o2 = Occurrences.Between(s, H.At(TimeZones.London, 2027, 3, 30, 0), H.At(TimeZones.London, 2027, 3, 31, 0)).Single();
        Assert.Equal(7, o2.Start.UtcDateTime.Hour);
    }

    [Fact]
    public void Dst_watcher_finds_next_changes()
    {
        var now = new DateTimeOffset(2027, 3, 10, 0, 0, 0, TimeSpan.Zero);
        var changes = DstWatcher.Upcoming(now, [(TimeZones.NewYork, "New York"), (TimeZones.Tehran, "Tehran"), (TimeZones.London, "London")], TimeSpan.FromDays(7));
        var c = Assert.Single(changes);
        Assert.Equal(TimeZones.NewYork, c.ZoneId);
        Assert.Equal(new DateTimeOffset(2027, 3, 14, 7, 0, 0, TimeSpan.Zero), c.AtUtc);
        Assert.Equal(TimeSpan.FromHours(-5), c.OldOffset);
        Assert.Equal(TimeSpan.FromHours(-4), c.NewOffset);

        var uk = DstWatcher.Upcoming(new DateTimeOffset(2027, 3, 25, 0, 0, 0, TimeSpan.Zero), [(TimeZones.London, "London")], TimeSpan.FromDays(7));
        Assert.Equal(new DateTimeOffset(2027, 3, 28, 1, 0, 0, TimeSpan.Zero), Assert.Single(uk).AtUtc);
        var au = DstWatcher.Upcoming(new DateTimeOffset(2027, 4, 1, 0, 0, 0, TimeSpan.Zero), [(TimeZones.Sydney, "Sydney")], TimeSpan.FromDays(7));
        Assert.Equal(new DateTimeOffset(2027, 4, 3, 16, 0, 0, TimeSpan.Zero), Assert.Single(au).AtUtc);
    }

    [Fact]
    public void Interval_split()
    {
        var a = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var i = new Interval(a, a.AddHours(10));
        var parts = i.SplitBy([new Interval(a.AddHours(2), a.AddHours(4)), new Interval(a.AddHours(8), a.AddHours(12))]).ToList();
        Assert.Equal(4, parts.Count);
        Assert.Equal((new Interval(a, a.AddHours(2)), false), parts[0]);
        Assert.Equal((new Interval(a.AddHours(2), a.AddHours(4)), true), parts[1]);
        Assert.Equal((new Interval(a.AddHours(4), a.AddHours(8)), false), parts[2]);
        Assert.Equal((new Interval(a.AddHours(8), a.AddHours(10)), true), parts[3]);
    }
}
