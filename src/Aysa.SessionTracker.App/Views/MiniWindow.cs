using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Aysa.SessionTracker.App.Controls;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.News;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

/// <summary>64-px always-on-top strip.</summary>
public sealed class MiniWindow : Window
{
    private readonly AppHost _host;
    private readonly TextBlock _homeLabel = T("", 11, FontWeight.Bold, Link);
    private readonly TextBlock _homeTime = Num("", 24);
    private readonly StackPanel _others = Row(12);
    private readonly TimelineControl _timeline = new() { Compact = true, Height = 22, MinWidth = 120 };
    private readonly TextBlock _cdLabel = T("", 11, FontWeight.Bold, GoldLabel);
    private readonly TextBlock _cdValue = Num("", 17, color: Gold);
    private readonly Border _cdBox;
    private readonly TextBlock _news = Num("", 12, FontWeight.Normal, Text2);
    private readonly Border _newsDot = Dot(ImpactColor(Aysa.SessionTracker.Core.Model.Impact.Medium), 8);
    private readonly Border _feedDot;
    private readonly Border _frame;
    private readonly Button _stopAlarm;

    public MiniWindow(AppHost host)
    {
        _host = host;
        Ui.StyleWindow(this, "Aysa Session Tracker – mini");
        WindowDecorations = WindowDecorations.None;
        Topmost = true;
        ShowInTaskbar = false;
        CanResize = true;
        Height = 64; MinHeight = 64; MaxHeight = 64; Width = 1080; MinWidth = 520;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        WindowPlacementHelper.Restore(this, host.Settings.General.MiniPlacement);

        _cdBox = new Border
        {
            Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(8), Background = B("#1E1B10"), BorderBrush = B("#5A4A12"), BorderThickness = new Thickness(1),
            Child = Row(8, _cdLabel, _cdValue),
        };
        _feedDot = new Border { Child = Icon(Icons.Warning, 14, Warn), IsVisible = false };
        ToolTip.SetTip(_feedDot, "Connection to Forex Factory lost");
        var expand = IconButton(Icons.Expand, "Expand to full window", host.ShowMain);
        _stopAlarm = PrimaryButton("Stop alarm", host.StopAlarms);
        _stopAlarm.IsVisible = false;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*,Auto,Auto,Auto"), Margin = new Thickness(12, 0) };
        var logo = LogoImage(36);
        ToolTip.SetTip(logo, "Aysa Session Tracker · drag to move, double-click to expand");
        Control[] cells =
        [
            logo,
            Row(6, _homeLabel, _homeTime),
            _others,
            _timeline,
            _cdBox,
            Row(6, _feedDot, _newsDot, _news),
            Row(8, _stopAlarm, expand),
        ];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i].Margin = new Thickness(i == 0 ? 0 : 14, 0, 0, 0);
            cells[i].VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(cells[i], i);
            grid.Children.Add(cells[i]);
        }
        Content = _frame = new Border
        {
            Background = B(PanelBg), BorderBrush = B(LineStrong), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Child = grid,
        };

        PointerPressed += (_, e) =>
        {
            if (e.Source is Button || (e.Source as Visual)?.FindAncestorOfType<Button>() is not null) return;
            if (e.ClickCount == 2) { host.ShowMain(); return; }
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e);
        };
        host.Tick += Refresh;
        host.SettingsChanged += BuildOthers;
        Closing += (_, _) => host.Settings.General.MiniPlacement = WindowPlacementHelper.Capture(this);
        Closed += (_, _) => { host.Tick -= Refresh; host.SettingsChanged -= BuildOthers; };
        BuildOthers();
        Refresh(AppHost.Now);
    }

    private readonly List<(Aysa.SessionTracker.Core.Model.ClockConfig C, TextBlock T)> _otherClocks = [];

    private void BuildOthers()
    {
        _others.Children.Clear();
        _otherClocks.Clear();
        foreach (var c in _host.Settings.Clocks.Where(c => !c.IsHome).Take(4))
        {
            var t = Num("", 13, FontWeight.Normal, Text2);
            var color = c.SessionId is { } sid && _host.Settings.Sessions.FirstOrDefault(s => s.Id == sid) is { } s ? s.Color : "#8B949E";
            _others.Children.Add(Row(4, T(Short(c.Label), 13, FontWeight.SemiBold, Color.Parse(color)), t));
            _otherClocks.Add((c, t));
        }
    }

    private static string Short(string label)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        { ["New York"] = "NY", ["London"] = "LDN", ["Tokyo"] = "TKY", ["Tehran"] = "THR", ["Sydney"] = "SYD", ["Frankfurt"] = "FRA", ["Hong Kong"] = "HK", ["Singapore"] = "SGP", ["Dubai"] = "DXB" };
        if (map.TryGetValue(label, out var s)) return s;
        return label.Length <= 3 ? label.ToUpperInvariant() : label[..3].ToUpperInvariant();
    }

    private void Refresh(DateTimeOffset now)
    {
        var s = _host.Settings;
        var home = s.HomeClock;
        _stopAlarm.IsVisible = _host.AlarmSounding;
        _homeLabel.Text = Short(home.Label);
        _homeTime.Text = TimeZones.ToZone(now, home.ZoneId).ToString(s.General.ShowSeconds ? "HH:mm:ss" : "HH:mm");
        foreach (var (c, t) in _otherClocks) t.Text = TimeZones.ToZone(now, c.ZoneId).ToString("HH:mm");
        _timeline.Update(TimelineBuilder.Build(_host.Clock, now, _host.News.Events));

        var cd = _host.Clock.Countdowns(now, 1).FirstOrDefault();
        _cdBox.IsVisible = cd is not null;
        if (cd is not null)
        {
            _cdLabel.Text = cd.Kind switch
            {
                TradingClock.CountdownKind.KeyRangeActive => "KEY ENDS",
                TradingClock.CountdownKind.KeyRangeNext => "KEY STARTS",
                TradingClock.CountdownKind.MarketClosed => "OPENS IN",
                _ => cd.Title,
            };
            _cdValue.Text = Hms(cd.Remaining);
            var active = cd.Kind == TradingClock.CountdownKind.KeyRangeActive;
            _cdBox.Background = B(active ? Color.Parse("#1E1B10") : PanelBg);
            _cdBox.BorderBrush = B(active ? Color.Parse("#5A4A12") : LineStrong);
            _cdLabel.Foreground = B(active ? GoldLabel : Muted);
            _cdValue.Foreground = B(active ? Gold : Text);
        }

        // Key range active: frame in the range colour (2 px), otherwise the normal 1-px outline.
        var range = s.General.HighlightKeyRange ? _host.Clock.ActiveKeyRange(now) : null;
        if (range?.Window is Aysa.SessionTracker.Core.Model.RangeConfig rc)
        {
            _frame.BorderBrush = B(Color.Parse(rc.Color));
            _frame.BorderThickness = new Thickness(2);
        }
        else
        {
            _frame.BorderBrush = B(LineStrong);
            _frame.BorderThickness = new Thickness(1);
        }

        var next = NewsFilter.Apply(_host.News.Events, s.News).FirstOrDefault(e => e.TimeUtc > now);
        _newsDot.IsVisible = next is not null && s.News.Enabled;
        _news.Text = next is not null && s.News.Enabled ? TimeZones.ToZone(next.TimeUtc, home.ZoneId).ToString("HH:mm") : "";
        if (next is not null) { _newsDot.Background = B(ImpactColor(next.Impact)); ToolTip.SetTip(_news, $"{next.Currency} {next.Title}"); }
        _feedDot.IsVisible = s.News.Enabled && _host.News.Status == FeedStatus.Offline;
        ToolTip.SetTip(_feedDot, MainWindow.FeedProblemText(_host.News, s.News));
    }
}
