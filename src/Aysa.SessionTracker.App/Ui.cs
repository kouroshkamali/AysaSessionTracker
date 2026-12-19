using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Aysa.SessionTracker.App;

/// <summary>Colours, fonts and small UI builders shared by every window (dark theme from the mockups).</summary>
public static class Ui
{
    public static readonly Color Bg = Color.Parse("#0B0E13");
    public static readonly Color PanelBg = Color.Parse("#131820");
    public static readonly Color PanelHomeBg = Color.Parse("#16202C");
    public static readonly Color Line = Color.Parse("#232B36");
    public static readonly Color LineStrong = Color.Parse("#2A333F");
    public static readonly Color Lane = Color.Parse("#1B212B");
    public static readonly Color Text = Color.Parse("#E6EDF3");
    public static readonly Color Text2 = Color.Parse("#C9D1D9");
    public static readonly Color Muted = Color.Parse("#AAB4C0");
    public static readonly Color Muted2 = Color.Parse("#8B949E");
    public static readonly Color Accent = Color.Parse("#3E7BEF");
    public static readonly Color Link = Color.Parse("#8AB4F8");
    public static readonly Color Gold = Color.Parse("#FFD95A");
    public static readonly Color GoldLabel = Color.Parse("#E8C547");
    public static readonly Color NowLine = Color.Parse("#FF6B6B");
    public static readonly Color Warn = Color.Parse("#FFB4B4");
    public static readonly Color WarnBg = Color.Parse("#2A1416");
    public static readonly Color WarnBorder = Color.Parse("#6B2A2E");
    public static readonly Color Info = Color.Parse("#8AB4F8");
    public static readonly Color InfoBg = Color.Parse("#14202E");
    public static readonly Color InfoBorder = Color.Parse("#2E4A6B");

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
            Background = B("#171D26"),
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
            Background = B("#171D26"), BorderBrush = B(LineStrong), BorderThickness = new Thickness(1),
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
        Aysa.SessionTracker.Core.Model.Impact.Medium => Color.Parse("#F5A524"),
        Aysa.SessionTracker.Core.Model.Impact.Low => Color.Parse("#E6D36B"),
        _ => Muted2,
    };

    public static string Hms(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }
}
