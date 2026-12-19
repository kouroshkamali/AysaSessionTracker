using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Alarms;
using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;
using Aysa.SessionTracker.Core.Settings;

namespace Aysa.SessionTracker.Core.Tests;

public class AlarmAndNewsTests
{
    private const string Feed = """
    [
      {"title":"Retail Sales m/m","country":"USD","date":"2026-12-16T08:30:00-05:00","impact":"High","forecast":"0.4%","previous":"0.2%"},
      {"title":"Crude Oil Inventories","country":"USD","date":"2026-12-16T10:30:00-05:00","impact":"Medium","forecast":"","previous":"-1.2M"},
      {"title":"German ifo","country":"EUR","date":"2026-12-16T04:00:00-05:00","impact":"Medium","forecast":"","previous":""},
      {"title":"Bank Holiday","country":"USD","date":"2026-12-25T00:00:00-05:00","impact":"Holiday","forecast":"","previous":""},
      {"title":"Broken","country":"USD","date":"not a date","impact":"High"}
    ]
    """;

    [Fact]
    public void Parses_feed_and_filters()
    {
        var events = ForexFactoryFeed.Parse(Feed);
        Assert.Equal(4, events.Count);
        Assert.Equal(H.Ny(2026, 12, 16, 8, 30), events.Single(e => e.Title == "Retail Sales m/m").TimeUtc);
        var filtered = NewsFilter.Apply(events, new NewsSettings()).ToList();
        Assert.Equal(2, filtered.Count); // USD High + Medium
        var withEur = NewsFilter.Apply(events, new NewsSettings { Currencies = ["USD", "EUR"], Impacts = [Impact.Medium] }).ToList();
        Assert.Equal(2, withEur.Count);
    }

    [Fact]
    public void Relative_alarm_fires_5_min_before_key_range_on_weekdays_only()
    {
        var s = Defaults.Create();
        var sched = new AlarmScheduler(new TradingClock(s), []);
        var a = s.Alarms.Single();
        var next = sched.Next(a, H.Ny(2026, 12, 16, 9, 12));
        Assert.Equal(H.Ny(2026, 12, 17, 8, 55), next!.AtUtc);
        var fromFriday = sched.Next(a, H.Ny(2026, 12, 18, 10, 0));
        Assert.Equal(H.Ny(2026, 12, 21, 8, 55), fromFriday!.AtUtc); // skips the weekend
    }

    [Fact]
    public void Fixed_alarm_respects_days_in_its_zone()
    {
        var s = Defaults.Create();
        s.Alarms = [new AlarmConfig { Name = "x", Trigger = AlarmTrigger.FixedTime, Time = new(18, 55), ZoneId = TimeZones.Tehran, Days = Days.Monday }];
        var sched = new AlarmScheduler(new TradingClock(s), []);
        var next = sched.Next(s.Alarms[0], H.Thr(2026, 12, 16, 12));
        Assert.Equal(H.Thr(2026, 12, 21, 18, 55), next!.AtUtc);
        var fires = sched.FiresBetween(H.Thr(2026, 12, 14, 0), H.Thr(2026, 12, 29, 0));
        Assert.Equal(3, fires.Count); // Mondays 14, 21, 28 Dec
    }

    [Fact]
    public void News_alarm_fires_before_matching_events()
    {
        var s = Defaults.Create();
        s.Alarms = [new AlarmConfig { Name = "news", Trigger = AlarmTrigger.News, NewsMinutesBefore = 5, Days = Days.All }];
        s.News.Impacts = [Impact.High];
        var sched = new AlarmScheduler(new TradingClock(s), ForexFactoryFeed.Parse(Feed));
        var fires = sched.FiresBetween(H.Ny(2026, 12, 16, 0), H.Ny(2026, 12, 17, 0));
        var f = Assert.Single(fires);
        Assert.Equal(H.Ny(2026, 12, 16, 8, 25), f.AtUtc);
    }

