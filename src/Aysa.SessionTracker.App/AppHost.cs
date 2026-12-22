using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using Aysa.SessionTracker.App.Services;
using Aysa.SessionTracker.App.Views;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Alarms;
using Aysa.SessionTracker.Core.Diagnostics;
using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;
using Aysa.SessionTracker.Core.Settings;
using Aysa.SessionTracker.Core.Updates;

namespace Aysa.SessionTracker.App;

/// <summary>Owns settings, the 1-second tick, alarms, news, tray and windows.</summary>
public sealed class AppHost
{
    public static AppHost Current { get; private set; } = null!;

    private readonly IClassicDesktopStyleApplicationLifetime? _desktop;
    private readonly SettingsStore _store;
    private readonly DispatcherTimer _timer;
    private DateTimeOffset _lastTick;
    private DateTimeOffset _lastAlarmCheck;
    private DateTimeOffset _startedUtc;
    private DateTimeOffset _lastSave;
    private long _lastSecond = -1;
    private TrayIcon? _tray;

    public AppSettings Settings { get; private set; }
    public TradingClock Clock { get; private set; }
    public NewsService News { get; }
    public UpdateChecker Updates { get; }
    public AudioPlayer Audio { get; } = new();
    /// <summary>Separate player so a session ding never cuts off a ringing alarm.</summary>
    public AudioPlayer DingPlayer { get; } = new();
    /// <summary>Sound previews in Settings: separate so previewing never silences a ringing alarm.</summary>
    public AudioPlayer PreviewPlayer { get; } = new();
    private long _lastMinute = -1;
    private readonly bool _liveChecks;
    private DateTimeOffset _lastDingCheck;

    public MainWindow? Main { get; private set; }
    public MiniWindow? Mini { get; private set; }
    private SettingsWindow? _settingsWindow;
    private HelpWindow? _helpWindow;
    private NewsDetailWindow? _newsWindow;
    private readonly List<AlarmWindow> _ringing = [];

    public event Action<DateTimeOffset>? Tick;
    public event Action? SettingsChanged;

