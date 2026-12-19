using Aysa.SessionTracker.Core;

namespace Aysa.SessionTracker.Core.Tests;

internal static class H
{
    /// <summary>Instant for a wall-clock time in a zone.</summary>
    public static DateTimeOffset At(string zone, int y, int mo, int d, int h, int mi = 0) =>
        TimeZones.FromLocal(new DateOnly(y, mo, d), new TimeOnly(h, mi), zone);

    public static DateTimeOffset Ny(int y, int mo, int d, int h, int mi = 0) => At(TimeZones.NewYork, y, mo, d, h, mi);
    public static DateTimeOffset Thr(int y, int mo, int d, int h, int mi = 0) => At(TimeZones.Tehran, y, mo, d, h, mi);
}
