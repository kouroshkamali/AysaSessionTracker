using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aysa.SessionTracker.App;

/// <summary>One colour set of the app. <see cref="Ui.Dark"/> is the original look from the mockups.</summary>
public sealed record Palette(
    bool IsLight,
    string Bg, string PanelBg, string PanelHomeBg, string Line, string LineStrong, string Lane,
    string Text, string Text2, string Muted, string Muted2, string Accent, string Link,
    string Gold, string GoldLabel, string NowLine,
    string Warn, string WarnBg, string WarnBorder, string Info, string InfoBg, string InfoBorder,
    string Orange, string OrangeBg, string OrangeBorder, string OrangeFlashBg,
    string ButtonBg, string AlarmBg, string ActiveBg, string ActiveBorder, string ClosedBg, string ClosedBorder, string HomeBorder,
    string PinOnBg, string PinOnBorder, string PinOnIcon, string SidebarBg, string NavActive, string NewsOffline,
    string TimelineLabel, string GreyFill, string ImpactMedium, string ImpactLow);

/// <summary>Colours, fonts and small UI builders shared by every window. Colours come from the active <see cref="Palette"/>;
/// windows read them when they are built, so a theme change rebuilds the open windows (AppHost.ApplyTheme).</summary>
public static class Ui
{
    public static readonly Palette Dark = new(false,
        "#0B0E13", "#131820", "#16202C", "#232B36", "#2A333F", "#1B212B",
        "#E6EDF3", "#C9D1D9", "#AAB4C0", "#8B949E", "#3E7BEF", "#8AB4F8",
        "#FFD95A", "#E8C547", "#FF6B6B",
        "#FFB4B4", "#2A1416", "#6B2A2E", "#8AB4F8", "#14202E", "#2E4A6B",
        "#FF9F43", "#241707", "#7A4A14", "#5C3510",
        "#171D26", "#17150C", "#1E1B10", "#5A4A12", "#161B22", "#3A4350", "#3B4A5E",
        "#24406A", "#3E6AA8", "#FFFFFF", "#10151C", "#1C2633", "#FF8A8A",
        "#A7B0BA", "#262C35", "#F5A524", "#E6D36B");

    public static readonly Palette Light = new(true,
        "#F3F5F8", "#FFFFFF", "#EDF4FD", "#D9DEE5", "#C5CDD7", "#E8ECF1",
        "#141A22", "#28313C", "#4A5561", "#636E7A", "#2F6FE4", "#1C5BC8",
        "#9C7200", "#8A6500", "#E03E44",
        "#B3261E", "#FDECEB", "#F0B6B2", "#1C5BC8", "#EAF2FD", "#B4CBEF",
        "#B85C00", "#FFF2E2", "#F0BE85", "#FFD9AD",
        "#FFFFFF", "#FFF9E8", "#FFF7DD", "#E0C25E", "#ECEFF3", "#C3CAD3", "#9DB8DE",
        "#D5E3FB", "#7FA3DE", "#1C5BC8", "#E9EDF2", "#DCE6F3", "#C62828",
        "#56616D", "#D8DDE4", "#D98300", "#A88F00");

    public static Palette P { get; private set; } = Dark;

    /// <summary>Switches the colour set. Only windows built afterwards use it.</summary>
    public static void SetPalette(Palette p) => P = p;