    public AppHost(IClassicDesktopStyleApplicationLifetime? desktop, string? settingsFolder = null)
    {
        Current = this;
        _desktop = desktop;
        // System quit (macOS Cmd+Q / Dock Quit / restart, Windows log-off or shut-down): allow it, save first.
        if (desktop is not null) desktop.ShutdownRequested += (_, _) => PrepareExit("Quit requested by the system");
        var folder = settingsFolder ?? SettingsStore.DefaultFolder();
        _liveChecks = settingsFolder is null; // false for the Snapshot tool and tests: no network checks
        if (settingsFolder is null) Log.Init(Path.Combine(folder, "logs"));
        _store = new SettingsStore(Path.Combine(folder, "settings.json"));
        Settings = _store.Load();
        Clock = new TradingClock(Settings);
        ApplyThemeColors();
        News = new NewsService(new HttpClient { Timeout = TimeSpan.FromSeconds(20) }, Path.Combine(folder, "ff_calendar_cache.json"), TimeProvider.System);
        News.Settings = () => Settings.News;
        News.LoadCache();
        News.Changed += () => Dispatcher.UIThread.Post(() => Tick?.Invoke(Now));
        Dispatcher.UIThread.UnhandledException += (_, e) => Log.Error("Unhandled UI exception", e.Exception);
        Updates = new UpdateChecker(new HttpClient { Timeout = TimeSpan.FromSeconds(20) },
            typeof(AppHost).Assembly.GetName().Version ?? new Version(0, 0, 0));
        Updates.Changed += () => Dispatcher.UIThread.Post(() => Tick?.Invoke(Now));
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Normal, OnTimer);
    }

    /// <summary>Fixed instant for screenshots and tests; null = real time.</summary>
    public static DateTimeOffset? NowOverride { get; set; }
    public static DateTimeOffset Now => NowOverride ?? DateTimeOffset.UtcNow;

    public void Start()
    {
        var now = Now;
        _startedUtc = now;
        _lastTick = now;
        _lastDingCheck = now;
        // Report alarms missed while the app was closed (up to 12 h back), without sound.
        var since = Settings.LastAlarmCheckUtc is { } last && now - last < AlarmScheduler.MissedLookback ? last : now;
        _lastAlarmCheck = since;

        Log.Info($"Start · Aysa Session Tracker {typeof(AppHost).Assembly.GetName().Version?.ToString(3)} · {System.Runtime.InteropServices.RuntimeInformation.OSDescription} · .NET {Environment.Version}");
        SetupTray();
        // macOS: clicking the Dock icon while the window is hidden (closed to the menu bar) shows it again.
        if (Application.Current?.TryGetFeature<Avalonia.Controls.ApplicationLifetimes.IActivatableLifetime>() is { } activatable)
            activatable.Activated += (_, e) =>
            {
                if (e.Kind == Avalonia.Controls.ApplicationLifetimes.ActivationKind.Reopen && !_exiting && Mini is not { IsVisible: true })
                    ShowMain();
            };
        var autostart = Environment.GetCommandLineArgs().Contains(AutoStart.Flag);
        var mode = autostart ? Settings.General.StartMode : StartMode.Normal;
        switch (mode)
        {
            case StartMode.Mini: ShowMini(); break;
            case StartMode.Tray: break;
            default: ShowMain(); break;
        }
        AutoStart.Apply(Settings.General.StartWithWindows);
        _ = News.RefreshAsync();
        _timer.Start();
        CheckAlarms(now);
        // First update check shortly after start, so it never slows the start-up.
        if (_liveChecks) DispatcherTimer.RunOnce(CheckUpdatesIfDue, TimeSpan.FromSeconds(20));
    }

    private void OnTimer(object? sender, EventArgs e)
    {
        var now = Now;
        // A jump of more than 5 s means sleep/resume or a clock change: refresh time-zone data.
        if ((now - _lastTick).Duration() > TimeSpan.FromSeconds(5))
        {
            Log.Info($"Clock jump of {(now - _lastTick).TotalSeconds:0} s (sleep/resume or clock change)");
            TimeZones.Reset();
        }
        _lastTick = now;
        var second = now.ToUnixTimeSeconds();
        if (second == _lastSecond) return;
        _lastSecond = second;

        CheckAlarms(now);
        CheckSessionDing(now);
        var minute = second / 60;
        if (minute != _lastMinute)
        {
            _lastMinute = minute;
            CheckUpdatesIfDue();
        }
        Tick?.Invoke(now);
        if (News.IsDue(now) && Settings.News.Enabled) _ = News.RefreshAsync();
        if (now - _lastSave > TimeSpan.FromMinutes(1))
        {
            Settings.LastAlarmCheckUtc = _lastAlarmCheck;
            Save();
        }
    }

    private void CheckAlarms(DateTimeOffset now)
    {
        if (now <= _lastAlarmCheck) { _lastAlarmCheck = now; return; }
        var sched = new AlarmScheduler(Clock, News.Events);
        var fires = sched.FiresBetween(_lastAlarmCheck, now);
        _lastAlarmCheck = now;
        foreach (var f in fires)
        {
            Ring(f, missed: !AlarmScheduler.ShouldRing(f.AtUtc, now, _startedUtc));
        }
    }

    /// <summary>One short ding when any visible session opens or closes. Skipped after sleep (edge more than 5 s old).</summary>
    private void CheckSessionDing(DateTimeOffset now)
    {
        var from = _lastDingCheck;
        _lastDingCheck = now;
        if (!Settings.General.SessionDing || now <= from) return;
        var edges = Clock.SessionEdgesBetween(from, now).Select(e => e.At).Concat(Clock.RangeEdgesBetween(from, now));
        if (edges.Any(at => now - at <= TimeSpan.FromSeconds(5))) PlayDing();
    }

    private void CheckUpdatesIfDue()
    {
        if (!_liveChecks || !Settings.General.CheckForUpdates || !Updates.IsDue(Now)) return;
        _ = Updates.CheckAsync(Now);
    }

    /// <summary>
    /// "Check for updates" button (Help window, tray): checks now, even with the automatic check switched off, and
    /// un-hides the banner for a version the user dismissed earlier.
    /// </summary>
    public async Task<UpdateCheckResult> CheckUpdatesNowAsync()
    {
        Log.Info("Manual update check");
        var r = await Updates.CheckAsync(Now);
        if (r == UpdateCheckResult.Available && Settings.General.DismissedUpdateVersion is not null)
        {
            Settings.General.DismissedUpdateVersion = null;
            Save();
        }
        Tick?.Invoke(Now);
        return r;
    }

    /// <summary>Hides the update banner until a newer version than this one appears.</summary>
    public void DismissUpdate()
    {
        if (Updates.Available is not { } u) return;
        Settings.General.DismissedUpdateVersion = u.Display;
        Save();
        Tick?.Invoke(Now);
    }

    public void PlayDing(int? volume = null) =>
        DingPlayer.Play(AudioPlayer.DingPath, volume ?? Settings.General.SessionDingVolume, loop: false);

    private void Ring(AlarmFire fire, bool missed)
    {
        Log.Info($"Alarm {(missed ? "missed" : "rings")}: {fire.Alarm.Name} at {fire.AtUtc:u}");
        var w = new AlarmWindow(this, fire, missed);
        _ringing.Add(w);
        w.Closed += (_, _) =>
        {
            _ringing.Remove(w);
            // Stop on any ringing popup silences the alarm sound; other popups stay open, silent.
            if (!w.Missed || !_ringing.Any(x => x.IsSounding))
            {
                Audio.Stop();
                foreach (var x in _ringing) x.MarkSilent();
            }
            Tick?.Invoke(Now);
        };
        w.Show();
        if (!missed && !_ringing.Any(x => x != w && x.IsSounding))
            w.StartSound();
        Tick?.Invoke(Now);
    }

    /// <summary>True while an alarm sound is playing (drives the main window's Stop banner).</summary>
    public bool AlarmSounding => PreviewAlarmSounding || _ringing.Any(x => x.IsSounding);

    /// <summary>Snapshot tool only: shows the Stop controls without playing a sound.</summary>
    public static bool PreviewAlarmSounding { get; set; }

    /// <summary>
    /// Stops every alarm sound and closes the ringing popups. Reachable from the tray, the main window, the mini
    /// window and Esc, so a sound can always be stopped even if a popup is hidden or off-screen.
    /// </summary>
    public void StopAlarms()
    {
        Audio.Stop();
        foreach (var w in _ringing.Where(x => !x.Missed).ToList()) w.Close();
        Log.Info("Alarm sound stopped");
        Tick?.Invoke(Now);
    }

    public void Snooze(AlarmFire fire, TimeSpan delay)
    {
        DispatcherTimer.RunOnce(() => Ring(fire with { AtUtc = Now }, missed: false), delay);
    }

    // ---------- settings ----------

    public void ApplySettings(AppSettings s)
    {
        Settings = SettingsStore.Migrate(s);
        Log.Info("Settings saved");
        Clock = new TradingClock(Settings);
        AutoStart.Apply(Settings.General.StartWithWindows);
        if (ApplyThemeColors()) RebuildWindows();
        if (Main is not null) Main.Topmost = Settings.General.MainAlwaysOnTop;
        Save();
        SettingsChanged?.Invoke();
        Tick?.Invoke(Now);
        _ = News.RefreshAsync();
    }

    // ---------- theme ----------

    /// <summary>The colour set the theme setting resolves to now ("Match system" asks the OS).</summary>
    public static Palette ResolvePalette(AppTheme theme) => theme switch
    {
        AppTheme.Light => Ui.Light,
        AppTheme.System => Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == Avalonia.Platform.PlatformThemeVariant.Light
            ? Ui.Light : Ui.Dark,
        _ => Ui.Dark,
    };

    private bool _watchingSystemTheme;

    /// <summary>Sets the palette and Fluent theme variant from the setting. Returns true when the colours changed.</summary>
    private bool ApplyThemeColors()
    {
        if (!_watchingSystemTheme && Application.Current?.PlatformSettings is { } ps)
        {
            _watchingSystemTheme = true;
            ps.ColorValuesChanged += (_, _) => Dispatcher.UIThread.Post(() =>
            {
                if (Settings.General.Theme == AppTheme.System && ApplyThemeColors()) RebuildWindows();
            });
        }
        var p = ResolvePalette(Settings.General.Theme);
        var changed = p != Ui.P;
        Ui.SetPalette(p);
        if (Application.Current is { } app) Ui.Apply(app);
        if (changed) Log.Info($"Theme: {(p.IsLight ? "light" : "dark")} ({Settings.General.Theme})");
        return changed;
    }

    /// <summary>Re-reads the theme setting (used by the Snapshot tool) and rebuilds open windows if the colours changed.</summary>
    public void ReapplyTheme() { if (ApplyThemeColors()) RebuildWindows(); }

    private bool _rebuilding;

    /// <summary>Windows take their colours when built: after a theme change, close and rebuild the open ones in place.</summary>
    private void RebuildWindows()
    {
        if (_exiting) return;
        _rebuilding = true;
        try
        {
            if (Main is { } m)
            {
                var visible = m.IsVisible;
                m.Close(); // MainClosing lets it close while _rebuilding; placement is saved by the window
                Main = null;
                if (visible) ShowMain();
            }
            if (Mini is { } mini)
            {
                var visible = mini.IsVisible;
                mini.Close();
                Mini = null;
                if (visible) ShowMini();
            }
            if (_helpWindow is { } h)
            {
                h.Close();
                ShowHelp();
            }
            _newsWindow?.Close();
        }
        finally { _rebuilding = false; }
    }

    public void Save()
    {
        _lastSave = Now;
        try { _store.Save(Settings); } catch { /* disk full / locked: retry next minute */ }
    }

    public string SettingsPath => _store.Path;

    // ---------- windows ----------

    public void ShowMain()
    {
        if (Main is null)
        {
            Main = new MainWindow(this);
            Main.Closed += (_, _) => Main = null;
        }
        Mini?.Close();
        Main.Show();
        if (Main.WindowState == WindowState.Minimized) Main.WindowState = WindowState.Normal;
        Main.Activate();
    }

    public void ShowMini()
    {
        if (Mini is null)
        {
            Mini = new MiniWindow(this);
            Mini.Closed += (_, _) => Mini = null;
        }
        Main?.Hide();
        Mini.Show();
    }

    /// <summary>This build's version, x.y.z (shown in the main window caption and Help).</summary>
    public static string VersionText => typeof(AppHost).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    public const string WebsiteUrl = "https://aysatrade.ir/session-tracker";

    /// <summary>Opens the app's web page in the default browser.</summary>
    public void OpenWebsite() => OpenUrl(WebsiteUrl);

    public void OpenUrl(string url)
    {
        var top = (TopLevel?)Anchor ?? Main ?? (TopLevel?)Mini;
        if (top is not null) { _ = top.Launcher.LaunchUriAsync(new Uri(url)); return; }
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Warn("Could not open the website", ex); }
    }

    /// <summary>The window new popups should appear next to: the visible main or mini window.</summary>
    public Window? Anchor => Main is { IsVisible: true } ? Main : Mini is { IsVisible: true } ? Mini : null;

    public void ShowSettings(string? page = null)
    {
        if (page == "help") { ShowHelp(); return; }
        if (_settingsWindow is null)
        {
            var w = _settingsWindow = new SettingsWindow(this, page);
            w.Closed += (_, _) => { Settings.General.SettingsPlacement = WindowPlacementHelper.Capture(w); Save(); _settingsWindow = null; };
            WindowPlacementHelper.RestoreSize(w, Settings.General.SettingsPlacement);
            WindowPlacementHelper.CenterOn(w, Anchor, Settings.General.MainPlacement);
            _settingsWindow.Show();
        }
        else
        {
            if (page is not null) _settingsWindow.Navigate(page);
            if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
            _settingsWindow.Activate();
        }
    }

    /// <summary>Details window for clicked news (one row, or all timeline dots at one time). Only one is open at a time.</summary>
    public void ShowNewsDetails(IReadOnlyList<Core.News.NewsEvent> events)
    {
        if (events.Count == 0) return;
        _newsWindow?.Close();
        var w = _newsWindow = new NewsDetailWindow(this, events);
        w.Closed += (_, _) => { if (_newsWindow == w) _newsWindow = null; };
        if (Anchor is { } owner) w.Show(owner);
        else { w.WindowStartupLocation = WindowStartupLocation.CenterScreen; w.Show(); }
    }

    public void ShowHelp() => ShowHelp(checkUpdates: false);

    public void ShowHelp(bool checkUpdates)
    {
        if (_helpWindow is null)
        {
            var w = _helpWindow = new HelpWindow(this);
            w.Closed += (_, _) => { Settings.General.HelpPlacement = WindowPlacementHelper.Capture(w); Save(); _helpWindow = null; };
            WindowPlacementHelper.RestoreSize(w, Settings.General.HelpPlacement);
            WindowPlacementHelper.CenterOn(w, Anchor, Settings.General.MainPlacement);
            _helpWindow.Show();
        }
        else
        {
            if (_helpWindow.WindowState == WindowState.Minimized) _helpWindow.WindowState = WindowState.Normal;
            _helpWindow.Activate();
        }
        if (checkUpdates) _helpWindow.CheckUpdates();
    }

    /// <summary>Main window close button: hide to tray or quit.</summary>
    public void MainClosing(WindowClosingEventArgs e)
    {
        if (_exiting || _rebuilding) return;
        // Quit from the system (Cmd+Q, Dock → Quit, restart/shut down/log out on Mac or Windows): never hide to the
        // tray then, or the app blocks the quit and the OS restart (owner's Mac test, 2026-12-19).
        if (e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
        {
            PrepareExit($"Quit requested by the system ({e.CloseReason})");
            return;
        }
        if (Settings.General.CloseToTray && _tray is not null)
        {
            e.Cancel = true;
            Main?.Hide();
        }
        else
        {
            e.Cancel = true;
            Exit();
        }
    }

    private bool _exiting;

    /// <summary>True once the app is quitting; windows must not cancel their closing then.</summary>
    public bool IsExiting => _exiting;

    public void Exit()
    {
        if (_exiting) return;
        PrepareExit("Exit");
        _desktop?.Shutdown();
    }

    /// <summary>Saves and releases everything; the caller (or the system) then ends the app.</summary>
    private void PrepareExit(string reason)
    {
        if (_exiting) return;
        _exiting = true;
        Log.Info(reason);
        Settings.LastAlarmCheckUtc = _lastAlarmCheck;
        Save();
        _timer.Stop();
        Audio.Dispose();
        DingPlayer.Dispose();
        PreviewPlayer.Dispose();
        _tray?.Dispose();
    }

    private void SetupTray()
    {
        try
        {
            var menu = new NativeMenu();
            void Add(string text, Action a)
            {
                var item = new NativeMenuItem(text);
                item.Click += (_, _) => a();
                menu.Items.Add(item);
            }
            Add("Stop alarm sound", StopAlarms);
            menu.Items.Add(new NativeMenuItemSeparator());
            Add("Show", ShowMain);
            Add("Mini mode", ShowMini);
            Add("Settings", () => ShowSettings());
            Add("Help", ShowHelp);
            Add("Website", OpenWebsite);
            Add("Check for updates", () => ShowHelp(checkUpdates: true));
            menu.Items.Add(new NativeMenuItemSeparator());
            Add("Exit", Exit);
            _tray = new TrayIcon
            {
                Icon = Ui.TrayIcon,
                ToolTipText = "Aysa Session Tracker",
                Menu = menu,
                IsVisible = true,
            };
            _tray.Clicked += (_, _) => ShowMain();
            var icons = new TrayIcons { _tray };
            TrayIcon.SetIcons(Application.Current!, icons);
        }
        catch (Exception ex)
        {
            Log.Warn("Tray icon unavailable", ex);
            _tray = null; // no tray on this platform: closing the window exits
        }
    }
}
