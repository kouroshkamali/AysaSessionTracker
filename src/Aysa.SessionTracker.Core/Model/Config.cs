using System.Text.Json.Serialization;

namespace Aysa.SessionTracker.Core.Model;

public sealed class ClockConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "";
    /// <summary>IANA time-zone id, e.g. "America/New_York".</summary>
    public string ZoneId { get; set; } = "UTC";
    public bool IsHome { get; set; }
    /// <summary>Optional id of the Forex Factory session whose OPEN/CLOSED state the card shows.</summary>
    public string? SessionId { get; set; }
}

public enum SessionGroup { ForexFactory, Mine }

/// <summary>A daily window defined in local time of a zone. End &lt;= Start means it crosses midnight.</summary>
public interface IDailyWindow
{
    string Id { get; }
    string Name { get; }
    TimeOnly Start { get; }
    TimeOnly End { get; }
    string ZoneId { get; }
}

public sealed class SessionConfig : IDailyWindow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public SessionGroup Group { get; set; }
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string ZoneId { get; set; } = "UTC";
    public string Color { get; set; } = "#7FB2F7";
}

public enum RangeKind { KeyRange, Killzone }

public sealed class RangeConfig : IDailyWindow
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public RangeKind Kind { get; set; } = RangeKind.KeyRange;
    public TimeOnly Start { get; set; }
    public TimeOnly End { get; set; }
    public string ZoneId { get; set; } = TimeZones.NewYork;
    public string Color { get; set; } = "#FFD95A";
    public bool Enabled { get; set; } = true;
    /// <summary>
    /// Ding at the start and end of this range (with the general ding switch on). Null = default for the type:
    /// on for key ranges, off for killzones (owner's choice: killzones are frequent and would be noisy).
    /// </summary>
    public bool? Ding { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool DingOn => Ding ?? Kind != RangeKind.Killzone;
    /// <summary>Trading days (a trading day starts 18:00 New York the evening before).</summary>
    public Days Days { get; set; } = Days.Weekdays;
}

public enum AlarmTrigger { FixedTime, Relative, News }
public enum Edge { Start, End }

public sealed class AlarmConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Alarm";
    public bool Enabled { get; set; } = true;
    public AlarmTrigger Trigger { get; set; } = AlarmTrigger.FixedTime;

    // Fixed time
    public TimeOnly Time { get; set; } = new(9, 0);
    public string ZoneId { get; set; } = TimeZones.Tehran;

    // Relative to a range or a session
    public string? TargetId { get; set; }
    public Edge Edge { get; set; } = Edge.Start;
    /// <summary>Minutes relative to the edge; negative = before.</summary>
    public int OffsetMinutes { get; set; } = -5;

    // News: minutes before each event matching the news filter
    public int NewsMinutesBefore { get; set; } = 5;

    /// <summary>Fixed: weekday in the alarm's zone. Relative/News: trading day of the occurrence.</summary>
    public Days Days { get; set; } = Days.Weekdays;
    public string? SoundPath { get; set; }
    /// <summary>0–100.</summary>
    public int Volume { get; set; } = 80;
}

public enum Impact { Holiday, Low, Medium, High }

public sealed class NewsSettings
{
    public List<string> Currencies { get; set; } = ["USD"];
    public List<Impact> Impacts { get; set; } = [Impact.High, Impact.Medium];
    public bool Enabled { get; set; } = true;
    /// <summary>When Forex Factory fails, read the calendar file written by the AysaCalendarExport MT5 expert.</summary>
    public bool Mt5Backup { get; set; } = true;
    /// <summary>Skip Forex Factory and use only the MT5 file.</summary>
    public bool Mt5Only { get; set; }
    /// <summary>Custom path of the MT5 file; null = MetaTrader's common Files folder.</summary>
    public string? Mt5FilePath { get; set; }
}

public enum StartMode { Normal, Mini, Tray }

/// <summary>Colour theme. System follows the light/dark setting of Windows or macOS.</summary>
public enum AppTheme { Dark, Light, System }

public sealed class WindowPlacement
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}

public sealed class GeneralSettings
{
    public bool StartWithWindows { get; set; }
    public StartMode StartMode { get; set; } = StartMode.Normal;
    public bool CloseToTray { get; set; } = true;
    public bool MainAlwaysOnTop { get; set; }
    public bool ShowForexFactorySessions { get; set; } = true;
    public bool ShowMySessions { get; set; }
    public bool ShowKeyRanges { get; set; } = true;
    public bool ShowKillzones { get; set; } = true;
    public bool ShowNewsLane { get; set; } = true;
    public bool ShowSeconds { get; set; } = true;
    /// <summary>Short ding when a visible session opens or closes.</summary>
    public bool SessionDing { get; set; } = true;
    public int SessionDingVolume { get; set; } = 60;
    /// <summary>Colour the window frame while a key range is active.</summary>
    public bool HighlightKeyRange { get; set; } = true;
    /// <summary>Look for a newer version on aysatrade.ir (notify only, never downloads).</summary>
    public bool CheckForUpdates { get; set; } = true;
    /// <summary>Colour theme (1.3.4). Dark is the default, so existing users see no change.</summary>
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    /// <summary>The update banner was closed for this version; show again only for a newer one.</summary>
    public string? DismissedUpdateVersion { get; set; }
    public WindowPlacement? MainPlacement { get; set; }
    public WindowPlacement? MiniPlacement { get; set; }
    /// <summary>Only the size is reused; Settings and Help always open over the app's own monitor.</summary>
    public WindowPlacement? SettingsPlacement { get; set; }
    public WindowPlacement? HelpPlacement { get; set; }
}

public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public List<ClockConfig> Clocks { get; set; } = [];
    public List<SessionConfig> Sessions { get; set; } = [];
    public List<RangeConfig> Ranges { get; set; } = [];
    public List<AlarmConfig> Alarms { get; set; } = [];
    public NewsSettings News { get; set; } = new();
    public GeneralSettings General { get; set; } = new();
    /// <summary>Last instant the alarm scheduler checked; used to report alarms missed while the app was closed.</summary>
    public DateTimeOffset? LastAlarmCheckUtc { get; set; }

    [JsonIgnore]
    public ClockConfig HomeClock => Clocks.FirstOrDefault(c => c.IsHome) ?? Clocks.FirstOrDefault()
        ?? new ClockConfig { Label = "UTC", ZoneId = "UTC", IsHome = true };
}
