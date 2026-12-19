using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Aysa.SessionTracker.App.Services;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Alarms;
using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;
using Aysa.SessionTracker.Core.Settings;
using static Aysa.SessionTracker.App.Ui;
using static Aysa.SessionTracker.App.Views.Editors;

namespace Aysa.SessionTracker.App.Views;

/// <summary>Settings with a left navigation. Edits a copy; Save applies it, Cancel discards it.</summary>
public sealed class SettingsWindow : Window
{
    private readonly AppHost _host;
    private AppSettings _s;
    private string _original;
    private bool _closeConfirmed;
    private string _page;
    private readonly StackPanel _nav = new() { Spacing = 2 };
    private readonly ContentControl _content = new();
    private ScrollViewer _scroll = null!;
    private readonly TextBlock _status = T("", 12, color: Muted);

    private static readonly (string Id, string Title)[] Pages =
    [
        ("general", "General"), ("clocks", "Clocks"), ("ranges", "Sessions & ranges"), ("alarms", "Alarms"), ("news", "News"),
    ];

    public SettingsWindow(AppHost host, string? page)
    {
        _host = host;
        _s = Clone(host.Settings);
        _original = SettingsStore.Serialize(_s);
        _page = page ?? "general";
        Ui.StyleWindow(this, "Settings – Aysa Session Tracker");
        Width = 880; Height = 820; MinWidth = 640; MinHeight = 480;

        var navPanel = new Border
        {
            Background = B(SidebarBg), BorderBrush = B(Line), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(10, 18), Width = 190,
            Child = _nav,
        };
        var footer = new DockPanel { Margin = new Thickness(22, 12) };
        var buttons = Row(8, SecondaryButton("Cancel", Close), PrimaryButton("Save", SaveAndClose));
        DockPanel.SetDock(buttons, Dock.Right);
        footer.Children.Add(buttons);
        footer.Children.Add(_status);
        var footerBorder = new Border { BorderBrush = B(Line), BorderThickness = new Thickness(0, 1, 0, 0), Child = footer };

        var right = new DockPanel();
        DockPanel.SetDock(footerBorder, Dock.Bottom);
        right.Children.Add(footerBorder);
        right.Children.Add(_scroll = new ScrollViewer { Content = _content, Padding = new Thickness(22, 20), HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

        var root = new DockPanel();
        DockPanel.SetDock(navPanel, Dock.Left);
        root.Children.Add(navPanel);
        root.Children.Add(right);
        Content = root;
        Navigate(_page);
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close(); };
        Closing += OnClosing;
    }

    private bool HasChanges => SettingsStore.Serialize(_s) != _original;

    /// <summary>Closing with unsaved edits asks Save / Don't save / Cancel.</summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        // While the app quits (Exit, Cmd+Q, OS restart) never block it with a question: unsaved edits are dropped.
        if (_closeConfirmed || !HasChanges || _host.IsExiting
            || e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown)
        { _host.PreviewPlayer.Stop(); return; }
        e.Cancel = true;
        var answer = await ConfirmDialog.Ask(this, "Save changes?",
            "You changed settings that are not saved yet. Save them before closing?",
            ["Cancel", "Don't save", "Save"], primary: 2);
        if (answer == 2) { _host.ApplySettings(_s); _closeConfirmed = true; Close(); }
        else if (answer == 1) { _closeConfirmed = true; Close(); }
    }

    private static AppSettings Clone(AppSettings s) => SettingsStore.Deserialize(SettingsStore.Serialize(s));

    private void SaveAndClose()
    {
        _host.ApplySettings(_s);
        _closeConfirmed = true;
        Close();
    }

