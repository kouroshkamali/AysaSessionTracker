using Microsoft.Win32;

namespace Aysa.SessionTracker.App.Services;

/// <summary>
/// Per-user start at sign-in, no admin rights. Windows: HKCU\...\Run. macOS: a LaunchAgent in ~/Library/LaunchAgents
/// that opens the .app bundle.
/// </summary>
public static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "AysaSessionTracker";
    public const string Flag = "--autostart";

    public static bool IsSupported => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    /// <summary>Wording for the setting: "Start with Windows" / "Start at login".</summary>
    public static string Label => OperatingSystem.IsMacOS() ? "Start at login" : "Start with Windows";

    public static void Apply(bool enabled)
    {
        if (OperatingSystem.IsMacOS()) { ApplyMac(enabled); return; }
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            var exe = Environment.ProcessPath;
            if (enabled && exe is not null) key.SetValue(Name, $"\"{exe}\" {Flag}");
            else key.DeleteValue(Name, throwOnMissingValue: false);
        }
        catch (Exception ex)
        {
            Aysa.SessionTracker.Core.Diagnostics.Log.Warn("Start with Windows could not be set", ex);
            // Policy may block the Run key; the setting simply has no effect.
        }
    }

    private const string MacLabel = "ir.aysatrade.sessiontracker";

    private static void ApplyMac(bool enabled)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents");
            var plist = Path.Combine(dir, MacLabel + ".plist");
            var bundle = MacBundlePath();
            if (!enabled || bundle is null)
            {
                if (File.Exists(plist)) File.Delete(plist);
                return;
            }
            Directory.CreateDirectory(dir);
            var esc = System.Security.SecurityElement.Escape(bundle);
            File.WriteAllText(plist, $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
                <plist version="1.0">
                <dict>
                  <key>Label</key><string>{MacLabel}</string>
                  <key>ProgramArguments</key>
                  <array><string>/usr/bin/open</string><string>-a</string><string>{esc}</string><string>--args</string><string>{Flag}</string></array>
                  <key>RunAtLoad</key><true/>
                </dict>
                </plist>
                """);
        }
        catch (Exception ex)
        {
            Aysa.SessionTracker.Core.Diagnostics.Log.Warn("Start at login could not be set", ex);
        }
    }

    /// <summary>The .app folder this process runs from (…/Aysa Session Tracker.app), or null outside a bundle.</summary>
    private static string? MacBundlePath()
    {
        var dir = Path.GetDirectoryName(Environment.ProcessPath ?? AppContext.BaseDirectory);
        for (var d = dir is null ? null : new DirectoryInfo(dir); d is not null; d = d.Parent)
            if (d.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase)) return d.FullName;
        return null;
    }
}