    [Fact]
    public void News_alarm_rings_once_for_simultaneous_releases()
    {
        // Owner's log 2026-12-18: two USD releases at 10:00 ET made the same alarm ring twice (two popups).
        var s = Defaults.Create();
        s.Alarms = [new AlarmConfig { Name = "Chaos", Trigger = AlarmTrigger.News, NewsMinutesBefore = 5, Days = Days.All }];
        s.News.Impacts = [Impact.Medium];
        const string feed = """
        [
          {"title":"Revised UoM Consumer Sentiment","country":"USD","date":"2026-12-18T10:00:00-05:00","impact":"Medium","forecast":"","previous":""},
          {"title":"Revised UoM Inflation Expectations","country":"USD","date":"2026-12-18T10:00:00-05:00","impact":"Medium","forecast":"","previous":""}
        ]
        """;
        var sched = new AlarmScheduler(new TradingClock(s), ForexFactoryFeed.Parse(feed));
        var f = Assert.Single(sched.FiresBetween(H.Ny(2026, 12, 18, 9), H.Ny(2026, 12, 18, 11)));
        Assert.Equal(H.Ny(2026, 12, 18, 9, 55), f.AtUtc);
        Assert.Contains("Consumer Sentiment", f.Detail);
        Assert.Contains("Inflation Expectations", f.Detail);
    }

    [Fact]
    public void Disabled_alarm_never_fires()
    {
        var s = Defaults.Create();
        s.Alarms[0].Enabled = false;
        var sched = new AlarmScheduler(new TradingClock(s), []);
        Assert.Empty(sched.FiresBetween(H.Ny(2026, 12, 14, 0), H.Ny(2026, 12, 21, 0)));
    }

    [Fact]
    public void Settings_round_trip_and_repair()
    {
        var s = Defaults.Create();
        s.Ranges[0].Days = Days.Monday | Days.Friday;
        var json = SettingsStore.Serialize(s);
        var back = SettingsStore.Deserialize(json);
        Assert.Equal(Days.Monday | Days.Friday, back.Ranges[0].Days);
        Assert.Equal(new TimeOnly(10, 30), back.Ranges[0].End);
        Assert.Equal(TimeZones.Tehran, back.HomeClock.ZoneId);

        var repaired = SettingsStore.Deserialize("{\"clocks\":[{\"label\":\"A\",\"zoneId\":\"UTC\"},{\"label\":\"B\",\"zoneId\":\"UTC\"}]}");
        Assert.Single(repaired.Clocks, c => c.IsHome);
        Assert.NotEmpty(repaired.Sessions);
    }

