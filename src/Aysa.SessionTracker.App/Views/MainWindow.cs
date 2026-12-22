using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Aysa.SessionTracker.App.Controls;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Alarms;
using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

public sealed class MainWindow : Window
{
    private readonly AppHost _host;
    private readonly TextBlock _date = T("", 13, color: Muted);
    private readonly TextBlock _dateUnder = T("", 12, color: Muted);
    private readonly Border _dstBanner;
    private readonly TextBlock _dstText = T("", 13, FontWeight.SemiBold, Info);
    private readonly Border _feedBanner;
    private readonly UniformGrid _clocks = new() { Columns = 4 };
    private readonly UniformGrid _countdowns = new() { Columns = 3 };
    private readonly Grid _bottom = new() { ColumnDefinitions = new ColumnDefinitions("*,*"), RowDefinitions = new RowDefinitions("*") };
    private readonly TextBlock _timelineTitle = T("", 14, FontWeight.SemiBold);
    private readonly TimelineControl _timeline = new();
    private readonly StackPanel _alarmList = Col(0);
    private readonly StackPanel _newsList = Col(0);
    private readonly TextBlock _newsTitle = T("", 14, FontWeight.SemiBold);
    private readonly TextBlock _newsStatus = T("", 11, color: Muted2);
    private readonly StackPanel _legend;
    private readonly TextBlock _closedLegend = T("Closed", 12, color: Muted);
    private readonly Control _closedSwatch;
    private List<ClockCard> _clockCards = [];
    private readonly List<CountdownCard> _countdownCards = [];
    private bool _narrow;
    private Button _pin = null!;
    private readonly TextBlock _updateText = T("", 13, FontWeight.SemiBold, Info);
    private Border _updateBanner = null!;
    private Avalonia.Controls.Shapes.Path _updateIcon = null!;
    private Border _alarmBanner = null!;
    private readonly TextBlock _feedText = T("Connection to Forex Factory lost", 13, FontWeight.SemiBold, Warn);
    private readonly Border _frame = new() { BorderThickness = new Thickness(3), BorderBrush = Brushes.Transparent };
    private readonly Border _rangeBadge;
    private readonly TextBlock _rangeBadgeText = T("", 12, FontWeight.Bold, Ink);

