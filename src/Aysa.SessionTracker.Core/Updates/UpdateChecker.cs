using System.Text.Json;
using Aysa.SessionTracker.Core.Diagnostics;

namespace Aysa.SessionTracker.Core.Updates;

public enum UpdateCheckResult { UpToDate, Available, Failed }

/// <param name="CurrentWithdrawn">True when version.json lists this app's own version under "withdrawn": the banner then asks
/// the user to install <paramref name="Display"/>, even when that is an older version (rollback).</param>
public sealed record UpdateInfo(Version Version, string Display, string? Released, string? PageUrl, bool CurrentWithdrawn = false);

/// <summary>Release-control fields of version.json (all optional; older app versions ignore them).</summary>
/// <param name="Paused">"paused": true holds the update banner (the site and downloads stay as they are).</param>
/// <param name="NotifyAfter">"notifyAfter": ISO 8601 time; the banner appears only after it (time to check the live page first).</param>
/// <param name="Withdrawn">"withdrawn": versions with a known problem; apps running one of them are told to install "version".</param>
public sealed record ReleaseControl(bool Paused, DateTimeOffset? NotifyAfter, IReadOnlyList<string> Withdrawn)
{
    public static readonly ReleaseControl None = new(false, null, []);
}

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
            var json = await resp.Content.ReadAsStringAsync(ct);
            var newer = Decide(Parse(json), ParseControl(json), _current, now);
            _lastFailed = false;
            if (newer?.Version != Available?.Version || newer?.CurrentWithdrawn != Available?.CurrentWithdrawn)
            {
                Available = newer;
                Log.Info(newer is null ? $"Update check: no banner for {_current.ToString(3)}"
                    : newer.CurrentWithdrawn ? $"Version {_current.ToString(3)} was withdrawn; site offers {newer.Display}"
                    : $"Update available: {newer.Display}");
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

    /// <summary>
    /// What the banner should offer. A withdrawn current version always gets the banner (that is the rollback path for
    /// users who already installed a bad build). Otherwise "paused" and "notifyAfter" hold it, and only a newer version shows.
    /// </summary>
    public static UpdateInfo? Decide(UpdateInfo? info, ReleaseControl control, Version current, DateTimeOffset now)
    {
        if (info is null) return null;
        current = Normalize(current);
        if (info.Version != current && control.Withdrawn.Contains(current.ToString(3)))
            return info with { CurrentWithdrawn = true };
        if (control.Paused || (control.NotifyAfter is { } t && now < t)) return null;
        return info.Version > current ? info : null;
    }

    /// <summary>Reads "paused", "notifyAfter" and "withdrawn" from version.json; anything malformed counts as absent,
    /// except an unreadable "notifyAfter", which holds the banner (a typo must not release it early).</summary>
    public static ReleaseControl ParseControl(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return ReleaseControl.None;
        var paused = root.TryGetProperty("paused", out var p) && p.ValueKind == JsonValueKind.True;
        DateTimeOffset? after = null;
        if (root.TryGetProperty("notifyAfter", out var n))
            after = n.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(n.GetString(), System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? t : DateTimeOffset.MaxValue;
        var withdrawn = new List<string>();
        if (root.TryGetProperty("withdrawn", out var w) && w.ValueKind == JsonValueKind.Array)
            foreach (var e in w.EnumerateArray())
                if (e.ValueKind == JsonValueKind.String && Version.TryParse(e.GetString(), out var v))
                    withdrawn.Add(Normalize(v).ToString(3));
        return new ReleaseControl(paused, after, withdrawn);
    }

    /// <summary>1.3 and 1.3.0 compare equal; the 4th (revision) part is ignored.</summary>
    public static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));
}