    public void Navigate(string page)
    {
        if (page == "help") { _host.ShowHelp(); page = _page is null or "help" ? "general" : _page; }
        if (_scroll is not null && page != _page) _scroll.Offset = default;
        _page = page;
        _nav.Children.Clear();
        _nav.Children.Add(new TextBlock { Text = "Settings", FontSize = 15, FontWeight = FontWeight.Bold, Margin = new Thickness(12, 0, 0, 12) });
        foreach (var (id, title) in Pages) _nav.Children.Add(NavButton(id, title));
        _nav.Children.Add(new Border { Height = 1, Background = B(Line), Margin = new Thickness(4, 10) });
        _nav.Children.Add(NavButton("help", "Help & about  ↗"));
        _content.Content = page switch
        {
            "clocks" => ClocksPage(),
            "ranges" => RangesPage(),
            "alarms" => AlarmsPage(),
            "news" => NewsPage(),
            _ => GeneralPage(),
        };
    }

    private Button NavButton(string id, string title)
    {
        var active = id == _page;
        var b = new Button
        {
            Content = title, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 9), CornerRadius = new CornerRadius(8), FontSize = 13,
            Background = active ? B(NavActive) : Brushes.Transparent, Foreground = B(active ? Ui.Text : Text2),
            FontWeight = active ? FontWeight.SemiBold : FontWeight.Normal,
        };
        b.Click += (_, _) => { if (id == "help") _host.ShowHelp(); else Navigate(id); };
        return b;
    }

    private static Control PageHeader(string title, Control? action = null)
    {
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        if (action is not null) { DockPanel.SetDock(action, Dock.Right); d.Children.Add(action); }
        d.Children.Add(T(title, 18, FontWeight.Bold));
        return d;
    }

    private static Border Section(params Control[] children) => Card(Col(10, children));

    // ---------------- General ----------------

    private Control GeneralPage()
    {
        var g = _s.General;
        var p = Col(12, PageHeader("General"));
        var autostart = SettingRow(AutoStart.Label, AutoStart.IsSupported ? "Runs when you sign in. No admin rights needed." : "Not available on this system.",
            Switch(g.StartWithWindows, v => g.StartWithWindows = v));
        autostart.IsEnabled = AutoStart.IsSupported;
        p.Children.Add(Section(
            autostart,
            SettingRow(OperatingSystem.IsMacOS() ? "When started at login, open as" : "When started with Windows, open as", null,
                Combo([(StartMode.Normal, "Main window"), (StartMode.Mini, "Mini mode"), (StartMode.Tray, "Tray only")], g.StartMode, v => g.StartMode = v)),
            SettingRow("Closing the window keeps the app in the tray", "Alarms keep working. Exit from the tray menu.", Switch(g.CloseToTray, v => g.CloseToTray = v)),
            SettingRow("Keep the main window on top", null, Switch(g.MainAlwaysOnTop, v => g.MainAlwaysOnTop = v)),
            SettingRow("Theme", OperatingSystem.IsMacOS() ? "\"Match system\" follows Light or Dark in System Settings → Appearance." : "\"Match system\" follows Light or Dark in Windows Settings → Personalization → Colors.",
                Combo([(AppTheme.Dark, "Dark"), (AppTheme.Light, "Light"), (AppTheme.System, "Match system")], g.Theme, v => g.Theme = v)),
            SettingRow("Show seconds", null, Switch(g.ShowSeconds, v => g.ShowSeconds = v)),
            SettingRow("Check for new versions", "Every 6 hours the app reads the version number from aysatrade.ir and shows a bar when a newer version exists. It never downloads or installs anything.",
                Switch(g.CheckForUpdates, v => g.CheckForUpdates = v))));

        var dingVolume = new Slider { Minimum = 0, Maximum = 100, Value = g.SessionDingVolume, Width = 140, VerticalAlignment = VerticalAlignment.Center };
        dingVolume.ValueChanged += (_, _) => g.SessionDingVolume = (int)dingVolume.Value;
        var dingPreview = IconButton(Icons.Play, "Preview ding", () => _host.PlayDing(g.SessionDingVolume), 32);
        p.Children.Add(Section(
            SettingRow("Ding when a session or range starts or ends", "A short sound at each start and end of the session bars that are shown, and of each range whose Ding switch is on (Ranges page). Silent while the market is closed.",
                Switch(g.SessionDing, v => g.SessionDing = v)),
            SettingRow("Ding volume", null, Row(8, dingVolume, dingPreview)),
            SettingRow("Highlight the window during a key range", "The window frame takes the key range's colour while it is active, in the main window and mini mode.",
                Switch(g.HighlightKeyRange, v => g.HighlightKeyRange = v))));

        p.Children.Add(Section(
            T("Move settings to another PC", 14, FontWeight.SemiBold),
            new TextBlock { Text = "Export saves clocks, sessions, ranges, alarms and news filters to a file. Alarm sound files are referenced by path; copy them too.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap },
            Row(8, SecondaryButton("Export…", () => _ = Export()), SecondaryButton("Import…", () => _ = Import())),
            T($"Settings file: {_host.SettingsPath}", 11, color: Muted2)));

        p.Children.Add(Section(
            T("Log file", 14, FontWeight.SemiBold),
            new TextBlock { Text = "The app writes start-up, news feed, alarm, sound and error events to a log file. If something goes wrong, send this file with your report.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap },
            Row(8, SecondaryButton("Open log folder", () => _ = OpenFolder(Aysa.SessionTracker.Core.Diagnostics.Log.Folder))),
            T(Aysa.SessionTracker.Core.Diagnostics.Log.FilePath ?? "Logging is not active", 11, color: Muted2)));

        var reset = SecondaryButton("Reset to default settings", () => _ = ResetToDefaults());
        reset.Foreground = B(Warn);
        reset.BorderBrush = B(WarnBorder);
        p.Children.Add(Section(
            T("Reset to default settings", 14, FontWeight.SemiBold),
            new TextBlock { Text = "Puts back the default clocks, session hours, key ranges and killzones, alarms, news filters and options. Nothing changes until you press Save; Cancel keeps your current settings.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap },
            reset));
        return p;
    }

    private async Task OpenFolder(string? folder)
    {
        if (folder is null || !Directory.Exists(folder)) { _status.Text = "Folder not found."; return; }
        if (!await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder))) _status.Text = folder;
    }

    private async Task ResetToDefaults()
    {
        var answer = await ConfirmDialog.Ask(this, "Reset to default settings?",
            "All clocks, sessions, ranges, alarms and news filters go back to their defaults. You can still press Cancel afterwards to keep your current settings.",
            ["Cancel", "Reset"], primary: 1);
        if (answer != 1) return;
        _s = Defaults.Create();
        _status.Text = "Default settings loaded. Press Save to apply them.";
        Navigate(_page);
    }

    private async Task Export()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export settings", SuggestedFileName = "aysa-settings.json", DefaultExtension = "json",
            FileTypeChoices = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        });
        if (file is null) return;
        await using var stream = await file.OpenWriteAsync();
        await using var w = new StreamWriter(stream);
        await w.WriteAsync(SettingsStore.Serialize(_s));
        _status.Text = "Settings exported.";
    }

    private async Task Import()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import settings", AllowMultiple = false, FileTypeFilter = [new FilePickerFileType("JSON") { Patterns = ["*.json"] }],
        });
        if (files.Count == 0) return;
        try
        {
            await using var stream = await files[0].OpenReadAsync();
            using var r = new StreamReader(stream);
            _s = SettingsStore.Deserialize(await r.ReadToEndAsync());
            _status.Text = "Settings imported. Save to apply.";
            Navigate(_page);
        }
        catch (Exception ex)
        {
            _status.Text = "Could not read that file: " + ex.Message;
        }
    }

    // ---------------- Clocks ----------------

    private Control ClocksPage()
    {
        var p = Col(12, PageHeader("Clocks", PrimaryButton("+ Add clock", () =>
        {
            _s.Clocks.Add(new ClockConfig { Label = "New clock", ZoneId = "Europe/Berlin" });
            Navigate("clocks");
        })));
        p.Children.Add(new TextBlock { Text = "The home clock is highlighted, sets the timeline's time zone and is the default for alarms.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap });
        var ffSessions = _s.Sessions.Where(x => x.Group == SessionGroup.ForexFactory).Select(x => ((string?)x.Id, x.Name)).Prepend((null, "None")).ToList();
        for (var i = 0; i < _s.Clocks.Count; i++)
        {
            var c = _s.Clocks[i];
            var idx = i;
            var home = new RadioButton { GroupName = "home", IsChecked = c.IsHome, Content = "Home", VerticalAlignment = VerticalAlignment.Bottom };
            home.IsCheckedChanged += (_, _) => { if (home.IsChecked == true) foreach (var x in _s.Clocks) x.IsHome = x == c; };
            var tools = Row(4,
                MoveButtons(_s.Clocks, idx, "clocks"),
                IconButton(Icons.Trash, "Remove", () =>
                {
                    if (_s.Clocks.Count <= 1) { _status.Text = "Keep at least one clock."; return; }
                    _s.Clocks.RemoveAt(idx);
                    if (!_s.Clocks.Any(x => x.IsHome)) _s.Clocks[0].IsHome = true;
                    Navigate("clocks");
                }, 32));
            tools.VerticalAlignment = VerticalAlignment.Bottom;
            p.Children.Add(Card(Wrap(
                Field("Name", Text(c.Label, v => c.Label = v, 150)),
                Field("Time zone", Zone(c.ZoneId, v => c.ZoneId = v, 190)),
                Field("OPEN/CLOSED pill", Combo(ffSessions, c.SessionId, v => c.SessionId = v, 140)),
                home, tools), new Thickness(16, 12)));
        }
        return p;
    }

    private void Move<T>(List<T> list, int i, int delta, string page)
    {
        var j = i + delta;
        if (j < 0 || j >= list.Count) return;
        (list[i], list[j]) = (list[j], list[i]);
        var offset = _scroll.Offset;
        Navigate(page);
        _scroll.Offset = offset; // stay where the user is working
    }

    /// <summary>Up / down arrows; the first row has no "up", the last no "down" (disabled, so the layout stays aligned).</summary>
    private Control MoveButtons<T>(List<T> list, int idx, string page)
    {
        var up = IconButton(Icons.Up, "Move up", () => Move(list, idx, -1, page), 32);
        var down = IconButton(Icons.Down, "Move down", () => Move(list, idx, 1, page), 32);
        // Dim (not the grey "disabled" style) at the ends of the list.
        if (idx == 0) { up.Opacity = 0.3; up.IsHitTestVisible = false; }
        if (idx == list.Count - 1) { down.Opacity = 0.3; down.IsHitTestVisible = false; }
        return Row(4, up, down);
    }

    private Control? _rangesAnchor;

    /// <summary>Scrolls so that the control is at the top of the view (after layout).</summary>
    private void ScrollTo(Control? c)
    {
        if (c is null) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (c.TranslatePoint(new Point(0, 0), _content) is { } pt)
                _scroll.Offset = new Vector(0, Math.Max(0, pt.Y - 8));
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }

    // ---------------- Sessions & ranges ----------------

    private Control RangesPage()
    {
        var g = _s.General;
        var p = Col(12, PageHeader("Sessions & ranges"));
        p.Children.Add(Section(
            T("Timeline", 14, FontWeight.SemiBold),
            SettingRow("Forex Factory sessions", "Sydney, Tokyo, London, New York", Switch(g.ShowForexFactorySessions, v => g.ShowForexFactorySessions = v)),
            SettingRow("My sessions", "Tokyo, London, NY-AM, NY-PM · trading day starts 18:00 New York", Switch(g.ShowMySessions, v => g.ShowMySessions = v)),
            SettingRow("Key ranges lane and gold band", null, Switch(g.ShowKeyRanges, v => g.ShowKeyRanges = v)),
            SettingRow("Killzones lane", null, Switch(g.ShowKillzones, v => g.ShowKillzones = v)),
            SettingRow("News lane", null, Switch(g.ShowNewsLane, v => g.ShowNewsLane = v))));

        p.Children.Add(PageHeader("Key ranges & killzones", PrimaryButton("+ Add range", () =>
        {
            _s.Ranges.Insert(0, new RangeConfig { Name = "New range", Start = new(8, 0), End = new(9, 0), Kind = RangeKind.KeyRange });
            _status.Text = "New range added at the top of the list.";
            Navigate("ranges");
            ScrollTo(_rangesAnchor);
        })));
        _rangesAnchor = p.Children[^1];
        p.Children.Add(new TextBlock { Text = "A key range draws the gold band and drives the first countdown. Weekdays are trading days (from 18:00 New York the evening before). Times outside market hours are shown grey.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap });
        for (var i = 0; i < _s.Ranges.Count; i++)
        {
            var r = _s.Ranges[i];
            var idx = i;
            var header = new DockPanel();
            var right = Row(8, Switch(r.Enabled, v => r.Enabled = v),
                MoveButtons(_s.Ranges, idx, "ranges"),
                IconButton(Icons.Trash, "Remove", () => { _s.Ranges.RemoveAt(idx); Navigate("ranges"); }, 32));
            DockPanel.SetDock(right, Dock.Right);
            header.Children.Add(right);
            header.Children.Add(Row(10, Swatch(Avalonia.Media.Color.Parse(r.Color), 12), T(r.Name, 14, FontWeight.SemiBold),
                T($"{r.Start:HH\\:mm}–{r.End:HH\\:mm} {ZoneName(r.ZoneId)}", 13, color: Muted)));
            p.Children.Add(Card(Col(10, header, Wrap(
                Field("Name", Text(r.Name, v => r.Name = v, 150)),
                Field("Type", Combo([(RangeKind.KeyRange, "Key range"), (RangeKind.Killzone, "Killzone")], r.Kind, v => r.Kind = v, 120)),
                Field("Start", Time(r.Start, v => r.Start = v)),
                Field("End", Time(r.End, v => r.End = v)),
                Field("Time zone", Zone(r.ZoneId, v => r.ZoneId = v, 160)),
                Field("Colour", ColorPicker(r.Color, v => r.Color = v)),
                Field("Ding", Switch(r.DingOn, v => r.Ding = v))),
                Field("Trading days", DaysPicker(r.Days, v => r.Days = v))), new Thickness(16, 12)));
        }

        p.Children.Add(PageHeader("Session hours"));
        p.Children.Add(new TextBlock { Text = "Each session is set in its own city's time so daylight-saving changes apply automatically. The defaults follow common Forex Factory market hours; check them against the site if you rely on exact edges.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap });
        foreach (var grp in new[] { SessionGroup.ForexFactory, SessionGroup.Mine })
        {
            var rows = Col(8, T(grp == SessionGroup.ForexFactory ? "Forex Factory" : "My sessions", 14, FontWeight.SemiBold));
            foreach (var x in _s.Sessions.Where(x => x.Group == grp))
                rows.Children.Add(Wrap(
                    Field("Name", Text(x.Name, v => x.Name = v, 120)),
                    Field("Start", Time(x.Start, v => x.Start = v)),
                    Field("End", Time(x.End, v => x.End = v)),
                    Field("Time zone", Zone(x.ZoneId, v => x.ZoneId = v, 160)),
                    Field("Colour", ColorPicker(x.Color, v => x.Color = v))));
            p.Children.Add(Card(rows, new Thickness(16, 12)));
        }
        p.Children.Add(SecondaryButton("Restore default session hours", () => { _s.Sessions = Defaults.DefaultSessions(); Navigate("ranges"); }));
        return p;
    }

    // ---------------- Alarms ----------------

    private Control AlarmsPage()
    {
        var p = Col(12, PageHeader("Alarms", PrimaryButton("+ Add alarm", () =>
        {
            _s.Alarms.Insert(0, new AlarmConfig { Name = "New alarm", ZoneId = _s.HomeClock.ZoneId, Time = new(9, 0) });
            _status.Text = "New alarm added at the top of the list.";
            Navigate("alarms");
            _scroll.Offset = default;
        })));
        if (_s.Alarms.Count == 0) p.Children.Add(T("No alarms yet.", 13, color: Muted));
        var targets = _s.Ranges.Select(r => (r.Id, $"{r.Name} · {(r.Kind == RangeKind.KeyRange ? "key range" : "killzone")}"))
            .Concat(_s.Sessions.Select(x => (x.Id, $"{x.Name} · {(x.Group == SessionGroup.ForexFactory ? "FF session" : "my session")}"))).ToList();
        var sched = new AlarmScheduler(new TradingClock(_s), _host.News.Events);

        for (var i = 0; i < _s.Alarms.Count; i++)
        {
            var a = _s.Alarms[i];
            var idx = i;
            var next = sched.Next(a, AppHost.Now);
            var nextText = next is null ? "not scheduled" : $"next {TimeZones.ToZone(next.AtUtc, _s.HomeClock.ZoneId):ddd d MMM HH:mm} {_s.HomeClock.Label}";
            var header = new DockPanel();
            var right = Row(8, Switch(a.Enabled, v => a.Enabled = v),
                MoveButtons(_s.Alarms, idx, "alarms"),
                IconButton(Icons.Trash, "Remove", () => { _s.Alarms.RemoveAt(idx); Navigate("alarms"); }, 32));
            DockPanel.SetDock(right, Dock.Right);
            header.Children.Add(right);
            header.Children.Add(Row(10, T(a.Name, 15, FontWeight.SemiBold), T(nextText, 12, color: Muted)));

            var triggerFields = new WrapPanel { ItemSpacing = 10, LineSpacing = 10 };
            void BuildTrigger()
            {
                triggerFields.Children.Clear();
                triggerFields.Children.Add(Field("Name", Text(a.Name, v => a.Name = v, 170)));
                triggerFields.Children.Add(Field("Trigger", Combo(
                    [(AlarmTrigger.FixedTime, "Fixed time"), (AlarmTrigger.Relative, "Range or session"), (AlarmTrigger.News, "Before news")],
                    a.Trigger, v => { a.Trigger = v; if (v == AlarmTrigger.Relative && a.TargetId is null) a.TargetId = targets.FirstOrDefault().Item1; BuildTrigger(); }, 160)));
                switch (a.Trigger)
                {
                    case AlarmTrigger.FixedTime:
                        triggerFields.Children.Add(Field("Time", Time(a.Time, v => a.Time = v)));
                        triggerFields.Children.Add(Field("Time zone", Zone(a.ZoneId, v => a.ZoneId = v, 160)));
                        break;
                    case AlarmTrigger.Relative:
                        var before = a.OffsetMinutes <= 0;
                        triggerFields.Children.Add(Field("Minutes", Number(Math.Abs(a.OffsetMinutes), 0, 720, v => a.OffsetMinutes = before ? -v : v, 100)));
                        triggerFields.Children.Add(Field("Before / after", Combo([(true, "before"), (false, "after")], before, v => { before = v; a.OffsetMinutes = v ? -Math.Abs(a.OffsetMinutes) : Math.Abs(a.OffsetMinutes); }, 100)));
                        triggerFields.Children.Add(Field("Edge", Combo([(Edge.Start, "start of"), (Edge.End, "end of")], a.Edge, v => a.Edge = v, 100)));
                        triggerFields.Children.Add(Field("Range or session", Combo(targets.Select(t => ((string?)t.Item1, t.Item2)), a.TargetId, v => a.TargetId = v, 230)));
                        break;
                    case AlarmTrigger.News:
                        triggerFields.Children.Add(Field("Minutes before", Number(a.NewsMinutesBefore, 0, 120, v => a.NewsMinutesBefore = v, 100)));
                        triggerFields.Children.Add(new TextBlock { Text = "Every event that matches Settings → News", FontSize = 12, Foreground = B(Muted), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 8) });
                        break;
                }
            }
            BuildTrigger();

            var soundBox = Text(a.SoundPath ?? "", v => a.SoundPath = string.IsNullOrWhiteSpace(v) ? null : v, 260, "Built-in chime");
            var warn = T("", 12, color: Warn);
            void CheckSound()
            {
                warn.Text = a.SoundPath is null || AudioPlayer.IsPlayable(a.SoundPath) ? "" : "File not found or not MP3/WAV · the built-in chime will play";
                warn.IsVisible = warn.Text.Length > 0;
            }
            soundBox.LostFocus += (_, _) => CheckSound();
            CheckSound();
            // Click plays; a click while this sound is still playing stops it. Ended sounds are detected via MCI, so every click works.
            var preview = IconButton(Icons.Play, "Preview sound · click again to stop", () =>
            {
                if (_host.PreviewPlayer.IsPlaying) { _host.PreviewPlayer.Stop(); return; }
                _host.PreviewPlayer.Play(a.SoundPath, a.Volume, loop: false);
            }, 32);
            var browse = SecondaryButton("Browse…", async () =>
            {
                var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    Title = "Alarm sound", AllowMultiple = false,
                    FileTypeFilter = [new FilePickerFileType("Sound (MP3, WAV)") { Patterns = ["*.mp3", "*.wav"] }],
                });
                if (files.Count > 0 && files[0].TryGetLocalPath() is { } path) { soundBox.Text = path; a.SoundPath = path; CheckSound(); }
            });
            browse.Height = 32;
            var volume = new Slider { Minimum = 0, Maximum = 100, Value = a.Volume, Width = 140, VerticalAlignment = VerticalAlignment.Center };
            volume.ValueChanged += (_, _) => a.Volume = (int)volume.Value;

            p.Children.Add(Card(Col(12, header, triggerFields,
                Field("Days", DaysPicker(a.Days, v => a.Days = v)),
                Field("Sound", Wrap(soundBox, browse, preview, Row(6, T("Volume", 12, color: Muted), volume))), warn), new Thickness(16, 12)));
        }
        p.Children.Add(new TextBlock { Text = "Fixed-time alarms use the weekday in their own time zone. Range, session and news alarms use the trading day. If the PC was asleep at alarm time you get a \"Missed\" notice instead of a late sound.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap });
        return p;
    }

    // ---------------- News ----------------

    private Control NewsPage()
    {
        var n = _s.News;
        var p = Col(12, PageHeader("News"));
        var currencies = Wrap(NewsFilter.KnownCurrencies.Select(cur => (Control)Chip(cur, n.Currencies.Contains(cur), on =>
        {
            if (on) { if (!n.Currencies.Contains(cur)) n.Currencies.Add(cur); }
            else n.Currencies.Remove(cur);
        })).ToArray());
        var impacts = Wrap(new[] { Impact.High, Impact.Medium, Impact.Low, Impact.Holiday }.Select(i => (Control)Chip(i.ToString(), n.Impacts.Contains(i), on =>
        {
            if (on) { if (!n.Impacts.Contains(i)) n.Impacts.Add(i); }
            else n.Impacts.Remove(i);
        }, ImpactColor(i))).ToArray());
        p.Children.Add(Section(
            SettingRow("Show news", "Economic calendar from Forex Factory (this week).", Switch(n.Enabled, v => n.Enabled = v)),
            Field("Currencies", currencies),
            Field("Impact", impacts)));

        // Backup source: MetaTrader 5
        var mt5Path = n.Mt5FilePath is { Length: > 0 } cp ? cp : NewsService.DefaultMt5Path();
        var mt5State = File.Exists(mt5Path)
            ? $"File found · written {TimeZones.ToZone(new DateTimeOffset(File.GetLastWriteTimeUtc(mt5Path), TimeSpan.Zero), _s.HomeClock.ZoneId):ddd d MMM HH:mm}"
            : "File not found yet: start the AysaCalendarExport service in MT5 (see README).";
        var pathBox = Text(n.Mt5FilePath ?? "", v => n.Mt5FilePath = string.IsNullOrWhiteSpace(v) ? null : v.Trim(), 420, NewsService.DefaultMt5Path());
        p.Children.Add(Section(
            T("Backup source: MetaTrader 5 calendar", 14, FontWeight.SemiBold),
            new TextBlock { Text = "The AysaCalendarExport service for MT5 (AysaCalendarExport.mq5 in the download; steps in README.txt) writes your broker's economic calendar to a file every 10 minutes. When Forex Factory cannot be reached, the app switches to that file by itself and back again when Forex Factory returns.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap },
            SettingRow("Use MetaTrader 5 when Forex Factory fails", null, Switch(n.Mt5Backup, v => n.Mt5Backup = v)),
            SettingRow("Use only MetaTrader 5", "Never contact Forex Factory. Use this if the feed is blocked or broken for a long time.", Switch(n.Mt5Only, v => n.Mt5Only = v)),
            Field("Calendar file (leave empty for MetaTrader's common Files folder)", pathBox),
            T(mt5State, 12, color: File.Exists(mt5Path) ? Text2 : Warn)));

        var svc = _host.News;
        var home = _s.HomeClock;
        var status = svc.Status switch
        {
            FeedStatus.Ok when svc.Source == NewsSource.MetaTrader5 => $"MetaTrader 5 calendar · file written {TimeZones.ToZone(svc.Mt5UpdatedUtc!.Value, home.ZoneId):ddd HH:mm} · {svc.Events.Count} events",
            FeedStatus.Offline when svc.Source == NewsSource.MetaTrader5 => $"Connection to Forex Factory lost · using MetaTrader 5 calendar (file written {TimeZones.ToZone(svc.Mt5UpdatedUtc!.Value, home.ZoneId):ddd HH:mm})",
            FeedStatus.Offline when _s.News.Mt5Only => "MetaTrader 5 calendar file missing or older than 26 hours",
            FeedStatus.Ok => $"Connected · updated {TimeZones.ToZone(svc.LastSuccessUtc!.Value, home.ZoneId):ddd HH:mm} · {svc.Events.Count} events this week",
            FeedStatus.Offline => "Connection to Forex Factory lost" + (svc.LastSuccessUtc is { } t ? $" · showing data from {TimeZones.ToZone(t, home.ZoneId):ddd HH:mm}" : ""),
            _ => svc.LastSuccessUtc is { } t2 ? $"Cached data from {TimeZones.ToZone(t2, home.ZoneId):ddd HH:mm}" : "Not loaded yet",
        };
        p.Children.Add(Section(
            T("Feed", 14, FontWeight.SemiBold),
            T(status, 13, color: svc.Status == FeedStatus.Offline ? Warn : Text2),
            new TextBlock { Text = "Refreshes every 2 hours and never more than once per 10 minutes. If Forex Factory is not reachable from your connection (for example without a VPN), the last saved events stay visible and news alarms keep using them.", FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap },
            SecondaryButton("Refresh now", async () => { await svc.RefreshAsync(force: true); Navigate("news"); })));
        return p;
    }

    private static ToggleButton Chip(string text, bool on, Action<bool> set, Avalonia.Media.Color? dot = null)
    {
        var content = dot is null ? (Control)T(text, 12, FontWeight.SemiBold) : Row(6, Dot(dot.Value, 8), T(text, 12, FontWeight.SemiBold));
        var b = new ToggleButton { Content = content, IsChecked = on, Height = 30, Padding = new Thickness(12, 0), CornerRadius = new CornerRadius(15), VerticalContentAlignment = VerticalAlignment.Center };
        b.IsCheckedChanged += (_, _) => set(b.IsChecked == true);
        return b;
    }
}
