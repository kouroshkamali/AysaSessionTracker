using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Aysa.SessionTracker.Core.Updates;
using static Aysa.SessionTracker.App.Ui;

namespace Aysa.SessionTracker.App.Views;

/// <summary>Help & about page (bundled text, works offline).</summary>
internal static class HelpPage
{
    public static Control Build(AppHost host) => Build(host, out _);

    /// <param name="checkUpdates">Runs the "Check for updates" button (used by the tray menu item).</param>
    public static Control Build(AppHost host, out Action checkUpdates)
    {
        var version = typeof(HelpPage).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

        // Check for updates: result shown in one line next to the button.
        var result = new TextBlock { FontSize = 12, Foreground = B(Muted), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        var openSite = LinkButton("Open website", () => host.OpenUrl(host.Updates.Available?.PageUrl ?? AppHost.WebsiteUrl));
        openSite.IsVisible = false;
        Button? checkBtn = null;
        async void Check()
        {
            checkBtn!.IsEnabled = false;
            openSite.IsVisible = false;
            result.Foreground = B(Muted);
            result.Text = "Checking…";
            var r = await host.CheckUpdatesNowAsync();
            checkBtn.IsEnabled = true;
            switch (r)
            {
                case UpdateCheckResult.UpToDate:
                    result.Foreground = B(Muted);
                    result.Text = $"You have the latest version ({version}).";
                    break;
                case UpdateCheckResult.Available:
                    result.Foreground = B(host.Updates.Available is { CurrentWithdrawn: true } ? Orange : Info);
                    result.Text = host.Updates.Available is { CurrentWithdrawn: true } w
                        ? $"Version {version} has a known problem. Please install {w.Display}."
                        : $"New version {host.Updates.Available?.Display} is available.";
                    openSite.IsVisible = true;
                    break;
                default:
                    result.Foreground = B(Warn);
                    result.Text = "Could not reach aysatrade.ir. Check your internet connection and try again.";
                    break;
            }
        }
        checkBtn = SecondaryButton("Check for updates", Check);
        checkUpdates = Check;
        var about = Card(new DockPanel
        {
            Children =
            {
                LogoImage(88),
                new StackPanel
                {
                    Margin = new Thickness(18, 0, 0, 0), Spacing = 4, VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        T("Aysa Session Tracker", 22, FontWeight.Bold),
                        new TextBlock { Text = "World clocks, forex sessions, key ranges, alarms and news in one window.", FontSize = 13, Foreground = B(Muted), TextWrapping = TextWrapping.Wrap },
                        T($"Version {version} · Calendar data: Forex Factory", 12, color: Muted2),
                        LinkButton(AppHost.WebsiteUrl, () => host.OpenWebsite()),
                        new WrapPanel { Margin = new Thickness(0, 6, 0, 0), Children = { checkBtn, new Border { Width = 10 }, result, openSite } },
                    },
                },
            },
        }, new Thickness(18, 16));

        var p = Col(12, about,
            Topic("Reading the main window",
                "**Clocks**: your home clock is highlighted. OPEN / CLOSED shows whether that city's forex session is trading.",
                "**Countdowns**: the first card follows your key range (ends in / starts in); the others show the next session open or close.",
                "**Timeline**: 24 hours in your home time zone. The red line is now; the gold band is your active key range."),
            Topic("Session bars",
                "**Forex Factory** sessions: Sydney, Tokyo, London, New York, each in its own city's time.",
                "**My sessions**: Tokyo, London, NY-AM, NY-PM in New York time; the trading day starts at 18:00 New York.",
                "Turn either bar on or off in Settings → Sessions & ranges.",
                "From Friday 17:00 to Sunday 17:00 New York the market is closed: sessions stay in place but turn **grey**."),
            Topic("Key ranges and killzones",
                "A **key range** is a time window you trade, e.g. 09:00–10:30 New York. It draws the gold band and drives the first countdown.",
                "**Killzones** (Asian, London, NY AM, London Close) are presets on their own lane. Edit, add or switch any of them off.",
                "Ranges are set in New York time by default, so US daylight-saving changes are applied for you.",
                "While a key range is active the window gets a **frame in the range's colour** and a badge with its end time (mini mode too). Turn it off in Settings → General."),
            Topic("Session and range ding",
                "A short **ding** plays when a session on a shown bar opens or closes, and at the start and end of each range whose **Ding** switch is on (Settings → Ranges; on for key ranges and off for killzones by default). Back-to-back ranges ding once. Hidden bars and the closed weekend stay silent.",
                "Switch it off or set its volume in Settings → General. It uses its own channel, so it never stops a ringing alarm."),
            Topic("Alarms",
                "Three triggers: a **fixed time**, **minutes before or after a range or session**, or **minutes before news** that matches your news filter.",
                "Pick the weekdays for each alarm and its own sound (MP3 or WAV). Press ▶ to preview; press it again while it plays to stop.",
                "When an alarm rings: **Stop** (or Esc), or **Snooze** 1 or 5 minutes. The sound can also be stopped from the **Stop alarm** button in the main or mini window and from the tray menu (**Stop alarm sound**). Alarms that came due while the app was closed or the PC was asleep show a silent \"Missed\" notice instead of a late sound."),
            Topic("News",
                "Events come from the Forex Factory calendar for the current week. Choose currencies and impact levels in Settings → News.",
                "**Backup: biquote.io.** When Forex Factory fails, the app loads the free biquote.io calendar by itself and switches back when Forex Factory returns. Events the last Forex Factory copy also lists keep Forex Factory's impact; other events on those days count as Low. Switch it off in Settings → News.",
                "If you see **Connection to Forex Factory lost**, the app keeps showing the last saved events. Check your internet or VPN; it reconnects by itself."),
            Topic("Mini mode, tray and start-up",
                "**Mini mode** is a slim always-on-top strip. Open it with the strip button at the top right; double-click it to return. Drag it anywhere.",
                "Closing the window keeps the app running in the tray. Right-click the tray icon for Show, Mini mode, Settings and Exit.",
                "Settings → General → **Start with Windows** (on Mac: **Start at login**), optionally straight to mini mode or the tray (menu bar on Mac).",
                "Settings → General → **Export / Import** copies all your settings to another PC.",
                "Settings → General → **Theme**: Dark, Light, or **Match system** (follows the light/dark setting of Windows or macOS)."),
            Topic("Time zones and daylight saving",
                "All times use your computer's time-zone data, so DST changes in the US, UK and Australia are handled automatically. A banner warns you 7 days before an offset between your clocks changes."),
            Topic("Settings lists",
                "New alarms and ranges are added at the **top** of their list. Use the ▲ ▼ buttons to change the order of clocks, ranges and alarms."),
            Topic("Problems?",
                "The app keeps a log file (start-up, news feed, alarms, sounds, errors). Settings → General → **Open log folder**, and send aysa.log with your report to **info@aysatrade.ir**.",
                "Downloads, new versions and the install guide: **aysatrade.ir/session-tracker** (also in the tray menu → Website).",
                "When a newer version is published, a blue bar at the top of the main window says so; **Open website** takes you to the download. Nothing is downloaded or installed by itself. Switch it off in Settings → General.",
                "If the version you run is withdrawn because of a known problem, the bar turns **orange** and names the version to install instead."),
            Topic("Keyboard",
                "**F1** opens this help window. **Esc** closes Help, or Settings (it asks first if you changed something)."));
        return p;
    }

    private static Button LinkButton(string text, Action click)
    {
        var b = new Button
        {
            Content = T(text, 12, color: Link), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Padding = new Thickness(0), Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ToolTip.SetTip(b, "Open in your browser");
        b.Click += (_, _) => click();
        return b;
    }

    private static Border Topic(string title, params string[] bullets)
    {
        var col = Col(6, T(title, 14, FontWeight.SemiBold));
        foreach (var b in bullets)
        {
            var tb = new TextBlock { FontSize = 13, Foreground = B(Text2), TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
            tb.Inlines!.Add(new Run("•  ") { Foreground = B(Muted2) });
            var parts = b.Split("**");
            for (var i = 0; i < parts.Length; i++)
            {
                var run = new Run(parts[i]);
                if (i % 2 == 1) { run.FontWeight = FontWeight.SemiBold; run.Foreground = B(Ui.Text); }
                tb.Inlines.Add(run);
            }
            col.Children.Add(tb);
        }
        return Card(col);
    }
}