    [Fact]
    public async Task News_service_falls_back_to_cache_and_rate_limits()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aysa-test-" + Guid.NewGuid().ToString("N"));
        var cache = Path.Combine(dir, "news.json");
        var time = new FakeTime(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));
        var handler = new StubHandler { Body = Feed };
        var svc = new NewsService(new HttpClient(handler), cache, time);
        Assert.True(await svc.RefreshAsync());
        Assert.Equal(FeedStatus.Ok, svc.Status);
        Assert.True(File.Exists(cache));

        handler.Fail = true;
        Assert.False(await svc.RefreshAsync(force: true)); // within 10 min: no request
        time.Now += TimeSpan.FromMinutes(11);
        Assert.True(await svc.RefreshAsync(force: true));
        Assert.Equal(FeedStatus.Offline, svc.Status);
        Assert.Equal(4, svc.Events.Count); // keeps last good data

        var svc2 = new NewsService(new HttpClient(handler), cache, time);
        svc2.LoadCache();
        Assert.Equal(4, svc2.Events.Count);
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task News_service_switches_to_mt5_file_when_ff_fails_and_back()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aysa-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var mt5 = Path.Combine(dir, "AysaCalendar.json");
        var now = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
        var time = new FakeTime(now);
        // Same shape the MQL5 expert writes: UTC dates, UTF-8.
        File.WriteAllText(mt5, """
            [
            {"title":"Nonfarm Payrolls","country":"USD","date":"2026-12-18T13:30:00+00:00","impact":"High","forecast":"150K","previous":"227K"},
            {"title":"Fed Chair Speech","country":"USD","date":"2026-12-17T18:00:00+00:00","impact":"Medium","forecast":"","previous":""}
            ]
            """);
        File.SetLastWriteTimeUtc(mt5, now.UtcDateTime.AddMinutes(-5));
        var settings = new NewsSettings { Mt5FilePath = mt5 };
        var handler = new StubHandler { Body = Feed, Fail = true };
        var svc = new NewsService(new HttpClient(handler), Path.Combine(dir, "cache.json"), time) { Settings = () => settings };

        Assert.True(await svc.RefreshAsync());
        Assert.Equal(FeedStatus.Offline, svc.Status);
        Assert.Equal(NewsSource.MetaTrader5, svc.Source);
        Assert.Equal(2, svc.Events.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 18, 0, 0, TimeSpan.Zero), svc.Events[0].TimeUtc);

        handler.Fail = false;
        time.Now += TimeSpan.FromMinutes(11);
        Assert.True(await svc.RefreshAsync(force: true));
        Assert.Equal(NewsSource.ForexFactory, svc.Source);
        Assert.Equal(4, svc.Events.Count);

        // Stale file (MT5 closed for more than a day) is not used.
        handler.Fail = true;
        time.Now += TimeSpan.FromDays(2);
        Assert.True(await svc.RefreshAsync(force: true));
        Assert.Equal(NewsSource.ForexFactory, svc.Source);

        // Backup switched off: no MT5 even with a fresh file.
        File.SetLastWriteTimeUtc(mt5, time.Now.UtcDateTime);
        settings.Mt5Backup = false;
        time.Now += TimeSpan.FromMinutes(11);
        await svc.RefreshAsync(force: true);
        Assert.Equal(NewsSource.ForexFactory, svc.Source);

        // MT5 only: never calls Forex Factory.
        settings.Mt5Only = true;
        handler.Calls = 0;
        time.Now += TimeSpan.FromMinutes(11);
        Assert.True(await svc.RefreshAsync(force: true));
        Assert.Equal(0, handler.Calls);
        Assert.Equal(FeedStatus.Ok, svc.Status);
        Assert.Equal(NewsSource.MetaTrader5, svc.Source);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Log_writes_and_rolls_over()
    {
        var dir = Path.Combine(Path.GetTempPath(), "aysa-log-" + Guid.NewGuid().ToString("N"));
        Aysa.SessionTracker.Core.Diagnostics.Log.Init(dir);
        Aysa.SessionTracker.Core.Diagnostics.Log.Info("hello");
        Aysa.SessionTracker.Core.Diagnostics.Log.Error("boom", new InvalidOperationException("x"));
        var text = File.ReadAllText(Path.Combine(dir, "aysa.log"));
        Assert.Contains("INFO  hello", text);
        Assert.Contains("ERROR boom", text);
        Assert.Contains("InvalidOperationException", text);
        File.AppendAllText(Path.Combine(dir, "aysa.log"), new string('x', (int)Aysa.SessionTracker.Core.Diagnostics.Log.MaxBytes + 10));
        Aysa.SessionTracker.Core.Diagnostics.Log.Info("after");
        Assert.True(File.Exists(Path.Combine(dir, "aysa.1.log")));
        Assert.True(new FileInfo(Path.Combine(dir, "aysa.log")).Length < 200);
        Directory.Delete(dir, true);
    }

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public string Body { get; set; } = "[]";
        public bool Fail { get; set; }
        public int Calls { get; set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Fail) throw new HttpRequestException("offline");
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(Body) });
        }
    }
}

public class DefaultsTests
{
    [Fact]
    public void My_sessions_are_off_by_default_and_ff_on()
    {
        var s = Defaults.Create();
        Assert.False(s.General.ShowMySessions);
        Assert.True(s.General.ShowForexFactorySessions);
        var t = TimelineBuilder.Build(new TradingClock(s), H.Thr(2026, 12, 16, 17, 42), []);
        Assert.DoesNotContain(t.Lanes, l => l.GroupTitle.StartsWith("MY"));
    }
}

public class SessionEdgeTests
{
    [Fact]
    public void London_open_is_reported_once_in_its_second()
    {
        var s = Defaults.Create();
        var c = new TradingClock(s);
        var open = H.At("Europe/London", 2026, 12, 16, 8);
        var edges = c.SessionEdgesBetween(open.AddSeconds(-1), open);
        Assert.Contains(edges, e => e.Opens && e.Session.Name == "London" && e.At == open);
        Assert.Empty(c.SessionEdgesBetween(open, open.AddSeconds(1)));
    }

    [Fact]
    public void No_edges_while_market_closed_or_bar_hidden()
    {
        var s = Defaults.Create();
        var c = new TradingClock(s);
        var sat = H.Ny(2026, 12, 19, 0);
        Assert.Empty(c.SessionEdgesBetween(sat, sat.AddHours(24)));
        s.General.ShowForexFactorySessions = false;
        var wed = H.Ny(2026, 12, 16, 0);
        Assert.Empty(c.SessionEdgesBetween(wed, wed.AddHours(24)));
    }

    [Fact]
    public void New_general_options_default_on()
    {
        var s = Defaults.Create();
        Assert.True(s.General.SessionDing);
        Assert.True(s.General.HighlightKeyRange);
        var old = Aysa.SessionTracker.Core.Settings.SettingsStore.Deserialize("{\"schemaVersion\":1,\"general\":{\"showSeconds\":true}}");
        Assert.True(old.General.SessionDing);
    }
}

