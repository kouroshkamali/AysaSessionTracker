using System.Text.Json;
using System.Text.Json.Serialization;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.Settings;

public sealed class SettingsStore
{
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public string Path { get; }

    public SettingsStore(string path) => Path = path;

    public static string DefaultFolder()
    {
        // Windows: %AppData%. macOS: ~/Library/Application Support (the Mac convention; .NET's ApplicationData is ~/.config there).
        var root = OperatingSystem.IsMacOS()
            ? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support")
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(root)) root = AppContext.BaseDirectory;
        return System.IO.Path.Combine(root, "AysaSessionTracker");
    }

    /// <summary>Loads settings; returns defaults when missing. A corrupt file is kept aside as .bad.</summary>
    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(Path)) return Defaults.Create();
            return Deserialize(File.ReadAllText(Path));
        }
        catch (Exception ex)
        {
            Diagnostics.Log.Error($"Settings file is corrupt; kept as {Path}.bad and loaded defaults", ex);
            try { File.Copy(Path, Path + ".bad", overwrite: true); } catch { /* ignore */ }
            return Defaults.Create();
        }
    }

    public void Save(AppSettings s)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        var tmp = Path + ".tmp";
        File.WriteAllText(tmp, Serialize(s));
        File.Move(tmp, Path, overwrite: true);
    }

    public static string Serialize(AppSettings s) => JsonSerializer.Serialize(s, Json);

    public static AppSettings Deserialize(string json)
    {
        var s = JsonSerializer.Deserialize<AppSettings>(json, Json) ?? Defaults.Create();
        return Migrate(s);
    }

    /// <summary>Repairs and upgrades settings from older schema versions.</summary>
    public static AppSettings Migrate(AppSettings s)
    {
        if (s.Clocks.Count == 0) s.Clocks = Defaults.Create().Clocks;
        if (!s.Clocks.Any(c => c.IsHome)) s.Clocks[0].IsHome = true;
        foreach (var extra in s.Clocks.Where(c => c.IsHome).Skip(1)) extra.IsHome = false;
        if (s.Sessions.Count == 0) s.Sessions = Defaults.DefaultSessions();
        s.News ??= new NewsSettings();
        s.General ??= new GeneralSettings();
        s.SchemaVersion = AppSettings.CurrentSchemaVersion;
        return s;
    }
}
