using System.Text.Json;
using Aysa.SessionTracker.Core.Diagnostics;

namespace Aysa.SessionTracker.Core.Updates;

public enum UpdateCheckResult { UpToDate, Available, Failed }

public sealed record UpdateInfo(Version Version, string Display, string? Released, string? PageUrl);

/// <summary>
/// Notify-only update check: reads version.json from the website (same file the site uses) and reports a newer version.
/// Never downloads or replaces anything. Failures (offline, site blocked, bad JSON) are logged and otherwise silent.
/// </summary>
public sealed class UpdateChecker
{
    public const string VersionUrl = "https://aysatrade.ir/downloads/session-tracker/version.json";
    public const string PageUrl = "https://aysatrade.ir/session-tracker";
    public static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    /// <summary>After a failure try again sooner (but not hammering the site).</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    private readonly HttpClient _http;
    private readonly Version _current;
    private readonly string _userAgent;
    private DateTimeOffset? _lastAttempt;
    private bool _lastFailed;

    public UpdateChecker(HttpClient http, Version current)
    {
        _http = http;
        _current = Normalize(current);
        _userAgent = $"AysaSessionTracker/{_current.ToString(3)}";
    }

    /// <summary>The newer version found by the last successful check; null when up to date or not checked.</summary>
    public UpdateInfo? Available { get; private set; }

    public event Action? Changed;

    public bool IsDue(DateTimeOffset now) =>
        _lastAttempt is not { } last || now - last >= (_lastFailed ? RetryInterval : Interval);

    /// <summary>This app's version (x.y.z).</summary>
    public string CurrentDisplay => _current.ToString(3);

    public async Task<UpdateCheckResult> CheckAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        _lastAttempt = now;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, VersionUrl);
            req.Headers.UserAgent.ParseAdd(_userAgent);
            using var resp = await _http.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();
            var info = Parse(await resp.Content.ReadAsStringAsync(ct));
            _lastFailed = false;
            var newer = info is not null && info.Version > _current ? info : null;
            if (newer?.Version != Available?.Version)
            {
                Available = newer;
                Log.Info(newer is null ? $"Update check: {_current.ToString(3)} is current" : $"Update available: {newer.Display}");
                Changed?.Invoke();
            }
            return newer is null ? UpdateCheckResult.UpToDate : UpdateCheckResult.Available;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _lastFailed = true;
            Log.Warn($"Update check failed ({ex.GetType().Name}): {ex.Message}");
            return UpdateCheckResult.Failed;
        }
    }

    /// <summary>Parses version.json. Returns null when the version field is missing or not a version number.</summary>
    public static UpdateInfo? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;
        string? Str(string name) => root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
        var text = Str("version")?.Trim();
        if (text is null || !Version.TryParse(text, out var v)) return null;
        var page = Str("changelogUrl") is { } c && c.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? c : PageUrl;
        return new UpdateInfo(Normalize(v), text, Str("released"), page);
    }

    /// <summary>1.3 and 1.3.0 compare equal; the 4th (revision) part is ignored.</summary>
    public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
