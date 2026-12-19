using System.Collections.Concurrent;

namespace Aysa.SessionTracker.Core;

/// <summary>Resolves IANA zone ids on every OS (Windows maps them through ICU).</summary>
public static class TimeZones
{
    public const string Tehran = "Asia/Tehran";
    public const string NewYork = "America/New_York";
    public const string London = "Europe/London";
    public const string Tokyo = "Asia/Tokyo";
    public const string Sydney = "Australia/Sydney";

    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Cache = new();

    public static TimeZoneInfo Get(string id) => Cache.GetOrAdd(id, Resolve);

    public static bool TryGet(string id, out TimeZoneInfo zone)
    {
        try { zone = Get(id); return true; }
        catch (Exception) { zone = TimeZoneInfo.Utc; return false; }
    }

    /// <summary>Call after the OS time-zone data or settings change.</summary>
    public static void Reset()
    {
        TimeZoneInfo.ClearCachedData();
        Cache.Clear();
    }

    private static TimeZoneInfo Resolve(string id)
    {
        if (id is "UTC" or "Etc/UTC") return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) when (TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out var win))
        {
            return TimeZoneInfo.FindSystemTimeZoneById(win);
        }
    }

    public static DateTimeOffset ToZone(DateTimeOffset utc, string zoneId) => TimeZoneInfo.ConvertTime(utc, Get(zoneId));

    /// <summary>
    /// Converts a local wall-clock time in a zone to an instant. A time skipped by a DST jump moves forward
    /// by the gap; an ambiguous time uses the earlier (daylight) instant.
    /// </summary>
    public static DateTimeOffset FromLocal(DateOnly date, TimeOnly time, string zoneId)
    {
        var zone = Get(zoneId);
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(local))
        {
            // Walk forward minute by minute until valid (gaps are at most a few hours).
            var probe = local;
            while (zone.IsInvalidTime(probe)) probe = probe.AddMinutes(1);
            local = probe;
        }
        TimeSpan offset;
        if (zone.IsAmbiguousTime(local))
            offset = zone.GetAmbiguousTimeOffsets(local).Max();
        else
            offset = zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }

    public static string FormatOffset(TimeSpan offset)
    {
        var sign = offset < TimeSpan.Zero ? "−" : "+";
        var abs = offset.Duration();
        return abs.Minutes == 0 ? $"UTC{sign}{abs.Hours}" : $"UTC{sign}{abs.Hours}:{abs.Minutes:00}";
    }

    /// <summary>Common short abbreviations; falls back to an empty string.</summary>
    public static string Abbreviation(string zoneId, DateTimeOffset utc)
    {
        var zone = Get(zoneId);
        var dst = zone.IsDaylightSavingTime(utc);
        return zoneId switch
        {
            NewYork => dst ? "EDT" : "EST",
            London => dst ? "BST" : "GMT",
            Tokyo => "JST",
            Sydney => dst ? "AEDT" : "AEST",
            "Europe/Berlin" or "Europe/Paris" or "Europe/Zurich" or "Europe/Frankfurt" => dst ? "CEST" : "CET",
            "America/Chicago" => dst ? "CDT" : "CST",
            "Asia/Hong_Kong" => "HKT",
            "Asia/Singapore" => "SGT",
            "Asia/Dubai" => "GST",
            "UTC" => "UTC",
            _ => "",
        };
    }
}
