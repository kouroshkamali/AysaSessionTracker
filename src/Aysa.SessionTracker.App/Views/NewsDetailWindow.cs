using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

/// <summary>
/// Details of one or more news events (several when timeline dots share a time): time, countdown, forecast, previous,
/// actual when the source has it, and the built-in description from <see cref="NewsGlossary"/>.
/// </summary>
public sealed class NewsDetailWindow : Window
{
    private readonly AppHost _host;
    private readonly List<(TextBlock Text, NewsEvent Event)> _whenLines = [];
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };

    public NewsDetailWindow(AppHost host, IReadOnlyList<NewsEvent> events)
    {
        _host = host;
        Ui.StyleWindow(this, events.Count == 1 ? $"{events[0].Currency} {events[0].Title}" : "News details");
        Width = 460;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 760;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var list = Col(0);
        for (var i = 0; i < events.Count; i++)
        {
            var block = EventBlock(events[i]);
            block.Margin = new Thickness(0, i == 0 ? 0 : 14, 0, 14);
            list.Children.Add(new Border
            {
                Child = block,
                BorderBrush = B(Line),
                BorderThickness = new Thickness(0, 0, 0, i < events.Count - 1 ? 1 : 0),
            });
        }

        var home = host.Settings.HomeClock;
        // Backup in use: events the last Forex Factory copy lists carry its forecast/previous, the rest is biquote's.
        var source = host.News.Source == NewsSource.Biquote ? "biquote and the last Forex Factory copy" : "Forex Factory";
        var foot = new TextBlock
        {
            Text = $"Times in {home.Label} time. Numbers from {source}; descriptions are built into the app.",
            FontSize = 11, Foreground = B(Muted2), TextWrapping = TextWrapping.Wrap,
        };
        var close = SecondaryButton("Close", Close);
        close.HorizontalAlignment = HorizontalAlignment.Right;
        var bottom = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        DockPanel.SetDock(close, Dock.Right);
        bottom.Children.Add(close);
        foot.Margin = new Thickness(0, 0, 12, 0);
        foot.VerticalAlignment = VerticalAlignment.Center;
        bottom.Children.Add(foot);

        var body = new DockPanel();
        DockPanel.SetDock(bottom, Dock.Bottom);
        body.Children.Add(bottom);
        body.Children.Add(new ScrollViewer { Content = list, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 10, 0) });
        Content = new Border { Padding = new Thickness(22, 18, 12, 16), Child = body };

        UpdateWhen();
        _timer.Tick += (_, _) => UpdateWhen();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    private Control EventBlock(NewsEvent e)
    {
        var home = _host.Settings.HomeClock;
        var title = new TextBlock { FontSize = 16, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, Foreground = B(Text) };
        title.Inlines!.Add(new Avalonia.Controls.Documents.Run(e.Currency + " ") { Foreground = B(Muted) });
        title.Inlines.Add(new Avalonia.Controls.Documents.Run(e.Title));

        var impact = Row(6, Dot(ImpactColor(e.Impact), 9),
            T(e.Impact == Impact.Holiday ? "Holiday" : $"{e.Impact} impact", 12, color: Muted),
            T("·", 12, color: Muted2),
            T(NewsGlossary.Where(e) is var w && w.StartsWith("the ") ? char.ToUpperInvariant(w[4]) + w[5..] : w, 12, color: Muted));

        var local = TimeZones.ToZone(e.TimeUtc, home.ZoneId);
        var when = new TextBlock { FontSize = 13, Foreground = B(Text2), TextWrapping = TextWrapping.Wrap };
        _whenLines.Add((when, e));
        var date = Row(8, Num(local.ToString("ddd d MMM HH:mm", CultureInfo.InvariantCulture), 13), when);

        var col = Col(8, title, impact, date);

        if (e.Impact != Impact.Holiday)
        {
            // The Actual cell shows only when the source has the number (the Forex Factory feed never does).
            var cells = new List<(string Label, string? Value, string? Note)>();
            if (e.Actual is not null) cells.Add(("Actual", e.Actual, NewsGlossary.CompareText(e.Actual, e.Forecast)));
            cells.Add(("Forecast", e.Forecast, null));
            cells.Add(("Previous", e.Previous, e.Revised is { } r && r != e.Previous ? $"revised to {r}" : null));
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", cells.Select(_ => "*"))) };
            for (var i = 0; i < cells.Count; i++)
            {
                var (label, value, note) = cells[i];
                var cell = Col(2, T(label, 11, FontWeight.SemiBold, Muted2), Num(value ?? "—", 18, color: value is null ? Muted2 : Text));
                if (note is not null) cell.Children.Add(T(note, 11, color: Muted));
                Grid.SetColumn(cell, i);
                grid.Children.Add(cell);
            }
            var numbers = Card(grid, new Thickness(14, 10), bg: Lane);
            numbers.Margin = new Thickness(0, 4, 0, 0);
            col.Children.Add(numbers);
            if (e.Actual is null && e.TimeUtc <= AppHost.Now)
                col.Children.Add(Wrapped("The actual number is not in the app's news feed. See the Forex Factory website for it.", 11, Muted2));
        }

        var desc = NewsGlossary.Describe(e);
        col.Children.Add(Wrapped(desc ?? "No description for this event yet.", 13, desc is null ? Muted : Text2));
        if (NewsGlossary.MeasureNote(e.Title) is { } m) col.Children.Add(Wrapped(m, 12, Muted));

        if (e.SourceUrl is { } url)
        {
            var link = new Button { Content = T("Official source", 12, color: Link), Background = Brushes.Transparent, Padding = new Thickness(0), Cursor = new Cursor(StandardCursorType.Hand) };
            link.Click += (_, _) => _host.OpenUrl(url);
            ToolTip.SetTip(link, url);
            col.Children.Add(link);
        }
        return col;
    }

    private static TextBlock Wrapped(string text, double size, Color color) =>
        new() { Text = text, FontSize = size, Foreground = B(color), TextWrapping = TextWrapping.Wrap };

    private void UpdateWhen()
    {
        var now = AppHost.Now;
        foreach (var (t, e) in _whenLines)
        {
            var d = e.TimeUtc - now;
            t.Text = d > TimeSpan.Zero ? "· in " + Span(d) : "· released " + Span(-d) + " ago";
            t.Foreground = B(d > TimeSpan.Zero ? ImpactColor(e.Impact) : Muted);
        }
    }

    /// <summary>"2:05:10" under a day, "3 d 4 h" above.</summary>
    public static string Span(TimeSpan d) =>
        d.TotalDays >= 1 ? $"{(int)d.TotalDays} d {d.Hours} h" : $"{(int)d.TotalHours}:{d.Minutes:00}:{d.Seconds:00}";
}
