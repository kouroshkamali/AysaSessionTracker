using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Aysa.SessionTracker.App;
using Aysa.SessionTracker.App.Views;
using Aysa.SessionTracker.Core;

// Renders the app's windows at fixed moments to PNG files, for design review.
// Usage: Snapshot <outDir>   (SNAP_THEME=light renders the light theme, SNAP_THEME=system follows this machine)
var outDir = args.Length > 0 ? args[0] : "snapshots";
Directory.CreateDirectory(outDir);

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();
Ui.Apply(Application.Current!);

const string SampleNews = """
[
  {"title":"Retail Sales m/m","country":"USD","date":"2026-12-16T08:30:00-05:00","impact":"High","forecast":"0.4%","previous":"0.2%"},
  {"title":"Crude Oil Inventories","country":"USD","date":"2026-12-16T10:30:00-05:00","impact":"Medium","forecast":"","previous":"-1.2M"},
  {"title":"FOMC Member Speaks","country":"USD","date":"2026-12-16T13:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"Unemployment Claims","country":"USD","date":"2026-12-17T08:30:00-05:00","impact":"High","forecast":"225K","previous":"231K"},
  {"title":"Philly Fed Manufacturing Index","country":"USD","date":"2026-12-17T08:30:00-05:00","impact":"High","forecast":"","previous":""},
  {"title":"Existing Home Sales","country":"USD","date":"2026-12-17T10:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"10-y TIPS Auction","country":"USD","date":"2026-12-17T13:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"FOMC Member Daly Speaks","country":"USD","date":"2026-12-17T14:30:00-05:00","impact":"High","forecast":"","previous":""},
  {"title":"Core PCE Price Index m/m","country":"USD","date":"2026-12-18T08:30:00-05:00","impact":"High","forecast":"","previous":""},
  {"title":"Revised UoM Consumer Sentiment","country":"USD","date":"2026-12-18T10:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"Personal Spending m/m","country":"USD","date":"2026-12-18T08:30:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"Revised UoM Inflation Expectations","country":"USD","date":"2026-12-18T10:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"Final GDP q/q","country":"USD","date":"2026-12-22T08:30:00-05:00","impact":"High","forecast":"","previous":""},
  {"title":"Durable Goods Orders m/m","country":"USD","date":"2026-12-22T08:30:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"CB Consumer Confidence","country":"USD","date":"2026-12-22T10:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"Richmond Manufacturing Index","country":"USD","date":"2026-12-22T10:00:00-05:00","impact":"Medium","forecast":"","previous":""},
  {"title":"Flash Manufacturing PMI","country":"USD","date":"2026-12-21T09:45:00-05:00","impact":"Medium","forecast":"","previous":""}
]
""";

var Theme = (Environment.GetEnvironmentVariable("SNAP_THEME") ?? "").ToLowerInvariant() switch
{
    "light" => Aysa.SessionTracker.Core.Model.AppTheme.Light,
    "system" => Aysa.SessionTracker.Core.Model.AppTheme.System,
    _ => Aysa.SessionTracker.Core.Model.AppTheme.Dark,
};

