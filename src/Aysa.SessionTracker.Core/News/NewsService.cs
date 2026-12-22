using Aysa.SessionTracker.Core.Diagnostics;

namespace Aysa.SessionTracker.Core.News;

public enum FeedStatus { NeverLoaded, Ok, Offline }

public enum NewsSource { ForexFactory, Biquote }

/// <summary>
/// Fetches the Forex Factory weekly calendar with a disk cache. At most one request per 10 minutes,
/// a scheduled refresh every 2 hours, and graceful fallback to the last good copy. When Forex Factory fails,
/// the biquote.io calendar is used as a backup (impact ratings taken from the last Forex Factory copy).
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
    /// <summary>Last good Forex Factory events: the reference for the backup's impact ratings.</summary>
    private IReadOnlyList<NewsEvent> _ffEvents = [];

    public NewsService(HttpClient http, string cachePath, TimeProvider time)
    {
        _http = http;
        _cachePath = cachePath;
        _time = time;
    }

    public IReadOnlyList<NewsEvent> Events { get; private set; } = [];
    /// <summary>Status of Forex Factory itself: Offline while the backup is in use too.</summary>
    public FeedStatus Status { get; private set; } = FeedStatus.NeverLoaded;
    public DateTimeOffset? LastSuccessUtc { get; private set; }
    public string? LastError { get; private set; }

    /// <summary>Where <see cref="Events"/> currently come from.</summary>
    public NewsSource Source { get; private set; } = NewsSource.ForexFactory;
    /// <summary>When the backup calendar was last loaded (null when not using it).</summary>
    public DateTimeOffset? BackupUpdatedUtc { get; private set; }

    public static string SourceName(NewsSource s) => s == NewsSource.Biquote ? "biquote.io" : "Forex Factory";

    /// <summary>Settings read on every refresh; set by the app.</summary>
    public Func<Model.NewsSettings>? Settings { get; set; }

    public event Action? Changed;

    public void LoadCache()
    {
        try
        {
            if (!File.Exists(_cachePath)) return;
            Events = _ffEvents = ForexFactoryFeed.Parse(File.ReadAllText(_cachePath));
            LastSuccessUtc = new DateTimeOffset(File.GetLastWriteTimeUtc(_cachePath), TimeSpan.Zero);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            Log.Warn("News cache could not be read", ex);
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
        if (!await _gate.WaitAsync(0, ct)) return false;
        try
        {
            _lastAttempt = now;
            try
            {
                var json = await GetAsync(ForexFactoryFeed.Url, ct);
                var events = ForexFactoryFeed.Parse(json);
                Events = _ffEvents = events;
                Source = NewsSource.ForexFactory;
                BackupUpdatedUtc = null;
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
                if (settings?.UseBackup ?? true) await TryBackupAsync(ct);
            }
        }
        finally
        {
            _gate.Release();
        }
        Changed?.Invoke();
        return true;
    }

    /// <summary>Loads the biquote.io calendar. On failure nothing changes (the last events stay).</summary>
    private async Task TryBackupAsync(CancellationToken ct)
    {
        try
        {
            var json = await GetAsync(BiquoteFeed.UrlFor(_time.GetUtcNow()), ct);
            var events = BiquoteFeed.Parse(json);
            if (events.Count == 0) { Log.Warn("Backup calendar returned no events"); return; }
            Events = BackupMerge.Apply(events, _ffEvents);
            Source = NewsSource.Biquote;
            BackupUpdatedUtc = _time.GetUtcNow();
            Log.Info($"Using backup calendar ({BiquoteFeed.Host}): {events.Count} events");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            Log.Warn($"Backup calendar failed ({ex.GetType().Name}): {ex.Message}");
        }
    }

    private async Task<string> GetAsync(string url, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("AysaSessionTracker/1.0");
        using var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync(ct);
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
