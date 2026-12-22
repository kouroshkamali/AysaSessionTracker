using System.Globalization;
using System.Text.Json;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.News;

/// <summary>
/// Backup calendar: biquote.io's free, keyless economic calendar API (terms allow use in desktop apps).
/// Its impact ratings and forecasts differ from Forex Factory's, so <see cref="BackupMerge"/> takes those
/// from the last Forex Factory copy where it can.
/// </summary>
public static class BiquoteFeed
{
    public const string Host = "biquote.io";

    /// <summary>ISO country codes for <see cref="NewsFilter.KnownCurrencies"/> (EU = euro area).</summary>
    private static readonly Dictionary<string, string> Countries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["USD"] = "US", ["EUR"] = "EU", ["GBP"] = "GB", ["JPY"] = "JP", ["AUD"] = "AU",
        ["NZD"] = "NZ", ["CAD"] = "CA", ["CHF"] = "CH", ["CNY"] = "CN",
    };

    /// <summary>From yesterday to a week ahead (UTC dates), all known currencies.</summary>
    public static string UrlFor(DateTimeOffset nowUtc)
    {
        var from = nowUtc.UtcDateTime.Date.AddDays(-1);
        var to = nowUtc.UtcDateTime.Date.AddDays(8);
        var countries = string.Join(",", NewsFilter.KnownCurrencies.Select(c => Countries[c]));
        return $"https://{Host}/api/calendar?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}&countries={countries}";
    }

    /// <summary>
    /// Parses the biquote JSON array. Rows without an exact time (other than holidays) are skipped, because
    /// their clock time is a placeholder and would fire news alarms at the wrong moment.
    /// </summary>
    public static IReadOnlyList<NewsEvent> Parse(string json)
    {
        var list = new List<NewsEvent>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new FormatException("Backup feed is not a JSON array.");
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            var name = Str(e, "name");
            var currency = Str(e, "currency");
            var time = Str(e, "time");
            if (name is null || currency is null || time is null) continue;
            if (!DateTimeOffset.TryParse(time, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t)) continue;
            var holiday = Str(e, "type") == "holiday";
            if (!holiday && Str(e, "timeMode") is { } mode && mode != "exact") continue;
            var impact = holiday ? Impact.Holiday : (Str(e, "importance") ?? "").ToLowerInvariant() switch
            {
                "high" => Impact.High,
                "medium" => Impact.Medium,
                _ => Impact.Low,
            };
            list.Add(new NewsEvent(name.Trim(), currency.Trim().ToUpperInvariant(), t.ToUniversalTime(), impact,
                Value(e, "forecast"), Value(e, "previous"), Value(e, "actual"), Value(e, "revisedPrevious"),
                HttpUrl(Str(e, "sourceUrl")), Str(e, "countryCode")?.Trim().ToUpperInvariant() is { Length: 2 } cc ? cc : null));
        }
        return list.OrderBy(n => n.TimeUtc).ToList();
    }

    /// <summary>Number in Forex Factory's style: 0.3%, 47K, -45.2B.</summary>
    private static string? Value(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var p) || p.ValueKind != JsonValueKind.Number) return null;
        var unit = Str(e, "unit") == "percent" ? "%" : "";
        var mult = Str(e, "multiplier") switch
        {
            "thousands" => "K",
            "millions" => "M",
            "billions" => "B",
            "trillions" => "T",
            _ => "",
        };
        return p.GetRawText() + mult + unit;
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    /// <summary>Only http(s) links are kept: the details window opens them in the browser.</summary>
    private static string? HttpUrl(string? s) =>
        Uri.TryCreate(s?.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) ? u.ToString() : null;
}

/// <summary>
/// Gives backup events Forex Factory's title, impact, forecast and previous where the last Forex Factory copy has the same
/// release (same currency, same minute, similar name). Each Forex Factory event is used once. A backup event on a day that
/// copy covers but that Forex Factory does not list becomes Low impact, so the user's High/Medium filter shows what it
/// showed with Forex Factory. Outside that copy's days the backup's own rating stays.
/// </summary>
public static class BackupMerge
{
    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        "the", "of", "and", "index", "final", "prelim", "preliminary", "flash", "revised", "change", "rate", "s", "a", "sa", "nsa",
    };

    public static IReadOnlyList<NewsEvent> Apply(IReadOnlyList<NewsEvent> backup, IReadOnlyList<NewsEvent> ff)
    {
        if (ff.Count == 0) return backup;
        var ffDays = ff.Select(f => f.TimeUtc.UtcDateTime.Date).ToHashSet();
        var result = backup.ToArray();
        var used = new bool[ff.Count];
        var matched = new bool[backup.Count];

        // Candidate pairs: same currency and time (within a minute), not holidays.
        var pairs = new List<(int B, int F, double Score)>();
        for (var b = 0; b < backup.Count; b++)
        {
            if (backup[b].Impact == Impact.Holiday) continue;
            var bt = Tokens(backup[b].Title);
            for (var f = 0; f < ff.Count; f++)
            {
                if (ff[f].Impact == Impact.Holiday || !ff[f].Currency.Equals(backup[b].Currency, StringComparison.OrdinalIgnoreCase)) continue;
                if ((ff[f].TimeUtc - backup[b].TimeUtc).Duration() > TimeSpan.FromMinutes(1)) continue;
                var ft = Tokens(ff[f].Title);
                var union = bt.Union(ft).Count();
                pairs.Add((b, f, union == 0 ? 0 : (double)bt.Intersect(ft).Count() / union));
            }
        }
        // Pass 1: clearly similar names. Pass 2: any shared word ("Initial Jobless Claims" ~ "Unemployment Claims"),
        // ties going to the backup's more important event.
        foreach (var minScore in new[] { 0.5, double.Epsilon })
        {
            foreach (var (b, f, _) in pairs.Where(p => p.Score >= minScore)
                         .OrderByDescending(p => p.Score).ThenByDescending(p => backup[p.B].Impact))
            {
                if (used[f] || matched[b]) continue;
                used[f] = matched[b] = true;
                var src = ff[f];
                result[b] = backup[b] with { Title = src.Title, Impact = src.Impact, Forecast = src.Forecast ?? backup[b].Forecast, Previous = src.Previous ?? backup[b].Previous };
            }
        }
        for (var b = 0; b < result.Length; b++)
        {
            if (matched[b] || result[b].Impact == Impact.Holiday) continue;
            if (ffDays.Contains(result[b].TimeUtc.UtcDateTime.Date)) result[b] = result[b] with { Impact = Impact.Low };
        }
        return result;
    }

    private static HashSet<string> Tokens(string title)
    {
        var s = title.ToLowerInvariant().Replace("m/m", " mm ").Replace("q/q", " qq ").Replace("y/y", " yy ")
            .Replace("mom", " mm ").Replace("qoq", " qq ").Replace("yoy", " yy ");
        return s.Split(s.Where(c => !char.IsLetterOrDigit(c)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries)
            .Where(t => !Ignored.Contains(t)).ToHashSet(StringComparer.Ordinal);
    }
}
