using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Aysa.SessionTracker.App.Services;
using Aysa.SessionTracker.Core;
using Aysa.SessionTracker.Core.Alarms;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

/// <summary>Top-most alarm popup. Rings up to 60 s. A missed alarm shows a notice without sound.</summary>
public sealed class AlarmWindow : Window
{
    private static int _open;
    private readonly AppHost _host;
    private readonly AlarmFire _fire;
    private IDisposable? _stopTimer;
    private readonly Border _box;

    /// <summary>Missed alarms: amber/orange, distinct from a ringing alarm (gold) and from errors (red).</summary>
    public static readonly Color MissedOrange = Color.Parse("#FF9F43");
    private static readonly Color MissedBg = Color.Parse("#241707");
    private static readonly Color MissedFlashBg = Color.Parse("#5C3510");

    public bool Missed { get; }
    public bool IsSounding { get; private set; }

    public AlarmWindow(AppHost host, AlarmFire fire, bool missed)
    {
        _host = host;
        _fire = fire;
        Missed = missed;
        Ui.StyleWindow(this, missed ? "Missed alarm" : fire.Alarm.Name);
        Topmost = true;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowDecorations = WindowDecorations.BorderOnly;

        var home = host.Settings.HomeClock;
        var at = TimeZones.ToZone(fire.AtUtc, home.ZoneId);
        var title = T(missed ? $"Missed: {fire.Alarm.Name}" : fire.Alarm.Name, 18, FontWeight.Bold, missed ? MissedOrange : null);
        var time = Num($"{at:HH:mm} {home.Label}", 28, color: missed ? MissedOrange : Gold);
        var detail = new TextBlock { Text = fire.Detail, FontSize = 13, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap, MaxWidth = 360 };

        var buttons = Row(8);
        if (missed)
        {
            buttons.Children.Add(PrimaryButton("OK", Close));
        }
        else
        {
            buttons.Children.Add(PrimaryButton("Stop", Close));
            buttons.Children.Add(SecondaryButton("Snooze 1 min", () => { host.Snooze(fire, TimeSpan.FromMinutes(1)); Close(); }));
            buttons.Children.Add(SecondaryButton("Snooze 5 min", () => { host.Snooze(fire, TimeSpan.FromMinutes(5)); Close(); }));
        }

        Content = _box = new Border
        {
            Padding = new Thickness(20, 18),
            BorderBrush = B(missed ? MissedOrange : Color.Parse("#5A4A12")),
            BorderThickness = new Thickness(missed ? 2 : 1),
            Background = B(missed ? MissedBg : Color.Parse("#17150C")),
            Child = Col(12, Row(12, LogoImage(40), Col(2, title, time)), detail, buttons),
        };

        // Place once the size is known (SizeToContent finishes after Opened), and again whenever it changes.
        Opened += (_, _) =>
        {
            Place();
            Dispatcher.UIThread.Post(() => { Place(); BringToFront(); }, DispatcherPriority.Loaded);
            if (Missed) { FlashThreeTimes(); TaskbarFlash.Start(this); }
        };
        SizeChanged += (_, _) => Place();
        // Esc / Enter = Stop (or OK for a missed alarm).
        KeyDown += (_, e) =>
        {
            if (e.Key is Avalonia.Input.Key.Escape or Avalonia.Input.Key.Enter) { e.Handled = true; Close(); }
        };
        Closed += (_, _) =>
        {
            if (Missed) TaskbarFlash.Stop(this);
            _open = Math.Max(0, _open - 1);
            _stopTimer?.Dispose();
            if (IsSounding) { host.Audio.Stop(); IsSounding = false; }
        };
        _open++;
    }

    /// <summary>Three short flashes of the background, then steady orange (no endless blinking while trading).</summary>
    private void FlashThreeTimes()
    {
        var step = 0;
        DispatcherTimer? t = null;
        t = new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Normal, (_, _) =>
        {
            step++;
            _box.Background = B(step % 2 == 1 ? MissedFlashBg : MissedBg);
            if (step >= 6) t!.Stop();
        });
        t.Start();
    }

    /// <summary>The shared alarm sound was stopped elsewhere (another popup, tray, main window).</summary>
    public void MarkSilent() => IsSounding = false;

    public void StartSound()
    {
        var a = _fire.Alarm;
        IsSounding = _host.Audio.Play(a.SoundPath, a.Volume, loop: true);
        _stopTimer = DispatcherTimer.RunOnce(() =>
        {
            if (IsSounding) { _host.Audio.Stop(); IsSounding = false; }
        }, TimeSpan.FromSeconds(60));
    }

    /// <summary>Above a pinned (always-on-top) main window that opened at the same moment, e.g. at start-up.</summary>
    private void BringToFront()
    {
        Topmost = false;
        Topmost = true;
        Activate();
    }

    /// <summary>
    /// Bottom-right of the app's monitor, always fully inside its working area. Uses that monitor's own scaling
    /// (the window may still be on another monitor with a different DPI when this runs).
    /// </summary>
    private void Place()
    {
        var screen = WindowPlacementHelper.ScreenOf(this, _host.Anchor);
        if (screen is null) return;
        var wa = screen.WorkingArea;
        var scale = screen.Scaling > 0 ? screen.Scaling : RenderScaling;
        var size = Bounds.Width > 1 ? Bounds.Size : DesiredSize;
        if (size.Width < 1) size = new Size(400, 180);
        var w = Math.Min((int)(size.Width * scale), wa.Width);
        var h = Math.Min((int)(size.Height * scale), wa.Height);
        var margin = (int)(16 * scale);
        var offset = (int)((_open - 1) * 24 * scale);
        var x = Math.Clamp(wa.Right - w - margin - offset, wa.X, Math.Max(wa.X, wa.Right - w));
        var y = Math.Clamp(wa.Bottom - h - margin - offset, wa.Y, Math.Max(wa.Y, wa.Bottom - h));
        var p = new PixelPoint(x, y);
        if (Position != p) Position = p;
    }
}
