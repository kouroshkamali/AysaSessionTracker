using Avalonia;
using Avalonia.Controls;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.App;

/// <summary>Restores size and position, never off-screen (e.g. when the second monitor is gone).</summary>
public static class WindowPlacementHelper
{
    public static WindowPlacement Capture(Window w) => new()
    {
        X = w.Position.X, Y = w.Position.Y, Width = w.Width, Height = w.Height,
    };

    public static void Restore(Window w, WindowPlacement? p)
    {
        if (p is null || p.Width < 100 || p.Height < 40)
        {
            w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            return;
        }
        w.Width = p.Width;
        w.Height = p.Height;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Position = new PixelPoint((int)p.X, (int)p.Y);
        w.Opened += (_, _) => EnsureVisible(w);
    }

    public static void EnsureVisible(Window w)
    {
        var screens = w.Screens.All;
        if (screens.Count == 0) return;
        var pos = w.Position;
        var scale = w.RenderScaling;
        var rect = new PixelRect(pos, new PixelSize((int)(w.Width * scale), (int)(Math.Max(w.Height, 40) * scale)));
        // Visible if the title strip (top 40 px) intersects some screen's working area by at least 100 px.
        var titleStrip = new PixelRect(rect.X, rect.Y, rect.Width, (int)(40 * scale));
        var ok = screens.Any(s =>
        {
            var i = s.WorkingArea.Intersect(titleStrip);
            return i.Width >= 100 && i.Height >= 10;
        });
        if (ok) return;
        var primary = w.Screens.Primary ?? screens[0];
        var wa = primary.WorkingArea;
        var width = Math.Min(rect.Width, wa.Width);
        var height = Math.Min(rect.Height, wa.Height);
        w.Width = width / scale;
        w.Height = height / scale;
        w.Position = new PixelPoint(wa.X + (wa.Width - width) / 2, wa.Y + (wa.Height - height) / 2);
    }

    /// <summary>Reuses a saved size (not position) for Settings and Help.</summary>
    public static void RestoreSize(Window w, WindowPlacement? p)
    {
        if (p is null || p.Width < w.MinWidth || p.Height < w.MinHeight) return;
        w.Width = p.Width;
        w.Height = p.Height;
    }

    /// <summary>
    /// Centres a not-yet-shown window on the monitor of <paramref name="anchor"/> (the main or mini window).
    /// With no visible anchor, uses the monitor where the main window was last placed; else the primary monitor.
    /// The window is shrunk to fit that monitor's working area.
    /// </summary>
    public static void CenterOn(Window w, Window? anchor, WindowPlacement? lastMain)
    {
        var screens = (anchor ?? w).Screens;
        Avalonia.Platform.Screen? screen = null;
        if (anchor is not null) screen = screens.ScreenFromWindow(anchor);
        if (screen is null && lastMain is { Width: > 100 })
            screen = screens.ScreenFromPoint(new PixelPoint((int)lastMain.X + 40, (int)lastMain.Y + 20));
        screen ??= screens.Primary ?? screens.All.FirstOrDefault();
        if (screen is null) { w.WindowStartupLocation = WindowStartupLocation.CenterScreen; return; }

        var wa = screen.WorkingArea;
        var scale = screen.Scaling;
        var width = Math.Min(w.Width, wa.Width / scale - 24);
        var height = Math.Min(w.Height, wa.Height / scale - 24);
        w.Width = width;
        w.Height = height;
        int pw = (int)(width * scale), ph = (int)(height * scale);
        // Centre on the anchor when there is one (keeps Settings over the app), clamped into the working area.
        var cx = anchor is not null ? anchor.Position.X + (int)(anchor.Bounds.Width * anchor.RenderScaling / 2) : wa.X + wa.Width / 2;
        var cy = anchor is not null ? anchor.Position.Y + (int)(anchor.Bounds.Height * anchor.RenderScaling / 2) : wa.Y + wa.Height / 2;
        var x = Math.Clamp(cx - pw / 2, wa.X, Math.Max(wa.X, wa.Right - pw));
        var y = Math.Clamp(cy - ph / 2, wa.Y, Math.Max(wa.Y, wa.Bottom - ph));
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Position = new PixelPoint(x, y);
    }

    /// <summary>Monitor the app is on (main/mini window), for popups such as alarms.</summary>
    public static Avalonia.Platform.Screen? ScreenOf(Window w, Window? anchor) =>
        (anchor is not null ? anchor.Screens.ScreenFromWindow(anchor) : null) ?? w.Screens.Primary ?? w.Screens.All.FirstOrDefault();
}