    private static Color C(string hex) => Color.Parse(hex);
    public static Color Bg => C(P.Bg);
    public static Color PanelBg => C(P.PanelBg);
    public static Color PanelHomeBg => C(P.PanelHomeBg);
    public static Color Line => C(P.Line);
    public static Color LineStrong => C(P.LineStrong);
    public static Color Lane => C(P.Lane);
    public static Color Text => C(P.Text);
    public static Color Text2 => C(P.Text2);
    public static Color Muted => C(P.Muted);
    public static Color Muted2 => C(P.Muted2);
    public static Color Accent => C(P.Accent);
    public static Color Link => C(P.Link);
    public static Color Gold => C(P.Gold);
    public static Color GoldLabel => C(P.GoldLabel);
    public static Color NowLine => C(P.NowLine);
    public static Color Warn => C(P.Warn);
    public static Color WarnBg => C(P.WarnBg);
    public static Color WarnBorder => C(P.WarnBorder);
    public static Color Info => C(P.Info);
    public static Color InfoBg => C(P.InfoBg);
    public static Color InfoBorder => C(P.InfoBorder);
    /// <summary>Orange warnings: missed alarm, withdrawn version.</summary>
    public static Color Orange => C(P.Orange);
    public static Color OrangeBg => C(P.OrangeBg);
    public static Color OrangeBorder => C(P.OrangeBorder);
    public static Color OrangeFlashBg => C(P.OrangeFlashBg);
    public static Color ButtonBg => C(P.ButtonBg);
    /// <summary>Background and border of an active key range (countdown cards, alarm popup).</summary>
    public static Color ActiveBg => C(P.ActiveBg);
    public static Color ActiveBorder => C(P.ActiveBorder);
    /// <summary>Background of the ringing-alarm bar and popup.</summary>
    public static Color AlarmBg => C(P.AlarmBg);
    public static Color ClosedBg => C(P.ClosedBg);
    public static Color ClosedBorder => C(P.ClosedBorder);
    public static Color HomeBorder => C(P.HomeBorder);
    public static Color PinOnBg => C(P.PinOnBg);
    public static Color PinOnBorder => C(P.PinOnBorder);
    public static Color PinOnIcon => C(P.PinOnIcon);
    public static Color SidebarBg => C(P.SidebarBg);
    public static Color NavActive => C(P.NavActive);
    public static Color NewsOffline => C(P.NewsOffline);
    public static Color TimelineLabel => C(P.TimelineLabel);
    /// <summary>Closed/greyed timeline segments (the model marks them with TimelineBuilder.GreyFill).</summary>
    public static Color GreyFill => C(P.GreyFill);
    /// <summary>Dark text on bright session/range colours, in both themes.</summary>
    public static readonly Color Ink = Color.Parse("#14110A");
    /// <summary>Labels on active timeline segments (the dark theme's background colour, in both themes).</summary>
    public static readonly Color SegmentInk = Color.Parse("#0B0E13");

    /// <summary>A session/range colour used as text: as is on dark, darkened on light so pale colours stay readable.</summary>
    public static Color TextTint(Color c) => !P.IsLight ? c
        : Color.FromRgb((byte)(c.R * 0.55), (byte)(c.G * 0.55), (byte)(c.B * 0.55));
    public static Color TextTint(string hex) => TextTint(Color.Parse(hex));

