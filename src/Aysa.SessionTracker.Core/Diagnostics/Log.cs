using System.Text;

namespace Aysa.SessionTracker.Core.Diagnostics;

/// <summary>
/// Plain-text log at %AppData%\AysaSessionTracker\logs\aysa.log. Rolls over at 1 MB (keeps one old file, aysa.1.log).
/// Never throws: logging must not break the app. Before Init it writes nothing.
/// </summary>
public static class Log
{
    public const long MaxBytes = 1024 * 1024;
    private static readonly Lock Gate = new();
    private static string? _path;

    public static string? Folder => _path is null ? null : Path.GetDirectoryName(_path);
    public static string? FilePath => _path;

    public static void Init(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            _path = Path.Combine(folder, "aysa.log");
        }
        catch { _path = null; }
    }

    public static void Info(string message) => Write("INFO ", message, null);
    public static void Warn(string message, Exception? ex = null) => Write("WARN ", message, ex);
    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        var path = _path;
        if (path is null) return;
        var sb = new StringBuilder();
        sb.Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz")).Append(' ').Append(level).Append(' ').Append(message);
        if (ex is not null) sb.AppendLine().Append("      ").Append(ex.ToString().Replace("\n", "\n      "));
        sb.AppendLine();
        lock (Gate)
        {
            try
            {
                var fi = new FileInfo(path);
                if (fi.Exists && fi.Length > MaxBytes)
                    File.Move(path, Path.Combine(fi.DirectoryName!, "aysa.1.log"), overwrite: true);
                File.AppendAllText(path, sb.ToString());
            }
            catch { /* disk full or locked: drop the line */ }
        }
    }
}