    public MainWindow(AppHost host)
    {
        _host = host;
        Ui.StyleWindow(this, $"Aysa Session Tracker {AppHost.VersionText}");
        Width = 1080; Height = 880; MinWidth = 420; MinHeight = 360;
        Topmost = host.Settings.General.MainAlwaysOnTop;
        WindowPlacementHelper.Restore(this, host.Settings.General.MainPlacement);

        // Header
        var header = new DockPanel { Height = 44 };
        var buttons = Row(8,
            IconButton(Icons.Mini, "Mini mode", host.ShowMini),
            _pin = IconButton(Icons.Pin, "Pin on top", TogglePin),
            IconButton(Icons.Help, "Help (F1)", () => host.ShowSettings("help")),
            IconButton(Icons.Settings, "Settings", () => host.ShowSettings()));
        DockPanel.SetDock(buttons, Dock.Right);
        header.Children.Add(buttons);
        _dateUnder.IsVisible = false;
        _rangeBadge = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3), Child = _rangeBadgeText, IsVisible = false, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center };
        DockPanel.SetDock(_rangeBadge, Dock.Right);
        _rangeBadge.Margin = new Thickness(0, 0, 10, 0);
        header.Children.Add(_rangeBadge);
        header.Children.Add(Row(12, LogoImage(32), Col(0, T("Aysa Session Tracker", 17, FontWeight.Bold), _dateUnder), _date));

        _dstBanner = Banner(Icons.Clock, _dstText, InfoBg, InfoBorder, Info);
        _feedBanner = Banner(Icons.Warning, _feedText, WarnBg, WarnBorder, Warn);
        // New version available: text, "Open website" and a close button that hides it for this version.
        var openSite = new Button { Content = T("Open website", 12, FontWeight.SemiBold, Link), Background = Brushes.Transparent, Padding = new Thickness(6, 0), Cursor = new Cursor(StandardCursorType.Hand) };
        openSite.Click += (_, _) => host.OpenUrl(host.Updates.Available?.PageUrl ?? AppHost.WebsiteUrl);
        var closeUpdate = new Button { Content = T("✕", 12, color: Muted), Background = Brushes.Transparent, Padding = new Thickness(6, 0), Cursor = new Cursor(StandardCursorType.Hand) };
        ToolTip.SetTip(closeUpdate, "Hide until the next version");
        closeUpdate.Click += (_, _) => host.DismissUpdate();
        var updateRow = new DockPanel();
        DockPanel.SetDock(closeUpdate, Dock.Right);
        updateRow.Children.Add(closeUpdate);
        _updateIcon = Icon(Icons.Refresh, 16, Info);
        updateRow.Children.Add(Row(10, _updateIcon, _updateText, openSite));
        // Alarm sounding: a Stop button that always works, even if the alarm popup is hidden or off-screen.
        var stopRow = new DockPanel();
        var stopBtn = PrimaryButton("Stop alarm", host.StopAlarms);
        DockPanel.SetDock(stopBtn, Dock.Right);
        stopRow.Children.Add(stopBtn);
        stopRow.Children.Add(Row(10, Icon(Icons.Clock, 16, Gold), new TextBlock { Text = "Alarm ringing", FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = B(Gold), VerticalAlignment = VerticalAlignment.Center }));
        _alarmBanner = new Border
        {
            Background = B(AlarmBg), BorderBrush = B(ActiveBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 6), IsVisible = false, Child = stopRow,
        };

        _updateBanner = new Border
        {
            Background = B(InfoBg), BorderBrush = B(InfoBorder), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 6), IsVisible = false, Child = updateRow,
        };

        for (var i = 0; i < 3; i++)
        {
            var c = new CountdownCard();
            _countdownCards.Add(c);
            _countdowns.Children.Add(c.Root);
        }

        // Timeline card
        _closedSwatch = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = B(GreyFill), BorderBrush = B(ClosedBorder), BorderThickness = new Thickness(1) };
        _legend = Row(14,
            Row(6, new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Gold, 0.35), BorderBrush = B(Gold), BorderThickness = new Thickness(1) }, T("Key range", 12, color: Muted)),
            Row(6, new Border { Width = 2, Height = 12, Background = B(NowLine) }, T("Now", 12, color: Muted)),
            Row(6, _closedSwatch, _closedLegend),
            Row(6, Dot(NowLine, 8), T("High", 12, color: Muted)),
            Row(6, Dot(ImpactColor(Impact.Medium), 8), T("Medium", 12, color: Muted)));
        var tlHeader = new DockPanel();
        DockPanel.SetDock(_legend, Dock.Right);
        tlHeader.Children.Add(_legend);
        tlHeader.Children.Add(_timelineTitle);
        var timelineCard = Card(Col(10, tlHeader, _timeline), new Thickness(16, 14, 16, 16));
        _timeline.NewsClicked += ev => host.ShowNewsDetails(ev);

        // Bottom panels
        var manage = new Button { Content = T("Manage", 12, color: Link), Background = Brushes.Transparent, Padding = new Thickness(4, 0), Cursor = new Cursor(StandardCursorType.Hand) };
        manage.Click += (_, _) => host.ShowSettings("alarms");
        var alarmsHeader = new DockPanel();
        DockPanel.SetDock(manage, Dock.Right);
        alarmsHeader.Children.Add(manage);
        alarmsHeader.Children.Add(T("Next alarms", 14, FontWeight.SemiBold));
        _bottom.Children.Add(Spaced(Card(ScrollingBody(alarmsHeader, _alarmList))));

        var refresh = IconButton(Icons.Refresh, "Refresh news", () => _ = host.News.RefreshAsync(force: true), 26);
        var newsHeader = new DockPanel();
        var right = Row(8, _newsStatus, refresh);
        DockPanel.SetDock(right, Dock.Right);
        newsHeader.Children.Add(right);
        newsHeader.Children.Add(_newsTitle);
        _bottom.Children.Add(Spaced(Card(ScrollingBody(newsHeader, _newsList))));

        // Fixed layout: only the alarm and news lists scroll, never the whole window.
        var root = new DockPanel { Margin = new Thickness(20, 16), LastChildFill = true };
        void Top(Control c, double bottom)
        {
            c.Margin = new Thickness(c.Margin.Left, c.Margin.Top, c.Margin.Right, bottom);
            DockPanel.SetDock(c, Dock.Top);
            root.Children.Add(c);
        }
        Top(header, 12);
        Top(_dstBanner, 12);
        Top(_alarmBanner, 12);
        Top(_updateBanner, 12);
        Top(_feedBanner, 12);
        _clocks.Margin = _countdowns.Margin = new Thickness(0, 0, -12, 0);
        Top(_clocks, 0);
        Top(_countdowns, 0);
        Top(timelineCard, 12);
        _bottom.Margin = new Thickness(0, 0, -12, -12);
        root.Children.Add(_bottom);
        root.Margin = new Thickness(17, 13); // 20/16 minus the 3-px frame
        _frame.Child = root;
        Content = _frame;

        RebuildClocks();
        host.Tick += Refresh;
        host.SettingsChanged += RebuildClocks;
        Closing += (_, e) =>
        {
            host.Settings.General.MainPlacement = WindowPlacementHelper.Capture(this);
            host.MainClosing(e);
        };
        Closed += (_, _) => { host.Tick -= Refresh; host.SettingsChanged -= RebuildClocks; };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F1) host.ShowSettings("help");
            else if (e.Key == Key.Escape && host.AlarmSounding) host.StopAlarms();
        };
        PropertyChanged += (_, e) =>
        {
            if (e.Property == BoundsProperty) Relayout();
            else if (e.Property == TopmostProperty) UpdatePin();
        };
        UpdatePin();
        Opened += (_, _) => { _alarmList.Children.Clear(); Relayout(force: true); Refresh(AppHost.Now); };
        _closedSwatch.IsVisible = _closedLegend.IsVisible = false;
    }

    /// <summary>Pin button shows its state: filled blue when the window stays on top.</summary>
    private void UpdatePin()
    {
        var on = Topmost;
        _pin.Background = B(on ? PinOnBg : ButtonBg);
        _pin.BorderBrush = B(on ? PinOnBorder : LineStrong);
        var icon = Icon(Icons.Pin, 17, on ? Colors.White : Text2);
        if (on) icon.Fill = B(PinOnIcon);
        _pin.Content = icon;
        var tip = on ? "Pinned on top · click to unpin" : "Pin on top";
        ToolTip.SetTip(_pin, tip);
        Avalonia.Automation.AutomationProperties.SetName(_pin, tip);
    }

    private void TogglePin()
    {
        Topmost = !Topmost;
        _host.Settings.General.MainAlwaysOnTop = Topmost;
        _host.Save();
    }

    private static Border Banner(string icon, TextBlock text, Color bg, Color border, Color fg) => new()
    {
        Background = B(bg), BorderBrush = B(border), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
        Padding = new Thickness(14, 8), IsVisible = false,
        Child = Row(10, Icon(icon, 16, fg), text),
    };

    private void Relayout(bool force = false)
    {
        var w = Bounds.Width > 0 ? Bounds.Width : Width;
        var narrow = w < 900;
        var clocks = Math.Max(1, _clockCards.Count);
        _clocks.Columns = narrow ? Math.Min(2, clocks) : Math.Min(4, clocks);
        if (narrow == _narrow && !force) return;
        _narrow = narrow;
        _date.IsVisible = !narrow;
        _dateUnder.IsVisible = narrow;
        _countdowns.Columns = narrow ? 1 : 3;
        if (_bottom.Children.Count == 2)
        {
            _bottom.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "*,*");
            _bottom.RowDefinitions = new RowDefinitions(narrow ? "Auto,*" : "*");
            Grid.SetColumn(_bottom.Children[1], narrow ? 0 : 1);
            Grid.SetRow(_bottom.Children[1], narrow ? 1 : 0);
        }
        _legend.IsVisible = !narrow;
    }

    private void RebuildClocks()
    {
        _clocks.Children.Clear();
        _clockCards = _host.Settings.Clocks.Select(c => new ClockCard(c)).ToList();
        foreach (var c in _clockCards) _clocks.Children.Add(c.Root);
        Relayout(force: true);
        Refresh(AppHost.Now);
    }

    private void Refresh(DateTimeOffset now)
    {
        if (!IsVisible) return;
        var s = _host.Settings;
        var clock = _host.Clock;
        var home = s.HomeClock;
        var homeNow = TimeZones.ToZone(now, home.ZoneId);
        _date.Text = _dateUnder.Text = $"{homeNow:ddd d MMM yyyy} · {PersianDate.Format(homeNow.DateTime)}";

        foreach (var c in _clockCards) c.Update(now, clock, s.General.ShowSeconds);

        var cds = clock.Countdowns(now);
        for (var i = 0; i < _countdownCards.Count; i++)
            _countdownCards[i].Update(i < cds.Count ? cds[i] : null);

        // Timeline
        _timelineTitle.Text = $"Sessions · {home.Label} time";
        var model = TimelineBuilder.Build(clock, now, _host.News.Events);
        _timeline.Update(model);
        var anyClosed = model.Lanes.Any(l => l.Segments.Any(x => !x.Active));
        _closedSwatch.IsVisible = _closedLegend.IsVisible = anyClosed;

        // Key range active: coloured window frame + badge in the header
        var range = s.General.HighlightKeyRange ? clock.ActiveKeyRange(now) : null;
        if (range is not null && range.Window is RangeConfig rc)
        {
            var color = Color.Parse(rc.Color);
            _frame.BorderBrush = B(color);
            _rangeBadge.Background = B(color);
            // Readable text on any range colour: dark on light colours, white on dark ones.
            var lum = 0.2126 * color.R + 0.7152 * color.G + 0.0722 * color.B;
            _rangeBadgeText.Foreground = B(lum > 140 ? Ink : Colors.White);
            _rangeBadgeText.Text = $"{rc.Name} · ends {TimeZones.ToZone(range.Span.End, home.ZoneId):HH:mm}";
            _rangeBadge.IsVisible = !_narrow; // no room next to the title in the narrow layout; the frame still shows
        }
        else
        {
            _frame.BorderBrush = Brushes.Transparent;
            _rangeBadge.IsVisible = false;
        }

        // Banners
        var upd = _host.Updates.Available;
        var bannersBefore = (_alarmBanner.IsVisible, _updateBanner.IsVisible, _feedBanner.IsVisible, _dstBanner.IsVisible);
        _alarmBanner.IsVisible = _host.AlarmSounding;
        _updateBanner.IsVisible = s.General.CheckForUpdates && upd is not null && upd.Display != s.General.DismissedUpdateVersion;
        if (upd is not null)
        {
            // Withdrawn version (known problem): orange warning, owner's choice 2026-12-19; a normal update stays blue.
            var w = upd.CurrentWithdrawn;
            _updateBanner.Background = B(w ? OrangeBg : InfoBg);
            _updateBanner.BorderBrush = B(w ? OrangeBorder : InfoBorder);
            _updateText.Foreground = B(w ? Orange : Info);
            _updateIcon.Stroke = B(w ? Orange : Info);
            _updateIcon.Data = Geometry.Parse(w ? Icons.Warning : Icons.Refresh);
        }
        if (upd is not null)
            _updateText.Text = upd.CurrentWithdrawn
                ? $"Version {_host.Updates.CurrentDisplay} has a known problem. Please install {upd.Display}"
                : $"New version {upd.Display} is available";
        _feedBanner.IsVisible = s.News.Enabled && _host.News.Status == FeedStatus.Offline;
        _feedText.Text = FeedProblemText(_host.News, s.News);
        var zones = s.Clocks.Select(c => (c.ZoneId, c.Label)).Append((TimeZones.NewYork, "New York"));
        var dst = DstWatcher.Upcoming(now, zones, TimeSpan.FromDays(7)).FirstOrDefault();
        _dstBanner.IsVisible = dst is not null;
        if (dst is not null)
        {
            var at = TimeZones.ToZone(dst.AtUtc, home.ZoneId);
            var diff = dst.NewOffset - dst.OldOffset;
            _dstText.Text = $"Daylight saving: {dst.Label} changes {TimeZones.FormatOffset(dst.OldOffset)} → {TimeZones.FormatOffset(dst.NewOffset)} on {at:ddd d MMM, HH:mm} {home.Label} time ({(diff > TimeSpan.Zero ? "+" : "−")}{diff.Duration().TotalHours:0.#} h)";
        }

        if (now.Second % 5 == 0 || _alarmList.Children.Count == 0) RefreshLists(now);
        if (bannersBefore != (_alarmBanner.IsVisible, _updateBanner.IsVisible, _feedBanner.IsVisible, _dstBanner.IsVisible))
            Dispatcher.UIThread.Post(RemeasureAll, DispatcherPriority.Background);
    }

    /// <summary>
    /// Avalonia layout quirk: when a banner appears or disappears in the same pass as a text change, the cards below
    /// are re-measured for the new height but not re-arranged, so a changed text (countdown values, "updated HH:mm")
    /// keeps its old, empty width and stays invisible. A full re-measure after the banner change fixes it.
    /// </summary>
    private void RemeasureAll()
    {
        foreach (var c in this.GetVisualDescendants().OfType<Layoutable>()) c.InvalidateMeasure();
    }

    private void RefreshLists(DateTimeOffset now)
    {
        var s = _host.Settings;
        var home = s.HomeClock;
        // Alarms
        _alarmList.Children.Clear();
        var upcoming = new AlarmScheduler(_host.Clock, _host.News.Events).Upcoming(now, 4);
        if (upcoming.Count == 0) _alarmList.Children.Add(T("No alarms set", 13, color: Muted));
        for (var i = 0; i < upcoming.Count; i++)
        {
            var f = upcoming[i];
            var local = TimeZones.ToZone(f.AtUtc, home.ZoneId);
            var today = TimeZones.ToZone(now, home.ZoneId).Date;
            var when = local.Date == today ? "Today" : local.Date == today.AddDays(1) ? "Tomorrow" : local.ToString("ddd");
            _alarmList.Children.Add(ListRow(Row(10, Num(local.ToString("HH:mm"), 13), T(f.Alarm.Name, 13)), T(when, 13, color: Muted), i < upcoming.Count - 1));
        }

        // News
        var ns = s.News;
        var source = NewsService.SourceName(_host.News.Source);
        _newsTitle.Text = $"{(ns.Currencies.Count is > 0 and <= 3 ? string.Join(", ", ns.Currencies) : "")} news · {source}".TrimStart();
        _newsStatus.Text = _host.News.Status switch
        {
            FeedStatus.Offline when _host.News.Source == NewsSource.Biquote && _host.News.BackupUpdatedUtc is { } bt => $"backup · updated {TimeZones.ToZone(bt, home.ZoneId):HH:mm}",
            FeedStatus.Offline when _host.News.LastSuccessUtc is { } t => $"offline · updated {TimeZones.ToZone(t, home.ZoneId):ddd HH:mm}",
            FeedStatus.Offline => "offline",
            FeedStatus.Ok when _host.News.LastSuccessUtc is { } t => $"updated {TimeZones.ToZone(t, home.ZoneId):HH:mm}",
            _ when _host.News.LastSuccessUtc is { } t => $"cached {TimeZones.ToZone(t, home.ZoneId):ddd HH:mm}",
            _ => "loading…",
        };
        _newsStatus.Foreground = B(_host.News.Status == FeedStatus.Offline ? NewsOffline : Muted2);
        _newsList.Children.Clear();
        if (!ns.Enabled) { _newsList.Children.Add(T("News is turned off in Settings", 13, color: Muted)); return; }
        var dayStart = TimeZones.FromLocal(DateOnly.FromDateTime(TimeZones.ToZone(now, home.ZoneId).DateTime), TimeOnly.MinValue, home.ZoneId);
        var items = NewsFilter.Apply(_host.News.Events, ns).Where(e => e.TimeUtc >= dayStart).ToList();
        if (!MarketHours.IsOpen(now) && !items.Any(e => e.TimeUtc < MarketHours.NextOpen(now)))
            _newsList.Children.Add(ListRow(T("No events while the market is closed", 13, color: Muted), null, items.Count > 0));
        if (items.Count == 0 && _host.News.Events.Count > 0)
            _newsList.Children.Add(T("No more events this week for this filter", 13, color: Muted));
        for (var i = 0; i < items.Count; i++)
        {
            var e = items[i];
            var local = TimeZones.ToZone(e.TimeUtc, home.ZoneId);
            var past = e.TimeUtc <= now;
            var sameDay = local.Date == TimeZones.ToZone(now, home.ZoneId).Date;
            var timeText = sameDay ? local.ToString("HH:mm") : local.ToString("ddd HH:mm");
            var title = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Foreground = B(past ? Muted2 : Text) };
            title.Inlines!.Add(new Avalonia.Controls.Documents.Run((ns.Currencies.Count > 1 ? e.Currency + " " : "") + e.Title));
            var until = e.TimeUtc - now;
            if (!past && until < TimeSpan.FromHours(24))
                title.Inlines.Add(new Avalonia.Controls.Documents.Run($" · in {(int)until.TotalHours}:{until.Minutes:00}") { Foreground = B(ImpactColor(e.Impact)) });
            if (past) title.Inlines.Add(new Avalonia.Controls.Documents.Run(" · released"));
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("80,16,*") };
            var tt = Num(timeText, 13, past ? FontWeight.Normal : FontWeight.Bold, past ? Muted2 : Text);
            var dot = Dot(ImpactColor(e.Impact), 9, past ? 0.5 : 1);
            Grid.SetColumn(dot, 1); Grid.SetColumn(title, 2);
            grid.Children.Add(tt); grid.Children.Add(dot); grid.Children.Add(title);
            ToolTip.SetTip(grid, $"{e.Currency} · {e.Impact} impact" + (e.Forecast is null ? "" : $" · forecast {e.Forecast}") + (e.Previous is null ? "" : $" · previous {e.Previous}") + " · click for details");
            var row = ListRow(grid, null, i < items.Count - 1);
            // Transparent background so the whole row, gaps included, takes the click.
            row.Background = Brushes.Transparent;
            row.Cursor = new Cursor(StandardCursorType.Hand);
            // On press, not release: the list is rebuilt every 5 s, and a release can land on the new row and be lost.
            row.PointerPressed += (_, a) => { if (a.GetCurrentPoint(row).Properties.IsLeftButtonPressed) { a.Handled = true; _host.ShowNewsDetails([e]); } };
            _newsList.Children.Add(row);
        }
    }

    private static Border Spaced(Border b) { b.Margin = new Thickness(0, 0, 12, 12); return b; }

    /// <summary>Header on top, list below that scrolls inside the card.</summary>
    /// <summary>Banner text. The Forex Factory wording is fixed; a suffix says when the backup calendar is in use.</summary>
    public static string FeedProblemText(NewsService svc, NewsSettings ns) =>
        svc.Source == NewsSource.Biquote ? $"Connection to Forex Factory lost · using backup calendar ({BiquoteFeed.Host})"
        : "Connection to Forex Factory lost";

    private static Control ScrollingBody(Control header, Control list)
    {
        var d = new DockPanel();
        header.Margin = new Thickness(0, 0, 0, 8);
        DockPanel.SetDock(header, Dock.Top);
        d.Children.Add(header);
        // Right padding keeps text clear of the overlay scrollbar.
        list.Margin = new Thickness(0, 0, 14, 0);
        d.Children.Add(new ScrollViewer { Content = list, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, MinHeight = 60 });
        return d;
    }

    private static Border ListRow(Control left, Control? right, bool divider)
    {
        var d = new DockPanel { Margin = new Thickness(0, 6) };
        if (right is not null) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); }
        d.Children.Add(left);
        return new Border { Child = d, BorderBrush = B(Line), BorderThickness = new Thickness(0, 0, 0, divider ? 1 : 0) };
    }

    // ---------- cards ----------

    private sealed class ClockCard
    {
        private readonly ClockConfig _c;
        public readonly Border Root;
        private readonly TextBlock _hm = Num("", 38);
        private readonly TextBlock _sec = Num("", 20, color: Muted);
        private readonly TextBlock _info = T("", 12, color: Muted);
        private readonly TextBlock _pill = T("", 11, FontWeight.SemiBold);

        public ClockCard(ClockConfig c)
        {
            _c = c;
            var top = new DockPanel();
            DockPanel.SetDock(_pill, Dock.Right);
            top.Children.Add(_pill);
            top.Children.Add(new TextBlock { Text = c.Label, FontSize = 14, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var time = new StackPanel { Orientation = Orientation.Horizontal };
            _sec.VerticalAlignment = VerticalAlignment.Bottom; _sec.Margin = new Thickness(0, 0, 0, 3);
            time.Children.Add(_hm); time.Children.Add(_sec);
            Root = Card(Col(6, top, time, _info), new Thickness(16, 14), c.IsHome ? PanelHomeBg : PanelBg, c.IsHome ? HomeBorder : Ui.Line);
            Root.Margin = new Thickness(0, 0, 12, 12);
        }

        public void Update(DateTimeOffset now, TradingClock clock, bool seconds)
        {
            if (!TimeZones.TryGet(_c.ZoneId, out _)) { _hm.Text = "--:--"; _info.Text = "Unknown time zone"; return; }
            var t = TimeZones.ToZone(now, _c.ZoneId);
            _hm.Text = t.ToString("HH:mm");
            _sec.Text = seconds ? t.ToString(":ss") : "";
            var abbr = TimeZones.Abbreviation(_c.ZoneId, now);
            _info.Text = $"{t:ddd d MMM} · {TimeZones.FormatOffset(t.Offset)}{(abbr.Length > 0 ? $" ({abbr})" : "")}";
            if (_c.IsHome) { _pill.Text = "LOCAL"; _pill.Foreground = B(Link); }
            else if (_c.SessionId is { } sid && clock.Settings.Sessions.FirstOrDefault(x => x.Id == sid) is { } ses)
            {
                var open = clock.IsSessionOpen(sid, now);
                _pill.Text = open ? "● OPEN" : "○ CLOSED";
                _pill.Foreground = B(open ? TextTint(ses.Color) : Muted2);
            }
            else _pill.Text = "";
        }
    }

    private sealed class CountdownCard
    {
        public readonly Border Root;
        private readonly TextBlock _title = T("", 12, FontWeight.SemiBold);
        private readonly TextBlock _caption = T("", 13, color: Text2);
        private readonly TextBlock _value = Num("", 26);

        public CountdownCard()
        {
            var d = new DockPanel();
            DockPanel.SetDock(_value, Dock.Right);
            d.Children.Add(_value);
            d.Children.Add(Col(2, _title, _caption));
            Root = Card(d, new Thickness(16, 12));
            Root.Margin = new Thickness(0, 0, 12, 12);
        }

        public void Update(TradingClock.Countdown? c)
        {
            Root.IsVisible = c is not null;
            if (c is null) return;
            _title.Text = c.Title;
            _caption.Text = c.Caption;
            _value.Text = Hms(c.Remaining);
            var color = TextTint(c.Color);
            _title.Foreground = B(c.Kind == TradingClock.CountdownKind.KeyRangeActive ? GoldLabel : color);
            var active = c.Kind == TradingClock.CountdownKind.KeyRangeActive;
            _value.Foreground = B(active ? Gold : Text);
            Root.Background = B(active ? ActiveBg : c.Kind == TradingClock.CountdownKind.MarketClosed ? ClosedBg : PanelBg);
            Root.BorderBrush = B(active ? ActiveBorder : c.Kind == TradingClock.CountdownKind.MarketClosed ? ClosedBorder : Ui.Line);
        }
    }
}
