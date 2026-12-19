using System.Runtime.InteropServices;
using System.Text;
using Avalonia.Platform;
using Aysa.SessionTracker.Core.Diagnostics;

namespace Aysa.SessionTracker.App.Services;

/// <summary>Plays MP3/WAV. Windows: MCI (mpegvideo device handles both, supports volume and repeat). macOS: the built-in
/// afplay tool (restarted for looping). Other OS: no-op.</summary>
public sealed class AudioPlayer : IDisposable
{
    private static int _counter; // shared: two players must never use the same MCI alias
    private string? _current;
    private string? _fallbackPath;

    public string FallbackPath => _fallbackPath ??= ExtractAsset("chime.wav");

    private static string? _dingPath;
    public static string DingPath => _dingPath ??= ExtractAsset("ding.wav");

    /// <summary>True while the last started sound is still playing (it ended by itself otherwise).</summary>
    public bool IsPlaying
    {
        get
        {
            if (OperatingSystem.IsMacOS()) return _mac is { HasExited: false };
            if (_current is null || !OperatingSystem.IsWindows()) return false;
            var sb = new StringBuilder(64);
            if (mciSendString($"status {_current} mode", sb, sb.Capacity, IntPtr.Zero) != 0) return false;
            return sb.ToString().Trim().Equals("playing", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static bool IsPlayable(string? path) =>
        !string.IsNullOrWhiteSpace(path) && File.Exists(path) &&
        (path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase));

    /// <summary>Plays a file (or the built-in chime when it is missing). Returns false when nothing could be played.</summary>
    public bool Play(string? path, int volume, bool loop)
    {
        Stop();
        var file = IsPlayable(path) ? path! : FallbackPath;
        if (OperatingSystem.IsMacOS()) return PlayMac(file, volume, loop);
        if (!OperatingSystem.IsWindows()) return false;
        var alias = $"aysa{Interlocked.Increment(ref _counter)}";
        if (Mci($"open \"{file}\" type mpegvideo alias {alias}") is var err and not 0)
        {
            Log.Warn($"Sound could not be opened (MCI error {err}): {file}; trying the built-in chime");
            if (file == FallbackPath || Mci($"open \"{FallbackPath}\" type mpegvideo alias {alias}") != 0) return false;
        }
        Mci($"setaudio {alias} volume to {Math.Clamp(volume, 0, 100) * 10}");
        if (Mci($"play {alias}{(loop ? " repeat" : "")}") is var perr and not 0)
        {
            Log.Warn($"Sound could not be played (MCI error {perr}): {file}");
            Mci($"close {alias}");
            return false;
        }
        _current = alias;
        return true;
    }

    public void Stop()
    {
        if (OperatingSystem.IsMacOS()) { StopMac(); return; }
        if (_current is null || !OperatingSystem.IsWindows()) { _current = null; return; }
        Mci($"stop {_current}");
        Mci($"close {_current}");
        _current = null;
    }

    public void Dispose() => Stop();

    // ---------- macOS ----------
    private System.Diagnostics.Process? _mac;
    private int _macGeneration;

    private bool PlayMac(string file, int volume, bool loop)
    {
        var generation = ++_macGeneration;
        // afplay -v: 1.0 = normal volume.
        var vol = (Math.Clamp(volume, 0, 100) / 100.0).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        bool Start()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("/usr/bin/afplay") { UseShellExecute = false, CreateNoWindow = true };
                psi.ArgumentList.Add("-v"); psi.ArgumentList.Add(vol); psi.ArgumentList.Add(file);
                var p = new System.Diagnostics.Process { StartInfo = psi, EnableRaisingEvents = true };
                p.Exited += (_, _) =>
                {
                    // Loop: start again unless stopped or replaced by another sound meanwhile.
                    if (loop && generation == _macGeneration && _mac == p && p.ExitCode == 0)
                        Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (generation == _macGeneration && _mac == p) Start(); });
                };
                if (!p.Start()) return false;
                _mac = p;
                return true;
            }
            catch (Exception ex)
            {
                Log.Warn($"Sound could not be played (afplay): {file}", ex);
                return false;
            }
        }
        return Start();
    }

    private void StopMac()
    {
        _macGeneration++;
        var p = _mac;
        _mac = null;
        try { if (p is { HasExited: false }) p.Kill(); } catch { /* already gone */ }
        p?.Dispose();
    }

    private static string ExtractAsset(string name)
    {
        var dir = Path.Combine(Path.GetTempPath(), "AysaSessionTracker");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        if (!File.Exists(path))
        {
            using var src = AssetLoader.Open(new Uri($"avares://AysaSessionTracker/Assets/Sounds/{name}"));
            using var dst = File.Create(path);
            src.CopyTo(dst);
        }
        return path;
    }

    private static int Mci(string command)
    {
        if (!OperatingSystem.IsWindows()) return -1;
        var sb = new StringBuilder(256);
        return mciSendString(command, sb, sb.Capacity, IntPtr.Zero);
    }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciSendStringW")]
    private static extern int mciSendString(string command, StringBuilder? buffer, int bufferSize, IntPtr callback);
}
