using System.Globalization;
using System.Text.Json;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.News;

public sealed record NewsEvent(string Title, string Currency, DateTimeOffset TimeUtc, Impact Impact, string? Forecast, string? Previous);

public static class ForexFactoryFeed
{
    public const string Url = "https://nfs.faireconomy.media/ff_calendar_thisweek.json";

    /// <summary>Parses the Forex Factory weekly JSON. Unknown or malformed rows are skipped.</summary>
    public static IReadOnlyList<NewsEvent> Parse(string json)
    {
        var list = new List<NewsEvent>();
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) throw new FormatException("Feed is not a JSON array.");
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            var title = Str(e, "title");
            var country = Str(e, "country");
            var date = Str(e, "date");
            if (title is null || country is null || date is null) continue;
            if (!DateTimeOffset.TryParse(date, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) continue;
            var impact = (Str(e, "impact") ?? "").Trim().ToLowerInvariant() switch
            {
                "high" => Impact.High,
                "medium" => Impact.Medium,
                "low" => Impact.Low,
                "holiday" => Impact.Holiday,
                _ => (Impact?)null,
            };
            if (impact is null) continue;
            list.Add(new NewsEvent(title.Trim(), country.Trim().ToUpperInvariant(), t.ToUniversalTime(), impact.Value,
                Empty(Str(e, "forecast")), Empty(Str(e, "previous"))));
        }
        return list.OrderBy(n => n.TimeUtc).ToList();
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static string? Empty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}

public static class NewsFilter
{
    public static readonly string[] KnownCurrencies = ["USD", "EUR", "GBP", "JPY", "AUD", "NZD", "CAD", "CHF", "CNY"];

    public static IEnumerable<NewsEvent> Apply(IEnumerable<NewsEvent> events, NewsSettings s) =>
        events.Where(e => s.Currencies.Contains(e.Currency, StringComparer.OrdinalIgnoreCase) && s.Impacts.Contains(e.Impact));

    public static string LaneLabel(NewsSettings s) =>
        s.Currencies.Count switch
        {
            0 => "News",
            1 => $"{s.Currencies[0]} news",
            _ => "News",
        };
}