    public static IBrush B(Color c) => new SolidColorBrush(c);
    public static IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));

    public static readonly FontFamily Inter = new("fonts:Inter#Inter, $Default");
    /// <summary>Tabular digits so times do not jiggle.</summary>
    public static readonly FontFeatureCollection Tabular = new() { FontFeature.Parse("tnum") };

    private static Bitmap? _logo;
    public static Bitmap Logo => _logo ??= new Bitmap(AssetLoader.Open(new Uri("avares://AysaSessionTracker/Assets/aysa-logo.png")));
    public static WindowIcon WindowIcon => new(AssetLoader.Open(new Uri("avares://AysaSessionTracker/Assets/aysa.ico")));
    public static WindowIcon TrayIcon => new(AssetLoader.Open(new Uri("avares://AysaSessionTracker/Assets/aysa-tray.ico")));

    public static void Apply(Application app)
    {
        app.Resources["SystemAccentColor"] = Accent;
        app.RequestedThemeVariant = P.IsLight ? Avalonia.Styling.ThemeVariant.Light : Avalonia.Styling.ThemeVariant.Dark;
        app.Resources["ControlContentThemeFontSize"] = 13.0;
    }

    public static void StyleWindow(Window w, string title)
    {
        w.Title = title;
        w.Background = B(Bg);
        w.Foreground = B(Text);
        w.FontFamily = Inter;
        w.FontSize = 13;
        w.Icon = WindowIcon;
    }

    // ---------- builders ----------

    public static TextBlock T(string text, double size = 13, FontWeight weight = FontWeight.Normal, Color? color = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight,
        Foreground = B(color ?? Text),
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static TextBlock Num(string text, double size, FontWeight weight = FontWeight.Bold, Color? color = null)
    {
        var t = T(text, size, weight, color);
        t.FontFeatures = Tabular;
        return t;
    }

    public static Border Card(Control child, Thickness? padding = null, Color? bg = null, Color? border = null) => new()
    {
        Background = B(bg ?? PanelBg),
        BorderBrush = B(border ?? Line),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = padding ?? new Thickness(16, 14),
        Child = child,
    };

    private static Bitmap? _logoSmall;
    /// <summary>The owner's plain clock logo (no candles) for small sizes; sharper than the big logo scaled down.</summary>
    public static Bitmap LogoSmall => _logoSmall ??= new Bitmap(AssetLoader.Open(new Uri("avares://AysaSessionTracker/Assets/aysa-logo-small.png")));

    public static Image LogoImage(double size)
    {
        var img = new Image { Source = size <= 64 ? LogoSmall : Logo, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapInterpolationMode(img, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
        return img;
    }

    /// <summary>SVG-path icons (24×24 grid, stroke).</summary>
    public static class Icons
    {
        public const string Mini = "M5 9 H19 A2 2 0 0 1 21 11 V13 A2 2 0 0 1 19 15 H5 A2 2 0 0 1 3 13 V11 A2 2 0 0 1 5 9 Z";
        public const string Pin = "M12 17 V22 M9 3 H15 L14 9 L17 12 H7 L10 9 Z";
        public const string Help = "M12 3 A9 9 0 1 1 11.99 3 Z M9.5 9 A2.5 2.5 0 1 1 13 11.3 C12.4 11.6 12 12.2 12 12.9 V14 M12 17 V17.2";
        public const string Settings = "M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M15 12a3 3 0 1 1-6 0a3 3 0 1 1 6 0z"; // gear (Lucide, ISC)
        public const string Expand = "M15 3 H21 V9 M9 21 H3 V15 M21 3 L14 10 M3 21 L10 14";
        public const string Warning = "M12 9 V13 M12 17 V17.2 M10.3 3.9 L1.8 18 A2 2 0 0 0 3.5 21 H20.5 A2 2 0 0 0 22.2 18 L13.7 3.9 A2 2 0 0 0 10.3 3.9 Z";
        public const string Play = "M7 4 V20 L20 12 Z";
        public const string Plus = "M12 5 V19 M5 12 H19";
        public const string Trash = "M4 7 H20 M10 11 V17 M14 11 V17 M6 7 L7 20 H17 L18 7 M9 7 V4 H15 V7";
        public const string Up = "M6 15 L12 9 L18 15";
        public const string Down = "M6 9 L12 15 L18 9";
        public const string Close = "M6 6 L18 18 M18 6 L6 18";
        public const string Refresh = "M20 11 A8 8 0 1 0 18 17 M20 5 V11 H14";
        public const string Clock = "M12 3 A9 9 0 1 1 11.99 3 Z M12 7 V12 L15 14";
    }

    public static Avalonia.Controls.Shapes.Path Icon(string data, double size = 18, Color? color = null) => new()
    {
        Data = Geometry.Parse(data),
        Stroke = B(color ?? Text2),
        StrokeThickness = 2,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round,
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static Button IconButton(string icon, string tooltip, Action onClick, double size = 36)
    {
        var b = new Button
        {
            Width = size,
            Height = size,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            Background = B(ButtonBg),
            BorderBrush = B(LineStrong),
            BorderThickness = new Thickness(1),
            Content = Icon(icon, size * 0.48),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(b, tooltip);
        Avalonia.Automation.AutomationProperties.SetName(b, tooltip);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Button PrimaryButton(string text, Action onClick)
    {
        var b = new Button
        {
            Content = text, Height = 36, Padding = new Thickness(14, 0), CornerRadius = new CornerRadius(8),
            Background = B(Accent), Foreground = Brushes.White, FontWeight = FontWeight.SemiBold,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Button SecondaryButton(string text, Action onClick)
    {
        var b = new Button
        {
            Content = text, Height = 36, Padding = new Thickness(14, 0), CornerRadius = new CornerRadius(8),
            Background = B(ButtonBg), BorderBrush = B(LineStrong), BorderThickness = new Thickness(1),
            Foreground = B(Text), FontWeight = FontWeight.SemiBold, VerticalContentAlignment = VerticalAlignment.Center,
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    public static StackPanel Row(double spacing, params Control[] children)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = spacing, VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    public static StackPanel Col(double spacing, params Control[] children)
    {
        var p = new StackPanel { Orientation = Orientation.Vertical, Spacing = spacing };
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    public static Border Dot(Color c, double size = 9, double opacity = 1) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = B(c), Opacity = opacity,
        VerticalAlignment = VerticalAlignment.Center,
    };

    public static Rectangle Swatch(Color c, double size = 10) => new() { Width = size, Height = size, Fill = B(c), RadiusX = 2, RadiusY = 2 };

    public static Color ImpactColor(Aysa.SessionTracker.Core.Model.Impact i) => i switch
    {
        Aysa.SessionTracker.Core.Model.Impact.High => NowLine,
        Aysa.SessionTracker.Core.Model.Impact.Medium => C(P.ImpactMedium),
        Aysa.SessionTracker.Core.Model.Impact.Low => C(P.ImpactLow),
        _ => Muted2,
    };

    public static string Hms(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }
}