void Shot(string name, DateTimeOffset now, Func<AppHost, Window> make, double w, double h, bool offline = false, bool backup = false)
{
    var folder = Path.Combine(Path.GetTempPath(), "aysa-snap-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    File.WriteAllText(Path.Combine(folder, "ff_calendar_cache.json"), SampleNews);
    // "updated HH:mm" must be before the rendered moment, not the real time of the render.
    File.SetLastWriteTimeUtc(Path.Combine(folder, "ff_calendar_cache.json"), now.UtcDateTime.AddMinutes(-35));
    AppHost.NowOverride = now;
    var host = new AppHost(null, folder);
    host.Settings.General.Theme = Theme;
    host.ReapplyTheme();
    if (offline) typeof(Aysa.SessionTracker.Core.News.NewsService).GetProperty("Status")!.SetValue(host.News, Aysa.SessionTracker.Core.News.FeedStatus.Offline);
    else typeof(Aysa.SessionTracker.Core.News.NewsService).GetProperty("Status")!.SetValue(host.News, Aysa.SessionTracker.Core.News.FeedStatus.Ok);
    if (backup)
    {
        // Forex Factory down, biquote.io in use (same sample events, loaded 4 minutes ago).
        typeof(Aysa.SessionTracker.Core.News.NewsService).GetProperty("Source")!.SetValue(host.News, Aysa.SessionTracker.Core.News.NewsSource.Biquote);
        typeof(Aysa.SessionTracker.Core.News.NewsService).GetProperty("BackupUpdatedUtc")!.SetValue(host.News, (DateTimeOffset?)now.AddMinutes(-4));
    }
    var win = make(host);
    win.Width = w; win.Height = h;
    win.Show();
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    // Second pass: runs work the window posted after its first layout (e.g. the re-measure after a banner change).
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    var frame = win.CaptureRenderedFrame();
    frame?.Save(Path.Combine(outDir, name + ".png"));
    win.Close();
    Console.WriteLine($"{name}: {(frame is null ? "no frame" : "ok")}");
}

var weekday = TimeZones.FromLocal(new DateOnly(2026, 12, 16), new TimeOnly(17, 42, 8), TimeZones.Tehran);
var saturday = TimeZones.FromLocal(new DateOnly(2026, 12, 19), new TimeOnly(17, 42, 8), TimeZones.Tehran);

Shot("main-wide", weekday, h => new MainWindow(h), 1080, 853);
Shot("main-update", weekday, h =>
{
    typeof(Aysa.SessionTracker.Core.Updates.UpdateChecker).GetProperty("Available")!
        .SetValue(h.Updates, new Aysa.SessionTracker.Core.Updates.UpdateInfo(new Version(1, 4, 0), "1.4.0", "2027-01-10", AppHost.WebsiteUrl));
    return new MainWindow(h);
}, 1080, 853);
Shot("main-withdrawn", weekday, h =>
{
    typeof(Aysa.SessionTracker.Core.Updates.UpdateChecker).GetProperty("Available")!
        .SetValue(h.Updates, new Aysa.SessionTracker.Core.Updates.UpdateInfo(new Version(1, 3, 3), "1.3.3", "2026-12-19", AppHost.WebsiteUrl, CurrentWithdrawn: true));
    return new MainWindow(h);
}, 1080, 853);
Shot("main-narrow", weekday, h => new MainWindow(h) { Topmost = true }, 560, 1300);
Shot("main-closed-offline", saturday, h => new MainWindow(h), 1080, 900, offline: true);
Shot("main-backup", weekday, h => new MainWindow(h), 1080, 853, offline: true, backup: true);
Shot("settings-news-backup", weekday, h => new SettingsWindow(h, "news"), 880, 1300, offline: true, backup: true);
Shot("mini", weekday, h => new MiniWindow(h), 1080, 64);
AppHost.PreviewAlarmSounding = true;
Shot("main-alarm", weekday, h => new MainWindow(h), 1080, 853);
Shot("mini-alarm", weekday, h => new MiniWindow(h), 1080, 64);
AppHost.PreviewAlarmSounding = false;
if (Environment.GetEnvironmentVariable("SNAP_ALARM") == "1")
{
    Shot("alarm-missed", weekday, h => new AlarmWindow(h, new Aysa.SessionTracker.Core.Alarms.AlarmFire(h.Settings.Alarms[0], weekday.AddMinutes(-3), "USD Revised UoM Consumer Sentiment in 5 min"), missed: true), 440, 190);
    Shot("alarm-ringing", weekday, h => new AlarmWindow(h, new Aysa.SessionTracker.Core.Alarms.AlarmFire(h.Settings.Alarms[0], weekday, "USD Revised UoM Consumer Sentiment in 5 min"), missed: false), 440, 190);
}
var noRange = TimeZones.FromLocal(new DateOnly(2026, 12, 16), new TimeOnly(20, 42, 8), TimeZones.Tehran);
Shot("main-wide-norange", noRange, h => new MainWindow(h), 1080, 853);
Shot("mini-norange", noRange, h => new MiniWindow(h), 1080, 64);
// News details: one upcoming event, two events at the same time (timeline dots), and a released one with an actual number
// (only a future source gives actuals; the Forex Factory feed has none).
IReadOnlyList<Aysa.SessionTracker.Core.News.NewsEvent> Ev(AppHost h, params string[] titles) =>
    titles.Select(t => h.News.Events.First(e => e.Title == t)).ToList();
Shot("news-detail", weekday, h => new NewsDetailWindow(h, Ev(h, "Retail Sales m/m")), 460, 420);
Shot("news-detail-two", weekday.AddDays(1).AddHours(-1), h => new NewsDetailWindow(h, Ev(h, "Unemployment Claims", "Philly Fed Manufacturing Index")), 460, 640);
Shot("news-detail-actual", weekday.AddDays(2).AddHours(-1), h => new NewsDetailWindow(h,
    [Ev(h, "Core PCE Price Index m/m")[0] with { Forecast = "0.2%", Previous = "0.3%", Actual = "0.3%", Revised = "0.2%", SourceUrl = "https://www.bea.gov/" }]), 460, 460);
Shot("help", weekday, h => new HelpWindow(h), 760, 1500);
foreach (var page in new[] { "general", "clocks", "ranges", "alarms", "news" })
    Shot("settings-" + page, weekday, h => new SettingsWindow(h, page), 880, 1300);