public class ThemeSettingTests
{
    [Fact]
    public void Old_settings_keep_the_dark_theme_and_the_choice_round_trips()
    {
        var old = Aysa.SessionTracker.Core.Settings.SettingsStore.Deserialize("{\"schemaVersion\":1,\"general\":{\"showSeconds\":true}}");
        Assert.Equal(Aysa.SessionTracker.Core.Model.AppTheme.Dark, old.General.Theme);
        old.General.Theme = Aysa.SessionTracker.Core.Model.AppTheme.System;
        var back = Aysa.SessionTracker.Core.Settings.SettingsStore.Deserialize(Aysa.SessionTracker.Core.Settings.SettingsStore.Serialize(old));
        Assert.Equal(Aysa.SessionTracker.Core.Model.AppTheme.System, back.General.Theme);
    }
}

public class UpdateCheckerTests
{
    private const string Json = """
        {"product":"Aysa Session Tracker","version":"1.4.0","released":"2027-01-10","changelogUrl":"https://aysatrade.ir/session-tracker#changelog","sizeBytes":1}
        """;

    [Fact]
    public void Parses_version_json()
    {
        var info = Aysa.SessionTracker.Core.Updates.UpdateChecker.Parse(Json)!;
        Assert.Equal(new Version(1, 4, 0), info.Version);
        Assert.Equal("2027-01-10", info.Released);
        Assert.Equal("https://aysatrade.ir/session-tracker#changelog", info.PageUrl);
        Assert.Null(Aysa.SessionTracker.Core.Updates.UpdateChecker.Parse("""{"version":"abc"}"""));
        Assert.Equal(Aysa.SessionTracker.Core.Updates.UpdateChecker.PageUrl,
            Aysa.SessionTracker.Core.Updates.UpdateChecker.Parse("""{"version":"2.0.0","changelogUrl":"javascript:x"}""")!.PageUrl);
    }

    [Theory]
    [InlineData("1.3.1.0", "1.4.0", true)]
    [InlineData("1.3.1.0", "1.3.1", false)]
    [InlineData("1.3.1.0", "1.3.0", false)]
    [InlineData("1.3.1.0", "1.3.10", true)]
    public async Task Reports_only_newer_versions(string current, string remote, bool expected)
    {
        var handler = new Handler($$"""{"version":"{{remote}}"}""");
        var c = new Aysa.SessionTracker.Core.Updates.UpdateChecker(new HttpClient(handler), Version.Parse(current));
        await c.CheckAsync(DateTimeOffset.UtcNow);
        Assert.Equal(expected, c.Available is not null);
    }

    [Fact]
    public async Task Failure_is_silent_and_retries_after_an_hour()
    {
        var handler = new Handler(null);
        var c = new Aysa.SessionTracker.Core.Updates.UpdateChecker(new HttpClient(handler), new Version(1, 3, 1));
        var now = DateTimeOffset.UtcNow;
        await c.CheckAsync(now);
        Assert.Null(c.Available);
        Assert.False(c.IsDue(now.AddMinutes(30)));
        Assert.True(c.IsDue(now.AddHours(1)));
    }

    private static readonly DateTimeOffset Now = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    // current, json, expected banner version (null = no banner), expected withdrawn flag
    [InlineData("1.3.3", """{"version":"1.3.4"}""", "1.3.4", false)]
    [InlineData("1.3.3", """{"version":"1.3.4","paused":true}""", null, false)]
    [InlineData("1.3.3", """{"version":"1.3.4","paused":false}""", "1.3.4", false)]
    [InlineData("1.3.3", """{"version":"1.3.4","notifyAfter":"2027-01-11T00:00:00Z"}""", null, false)]
    [InlineData("1.3.3", """{"version":"1.3.4","notifyAfter":"2027-01-10T11:00:00Z"}""", "1.3.4", false)]
    [InlineData("1.3.3", """{"version":"1.3.4","notifyAfter":"tomorrow"}""", null, false)]
    [InlineData("1.3.4", """{"version":"1.3.3","withdrawn":["1.3.4"]}""", "1.3.3", true)]
    [InlineData("1.3.4", """{"version":"1.3.3","withdrawn":["1.3.4"],"paused":true}""", "1.3.3", true)]
    [InlineData("1.3.3", """{"version":"1.3.3","withdrawn":["1.3.4"]}""", null, false)]
    [InlineData("1.3.4", """{"version":"1.3.4","withdrawn":["1.3.4"]}""", null, false)]
    [InlineData("1.3.4", """{"version":"1.3.3","withdrawn":"1.3.4"}""", null, false)]
    public void Release_control_fields(string current, string json, string? expected, bool withdrawn)
    {
        var u = Aysa.SessionTracker.Core.Updates.UpdateChecker.Decide(
            Aysa.SessionTracker.Core.Updates.UpdateChecker.Parse(json),
            Aysa.SessionTracker.Core.Updates.UpdateChecker.ParseControl(json), Version.Parse(current), Now);
        Assert.Equal(expected, u?.Display);
        Assert.Equal(withdrawn, u?.CurrentWithdrawn ?? false);
    }

