using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Model;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

/// <summary>Small field editors used by the settings pages. Each writes straight into the edited settings copy.</summary>
internal static class Editors
{
    public static readonly (string Id, string Name)[] Zones =
    [
        ("Asia/Tehran", "Tehran"), ("America/New_York", "New York"), ("Europe/London", "London"), ("Asia/Tokyo", "Tokyo"),
        ("Australia/Sydney", "Sydney"), ("Europe/Berlin", "Frankfurt / Berlin"), ("Europe/Paris", "Paris"), ("Europe/Zurich", "Zurich"),
        ("Europe/Istanbul", "Istanbul"), ("Europe/Moscow", "Moscow"), ("Asia/Dubai", "Dubai"), ("Asia/Riyadh", "Riyadh"),
        ("Asia/Karachi", "Karachi"), ("Asia/Kolkata", "Mumbai / Kolkata"), ("Asia/Shanghai", "Shanghai"), ("Asia/Hong_Kong", "Hong Kong"),
        ("Asia/Singapore", "Singapore"), ("Asia/Seoul", "Seoul"), ("Australia/Perth", "Perth"), ("Pacific/Auckland", "Wellington / Auckland"),
        ("America/Chicago", "Chicago"), ("America/Denver", "Denver"), ("America/Los_Angeles", "Los Angeles"), ("America/Toronto", "Toronto"),
        ("America/Sao_Paulo", "São Paulo"), ("Africa/Johannesburg", "Johannesburg"), ("UTC", "UTC"),
    ];

    public static readonly string[] Palette =
    [
        "#FFD95A", "#B79CFA", "#4FD1C5", "#7FB2F7", "#F5B041", "#F28DB2", "#56606E", "#8FD694", "#FF8A65", "#E6EDF3",
    ];

    public static TextBox Text(string value, Action<string> set, double width = 160, string? watermark = null)
    {
        var t = new TextBox { Text = value, Width = width, Height = 32, FontSize = 13, PlaceholderText = watermark, VerticalContentAlignment = VerticalAlignment.Center };
        t.TextChanged += (_, _) => set(t.Text ?? "");
        return t;
    }

    public static TextBox Time(TimeOnly value, Action<TimeOnly> set)
    {
        var t = new TextBox { Text = value.ToString("HH:mm"), Width = 70, Height = 32, FontSize = 13, FontFeatures = Tabular, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        ToolTip.SetTip(t, "24-hour time, HH:mm");
        t.TextChanged += (_, _) =>
        {
            var ok = TimeOnly.TryParseExact((t.Text ?? "").Trim(), ["HH:mm", "H:mm", "HHmm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var v);
            if (ok) t.ClearValue(TextBox.BorderBrushProperty); else t.BorderBrush = B(NowLine);
            if (ok) set(v);
        };
        return t;
    }

    public static NumericUpDown Number(int value, int min, int max, Action<int> set, double width = 110)
    {
        var n = new NumericUpDown { Value = value, Minimum = min, Maximum = max, Increment = 1, FormatString = "0", Width = width, Height = 32 };
        n.ValueChanged += (_, _) => { if (n.Value is { } v) set((int)v); };
        return n;
    }

    public static ComboBox Combo<T>(IEnumerable<(T Value, string Label)> items, T selected, Action<T> set, double width = 170)
    {
        var list = items.ToList();
        var c = new ComboBox { Width = width, Height = 32, FontSize = 13, ItemsSource = list.Select(i => i.Label).ToList() };
        var idx = list.FindIndex(i => EqualityComparer<T>.Default.Equals(i.Value, selected));
        c.SelectedIndex = Math.Max(0, idx);
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(list[c.SelectedIndex].Value); };
        return c;
    }

    public static ComboBox Zone(string zoneId, Action<string> set, double width = 170)
    {
        var items = Zones.Select(z => (z.Id, z.Name)).ToList();
        if (!items.Any(i => i.Id == zoneId)) items.Insert(0, (zoneId, zoneId));
        return Combo(items, zoneId, set, width);
    }

    public static ToggleSwitch Switch(bool value, Action<bool> set, string? on = null, string? off = null)
    {
        var s = new ToggleSwitch { IsChecked = value, OnContent = on ?? "", OffContent = off ?? "", MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        s.IsCheckedChanged += (_, _) => set(s.IsChecked == true);
        return s;
    }

    public static StackPanel DaysPicker(Days days, Action<Days> set)
    {
        var p = Row(4);
        var current = days;
        foreach (var d in DaysExtensions.MondayFirst)
        {
            var b = new ToggleButton
            {
                Content = d.ToString()[..3], Width = 40, Height = 30, Padding = new Thickness(0), FontSize = 12, FontWeight = FontWeight.SemiBold,
                IsChecked = days.Has(d), HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(6),
            };
            var day = d;
            b.IsCheckedChanged += (_, _) => { current = current.With(day, b.IsChecked == true); set(current); };
            p.Children.Add(b);
        }
        return p;
    }

    public static ComboBox ColorPicker(string color, Action<string> set)
    {
        var colors = Palette.Contains(color, StringComparer.OrdinalIgnoreCase) ? Palette : Palette.Prepend(color).ToArray();
        var c = new ComboBox
        {
            Width = 64, Height = 32,
            ItemsSource = colors.Select(x => new Border { Width = 22, Height = 14, CornerRadius = new CornerRadius(3), Background = B(x) }).ToList(),
            SelectedIndex = Array.FindIndex(colors, x => string.Equals(x, color, StringComparison.OrdinalIgnoreCase)),
        };
        c.SelectionChanged += (_, _) => { if (c.SelectedIndex >= 0) set(colors[c.SelectedIndex]); };
        return c;
    }

    public static Control Field(string label, Control editor)
    {
        var l = T(label, 12, color: Muted);
        return Col(4, l, editor);
    }

    public static Control SettingRow(string title, string? caption, Control editor)
    {
        var d = new DockPanel { Margin = new Thickness(0, 4) };
        DockPanel.SetDock(editor, Dock.Right);
        d.Children.Add(editor);
        var left = Col(2, T(title, 14, FontWeight.SemiBold));
        if (caption is not null) left.Children.Add(new TextBlock { Text = caption, FontSize = 12, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap });
        d.Children.Add(left);
        return d;
    }

    public static WrapPanel Wrap(params Control[] children)
    {
        var w = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 10, LineSpacing = 10 };
        foreach (var c in children) w.Children.Add(c);
        return w;
    }

    public static string ZoneName(string id) => Zones.FirstOrDefault(z => z.Id == id).Name ?? id;
}
