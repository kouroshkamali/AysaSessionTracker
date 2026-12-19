using Aysa.SessionTracker.Core.Diagnostics;

namespace Aysa.SessionTracker.Core.News;

public enum FeedStatus { NeverLoaded, Ok, Offline }

public enum NewsSource { ForexFactory, MetaTrader5 }

/// <summary>
/// Fetches the Forex Factory weekly calendar with a disk cache. At most one request per 10 minutes,
/// a scheduled refresh every 2 hours, and graceful fallback to the last good copy.
/// </summary>
public sealed class NewsService
{
    public static readonly TimeSpan MinInterval = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(2);
    /// <summary>After a failure retry sooner than the full refresh interval.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(15);

    private readonly HttpClient _http;
    private readonly string _cachePath;
    private readonly TimeProvider _time;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset? _lastAttempt;

    public NewsService(HttpClient http, string cachePath, TimeProvider time)
    {
        _http = http;
        _cachePath = cachePath;
        _time = time;
    }

    public IReadOnlyList<NewsEvent> Events { get; private set; } = [];
    public FeedStatus Status { get; private set; } = FeedStatus.NeverLoaded;
    public DateTimeOffset? LastSuccessUtc { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Where <see cref="Events"/> currently come from.</summary>
    public NewsSource Source { get; private set; } = NewsSource.ForexFactory;
    /// <summary>Write time of the MT5 file in use (null when not using it).</summary>
    public DateTimeOffset? Mt5UpdatedUtc { get; private set; }
    /// <summary>A file older than this is treated as missing (MT5 closed or the expert stopped).</summary>
    public static readonly TimeSpan Mt5MaxAge = TimeSpan.FromHours(26);

    public const string Mt5FileName = "AysaCalendar.json";

    /// <summary>Settings read on every refresh; set by the app.</summary>
    public Func<Model.NewsSettings>? Settings { get; set; }

    /// <summary>
    /// FILE_COMMON folder of every MT5 terminal + AysaCalendar.json. Windows: %AppData%\MetaQuotes\Terminal\Common\Files.
    /// macOS: MT5 runs under Wine (MetaQuotes' own Mac app, or CrossOver), so the folder is inside that Wine prefix.
    /// </summary>
    public static string DefaultMt5Path() => OperatingSystem.IsMacOS() ? MacMt5Path() : Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MetaQuotes", "Terminal", "Common", "Files", Mt5FileName);

    private static readonly string[] MacCommonTail = ["AppData", "Roaming", "MetaQuotes", "Terminal", "Common", "Files"];

    /// <summary>
    /// Wine prefixes searched on macOS: MetaQuotes' MT5 app (~/Library/Application Support/net.metaquotes.wine.metatrader5)
    /// and CrossOver bottles. Picks the newest existing AysaCalendar.json, else an existing Common\Files folder, else the
    /// MetaQuotes app's usual location.
    /// </summary>
    public static string MacMt5Path()
    {
        var support = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support");
        var prefixes = new List<string> { Path.Combine(support, "net.metaquotes.wine.metatrader5") };
        try
        {
            var bottles = Path.Combine(support, "CrossOver", "Bottles");
            if (Directory.Exists(bottles)) prefixes.AddRange(Directory.GetDirectories(bottles));
        }
        catch { /* not readable: skip */ }
        var folders = new List<string>();
        foreach (var prefix in prefixes)
        {
            try
            {
                var users = Path.Combine(prefix, "drive_c", "users");
                if (!Directory.Exists(users)) continue;
                foreach (var u in Directory.GetDirectories(users))
                {
                    var f = Path.Combine([u, .. MacCommonTail]);
                    if (Directory.Exists(f)) folders.Add(f);
                }
            }
            catch { /* skip */ }
        }
        var newest = folders.Select(f => Path.Combine(f, Mt5FileName)).Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        if (newest is not null) return newest;
        if (folders.Count > 0) return Path.Combine(folders[0], Mt5FileName);
        return Path.Combine([prefixes[0], "drive_c", "users", "user", .. MacCommonTail, Mt5FileName]);
    }

    public string Mt5Path => Settings?.Invoke().Mt5FilePath is { Length: > 0 } p ? p : DefaultMt5Path();

    public event Action? Changed;

    public void LoadCache()
    {
        try
        {
            if (!File.Exists(_cachePath)) return;
            Events = ForexFactoryFeed.Parse(File.ReadAllText(_cachePath));
            LastSuccessUtc = new DateTimeOffset(File.GetLastWriteTimeUtc(_cachePath), TimeSpan.Zero);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Log.Warn("News cache could not be read", ex);
        }
    }

    /// <summary>
    /// Loads the MT5 file if it exists, is fresh and parses. Returns false (and changes nothing) otherwise.
    /// Called after a Forex Factory failure, in MT5-only mode, and once a minute while the MT5 file is in use.
    /// </summary>
    public bool TryLoadMt5(bool onlyIfChanged = false)
    {
        var path = Mt5Path;
        try
        {
            if (!File.Exists(path)) { Log.Info($"MT5 calendar file not found: {path}"); return false; }
            var written = new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
            if (onlyIfChanged && Source == NewsSource.MetaTrader5 && Mt5UpdatedUtc == written) return true;
            if (_time.GetUtcNow() - written > Mt5MaxAge) { Log.Warn($"MT5 calendar file is stale ({written:u}); is MT5 running with AysaCalendarExport?"); return false; }
            var events = ForexFactoryFeed.Parse(File.ReadAllText(path));
            if (events.Count == 0) { Log.Warn("MT5 calendar file has no events"); return false; }
            Events = events;
            Source = NewsSource.MetaTrader5;
            Mt5UpdatedUtc = written;
            Log.Info($"Using MT5 calendar: {events.Count} events, written {written:u}");
            Changed?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn($"MT5 calendar file could not be read: {path}", ex);
            return false;
        }
    }

    public bool IsDue(DateTimeOffset now)
    {
        if (_lastAttempt is null) return true;
        var since = now - _lastAttempt.Value;
        if (since < MinInterval) return false;
        return Status == FeedStatus.Offline ? since >= RetryInterval : since >= RefreshInterval;
    }

    /// <summary>Fetches if due (or forced, still respecting the 10-minute minimum). Returns true when a request was made.</summary>
    public async Task<bool> RefreshAsync(bool force = false, CancellationToken ct = default)
    {
        var now = _time.GetUtcNow();
        if (_lastAttempt is { } last && now - last < MinInterval) return false;
        if (!force && !IsDue(now)) return false;
        var settings = Settings?.Invoke();
        if (settings is { Mt5Only: true })
        {
            _lastAttempt = now;
            var ok = TryLoadMt5();
            Status = ok ? FeedStatus.Ok : FeedStatus.Offline;
            LastError = ok ? null : "MetaTrader 5 calendar file missing or out of date";
            if (ok) LastSuccessUtc = Mt5UpdatedUtc;
            Changed?.Invoke();
            return true;
        }
        if (!await _gate.WaitAsync(0, ct)) return false;
        try
        {
            _lastAttempt = now;
            using var req = new HttpRequestMessage(HttpMethod.Get, ForexFactoryFeed.Url);
            req.Headers.UserAgent.ParseAdd("AysaSessionTracker/1.0");
            using var resp = await _http.SendAsync(req, ct);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct);
            var events = ForexFactoryFeed.Parse(json);
            Events = events;
            Source = NewsSource.ForexFactory;
            Mt5UpdatedUtc = null;
            Status = FeedStatus.Ok;
            LastSuccessUtc = _time.GetUtcNow();
            LastError = null;
            TryWriteCache(json);
            Log.Info($"News feed OK: {events.Count} events");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            Status = FeedStatus.Offline;
            LastError = ex.Message;
            Log.Warn($"News feed failed ({ex.GetType().Name}): {ex.Message}");
            if (settings is { Mt5Backup: true }) TryLoadMt5();
        }
        finally
        {
            _gate.Release();
        }
        Changed?.Invoke();
        return true;
    }

    private void TryWriteCache(string json)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_cachePath)!);
            var tmp = _cachePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, _cachePath, overwrite: true);
        }
        catch (Exception ex)
        {
            Log.Warn("News cache could not be written", ex); // cache is best effort
        }
    }
}