    [Fact]
    public void Site_version_json_parses_without_release_control()
    {
        // Same shape as the site's version.json (1.3.3, before the release-control fields existed).
        const string json = """
            {"product":"Aysa Session Tracker","version":"1.3.3","released":"2026-12-19","platform":"win-x64","sizeBytes":12914637,
             "sha256":"185c1b01","changelogUrl":"https://aysatrade.ir/session-tracker#changelog",
             "macos":{"platform":"macos-universal","sizeBytes":15336476,"sha256":"151c46da"}}
            """;
        Assert.NotNull(Aysa.SessionTracker.Core.Updates.UpdateChecker.Parse(json));
        Assert.Equal(Aysa.SessionTracker.Core.Updates.ReleaseControl.None.Paused, Aysa.SessionTracker.Core.Updates.UpdateChecker.ParseControl(json).Paused);
        Assert.Empty(Aysa.SessionTracker.Core.Updates.UpdateChecker.ParseControl(json).Withdrawn);
        Assert.Null(Aysa.SessionTracker.Core.Updates.UpdateChecker.ParseControl(json).NotifyAfter);
    }

    private sealed class Handler(string? body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (body is null) throw new HttpRequestException("offline");
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}

public class AlarmRingRuleTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FireFromBeforeStartNeverRings_EvenIfOnlySecondsLate()
    {
        // App opened 10 s after the alarm time: the old rule (late > 60 s) rang it; now it is a silent "missed".
        Assert.False(AlarmScheduler.ShouldRing(Start.AddSeconds(-10), Start, Start));
        Assert.False(AlarmScheduler.ShouldRing(Start.AddMinutes(-30), Start, Start));
    }

    [Fact]
    public void FireWhileRunningRings()
    {
        Assert.True(AlarmScheduler.ShouldRing(Start, Start, Start));
        Assert.True(AlarmScheduler.ShouldRing(Start.AddMinutes(5), Start.AddMinutes(5).AddSeconds(1), Start));
    }

    [Fact]
    public void FireNoticedLateWhileRunningIsMissed()
    {
        // e.g. the PC slept through the alarm.
        Assert.False(AlarmScheduler.ShouldRing(Start.AddMinutes(5), Start.AddMinutes(7), Start));
    }
}

public class RangeDingTests
{
    [Fact]
    public void BackToBackRangesDingOnceAtTheJoin_AndRangeSwitchIsRespected()
    {
        var s = Defaults.Create();
        s.Ranges =
        [
            new RangeConfig { Name = "A", Start = new(8, 0), End = new(9, 0), ZoneId = TimeZones.NewYork, Days = Days.All },
            new RangeConfig { Name = "B", Start = new(9, 0), End = new(10, 0), ZoneId = TimeZones.NewYork, Days = Days.All },
            new RangeConfig { Name = "C", Start = new(11, 0), End = new(12, 0), ZoneId = TimeZones.NewYork, Days = Days.All, Ding = false },
        ];
        var clock = new TradingClock(s);
        var edges = clock.RangeEdgesBetween(H.Ny(2026, 12, 16, 7), H.Ny(2026, 12, 16, 13));
        Assert.Equal([H.Ny(2026, 12, 16, 8), H.Ny(2026, 12, 16, 9), H.Ny(2026, 12, 16, 10)], edges);
    }

    [Fact]
    public void KillzonesAreSilentByDefault_KeyRangesDing_ExplicitChoiceWins()
    {
        Assert.True(new RangeConfig { Kind = RangeKind.KeyRange }.DingOn);
        Assert.False(new RangeConfig { Kind = RangeKind.Killzone }.DingOn);
        Assert.True(new RangeConfig { Kind = RangeKind.Killzone, Ding = true }.DingOn);
        Assert.False(new RangeConfig { Kind = RangeKind.KeyRange, Ding = false }.DingOn);
    }
}
