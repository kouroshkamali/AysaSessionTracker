using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Aysa.SessionTracker.Core.Model;

namespace Aysa.SessionTracker.Core.News;

/// <summary>
/// Short built-in explanations of the common calendar events. The feeds carry no description, so these are written
/// here. Matching works on the event title as Forex Factory and MetaTrader 5 spell it ("Non-Farm Employment Change",
/// "Nonfarm Payrolls"); rules are tried in order, so the more specific ones come first. Texts say what an event
/// measures and who publishes it, never which way a price should move.
/// </summary>
public static partial class NewsGlossary
{
    private sealed record Rule(string[] AnyOf, string Text, string[]? NoneOf = null, string[]? Currencies = null);

    // {where} = country or area, {bank} = central bank of the currency, {cur} = currency code.
    private static readonly Rule[] Rules =
    [
        // ----- central banks -----
        new(["fomc meeting minutes", "fomc minutes"],
            "Detailed record of the Federal Reserve's last FOMC meeting, published three weeks after it. Shows how the members argued and what could change their view."),
        new(["fomc economic projections", "summary of economic projections"],
            "The Federal Reserve members' own forecasts for growth, unemployment, inflation and the interest rate (the \"dot plot\"), published four times a year with the rate decision."),
        new(["fomc statement"],
            "The Federal Reserve's written statement on its interest rate decision, released at 14:00 New York time. Changes in its wording are read as hints about the next moves."),
        new(["fomc press conference"],
            "The Fed Chair explains the interest rate decision and answers reporters' questions, 30 minutes after the statement. Often moves the market more than the decision itself."),
        new(["ecb press conference"],
            "The ECB President explains the interest rate decision and answers reporters' questions, 45 minutes after the decision is announced."),
        new(["monetary policy statement", "monetary policy report", "rate statement", "policy statement"],
            "The {bank}'s written statement or report published with its interest rate decision: the reasons for the decision and its view of the economy."),
        new(["monetary policy meeting minutes", "mpc meeting minutes", "meeting minutes", "monetary policy minutes"],
            "Record of the {bank}'s last policy meeting. Shows how members argued about the interest rate and what could change their view.",
            NoneOf: ["fomc"]),
        new(["mpc official bank rate votes", "rate votes"],
            "How many members of the Bank of England's Monetary Policy Committee voted to raise, hold or cut the rate. A split vote hints at the next decision."),
        new(["federal funds rate", "interest rate decision", "main refinancing rate", "deposit facility rate", "official bank rate",
             "policy rate", "official cash rate", "cash rate", "overnight rate", "rate decision", "loan prime rate"],
            "The {bank}'s decision on its main interest rate. Usually the biggest scheduled event for {cur}; the statement and press conference that follow are watched for hints about the next moves."),

        // ----- jobs -----
        new(["adp"],
            "Private-sector jobs added in the US last month, estimated by the payroll company ADP from its own client data. Released two days before the official jobs report; the two often differ."),
        new(["non farm"],
            "Change in the number of paid jobs in the US outside farming, from the Bureau of Labor Statistics' monthly jobs report (usually the first Friday of the month, 8:30 New York). One of the most volatile releases of the month for USD and gold.",
            NoneOf: ["productivity"]),
        new(["average hourly earnings"],
            "Change in the average hourly pay of US private-sector workers, released with the monthly jobs report. Watched as a sign of wage-driven inflation."),
        new(["average earnings index"],
            "Change in the average pay of UK workers, bonuses included, from the Office for National Statistics. Watched as a sign of wage-driven inflation."),
        new(["wage price index"],
            "Quarterly change in the hourly wages paid in Australia, excluding bonuses, from the Australian Bureau of Statistics."),
        new(["employment cost index"],
            "Quarterly change in what US employers pay for workers' wages and benefits, from the Bureau of Labor Statistics."),
        new(["unemployment claims", "initial jobless claims", "jobless claims"],
            "Number of people who filed for US unemployment insurance for the first time in the past week (Department of Labor, Thursdays 8:30 New York). A weekly read on layoffs.",
            NoneOf: ["continuing"]),
        new(["continuing jobless claims", "continuing claims"],
            "Number of people still receiving US unemployment insurance, reported weekly with the initial claims."),
        new(["jolts"],
            "Number of open jobs in the US on the last business day of the month, from the Bureau of Labor Statistics. Shows how much employers want to hire; covers the month before last."),
        new(["claimant count"],
            "Change in the number of people in the UK claiming unemployment-related benefits last month."),
        new(["unemployment rate"],
            "Share of the labour force in {where} that is out of work and looking for a job."),
        new(["employment change"],
            "Change in the number of employed people in {where} during the reported period, from the national labour force survey."),

        // ----- inflation -----
        new(["core pce"],
            "US consumer prices excluding food and energy, from the Personal Consumption Expenditures data of the Bureau of Economic Analysis. The Federal Reserve's preferred inflation gauge."),
        new(["pce price"],
            "Change in the prices of goods and services bought by US consumers (Personal Consumption Expenditures), from the Bureau of Economic Analysis. Includes food and energy."),
        new(["tokyo core cpi", "tokyo cpi"],
            "Consumer prices in Tokyo (the core figure excludes fresh food). Released about three weeks before the national figure and used as an early read on inflation in Japan."),
        new(["core cpi", "trimmed mean cpi", "median cpi", "cpi core"],
            "Consumer prices in {where} without the most volatile items such as food and energy. Shows underlying inflation, which central banks watch closely."),
        new(["cpi", "hicp", "consumer price index", "inflation rate"],
            "Change in the prices that consumers in {where} pay for a basket of goods and services. The main inflation measure; it shapes expectations for the {bank}'s interest rate."),
        new(["core ppi", "ppi core"],
            "Producer prices in {where} without the most volatile items such as food and energy."),
        new(["ppi", "producer price"],
            "Change in the prices that producers in {where} receive for their goods and services. An early sign of price pressure that can pass on to consumers."),
        new(["import prices", "import price index"],
            "Change in the prices of goods imported into {where}."),
        new(["inflation expectations"],
            "Inflation that US consumers expect over the next 12 months, from the University of Michigan survey.",
            Currencies: ["USD"]),
        new(["inflation expectations"],
            "Inflation that households, businesses or forecasters in {where} expect over the coming period, from a survey."),

        // ----- spending and growth -----
        new(["core retail sales", "retail sales ex autos", "retail sales ex fuel", "retail sales control"],
            "Retail sales in {where} without the most volatile items (cars in the US, fuel in the UK). Shows the underlying trend of consumer spending."),
        new(["retail sales"],
            "Change in the total value of sales at retailers in {where}. The main gauge of consumer spending."),
        new(["personal spending"],
            "Change in what US consumers spent last month, from the Bureau of Economic Analysis, released with the PCE price data."),
        new(["personal income"],
            "Change in the income of US households last month, from the Bureau of Economic Analysis."),
        new(["gdp"],
            "Change in the value of all goods and services produced in {where}: the broadest measure of economic growth. Advance, Prelim and Flash are first estimates; Second, Final and Revised are later updates with more data."),
        new(["industrial production", "manufacturing production"],
            "Change in the output of factories, mines and utilities in {where}."),
        new(["core durable goods", "durable goods orders ex transportation", "durable goods ex transportation"],
            "New orders for long-lasting US factory goods without transportation equipment (aircraft orders swing widely), from the Census Bureau."),
        new(["durable goods"],
            "Change in new orders placed with US factories for goods meant to last three years or more, from the Census Bureau."),
        new(["factory orders"],
            "Change in new orders placed with factories in {where}."),
        new(["trade balance", "goods trade balance"],
            "Difference between the value of exports and imports of {where}. A positive number (surplus) means more exports than imports."),
        new(["current account"],
            "Balance of {where} with the rest of the world for trade, income and transfers. A positive number means more money came in than went out."),

        // ----- surveys -----
        new(["ism services", "ism non manufacturing"],
            "Survey of purchasing managers at US service companies by the Institute for Supply Management. Above 50 means the sector is growing, below 50 means it is shrinking."),
        new(["ism manufacturing"],
            "Survey of purchasing managers at US manufacturers by the Institute for Supply Management. Above 50 means the sector is growing, below 50 means it is shrinking.",
            NoneOf: ["prices"]),
        new(["ism manufacturing prices", "ism prices"],
            "Part of the ISM survey: the prices US manufacturers pay for materials. Above 50 means prices are rising."),
        new(["chicago pmi"],
            "Survey of business conditions in the Chicago region (ISM-Chicago). Above 50 means growth, below 50 means shrinking."),
        new(["services pmi", "non manufacturing pmi"],
            "Survey of purchasing managers at service companies in {where}. Above 50 means the sector is growing, below 50 means it is shrinking. Flash is the early estimate, Final the full one."),
        new(["manufacturing pmi"],
            "Survey of purchasing managers at manufacturers in {where}. Above 50 means the sector is growing, below 50 means it is shrinking. Flash is the early estimate, Final the full one."),
        new(["composite pmi"],
            "Manufacturing and services purchasing managers' surveys of {where} combined. Above 50 means the private sector is growing."),
        new(["empire state"],
            "New York Fed survey of manufacturers in New York State. Above 0 means more firms saw conditions improve than worsen."),
        new(["philly fed", "philadelphia fed"],
            "Philadelphia Fed survey of manufacturers in its region (Pennsylvania, New Jersey, Delaware). Above 0 means more firms saw conditions improve than worsen."),
        new(["richmond manufacturing", "richmond fed"],
            "Richmond Fed survey of manufacturers in its region. Above 0 means more firms saw conditions improve than worsen."),
        new(["uom consumer sentiment", "michigan consumer sentiment", "consumer sentiment"],
            "University of Michigan survey of how US consumers see their finances and the economy. Prelim comes mid-month, Revised at the end of the month.",
            Currencies: ["USD"]),
        new(["cb consumer confidence", "conference board consumer confidence"],
            "Conference Board survey of how confident US consumers are about the economy and jobs."),
        new(["ifo"],
            "Monthly survey of about 9,000 German companies by the ifo Institute on their current business and their expectations. A leading indicator for Germany, the largest economy of the euro area."),
        new(["zew"],
            "ZEW institute survey of financial experts on their six-month outlook for Germany or the euro area. Above 0 means more optimists than pessimists."),
        new(["tankan"],
            "Bank of Japan's quarterly survey of business conditions at large manufacturers. Above 0 means more firms see good conditions than bad."),
        new(["consumer confidence", "consumer sentiment"],
            "Survey of how consumers in {where} see their finances and the economy."),
        new(["business confidence", "business climate"],
            "Survey of how businesses in {where} see current conditions and the coming months."),

        // ----- housing -----
        new(["existing home sales"],
            "Number of previously owned homes sold in the US, as a yearly rate, from the National Association of Realtors."),
        new(["new home sales"],
            "Number of newly built single-family homes sold in the US, as a yearly rate, from the Census Bureau."),
        new(["pending home sales"],
            "Change in the number of US home purchase contracts signed but not yet closed, from the National Association of Realtors."),
        new(["building permits", "building approvals"],
            "Number of permits for new homes issued in {where}. A sign of how much will be built in the coming months."),
        new(["housing starts"],
            "Number of new homes on which building started in {where}."),

        // ----- energy -----
        new(["crude oil inventories", "crude oil stocks", "crude inventories"],
            "Weekly change in US commercial crude oil stocks, from the Energy Information Administration (usually Wednesdays). Moves the oil price and oil-linked currencies such as CAD."),
        new(["natural gas storage"],
            "Weekly change in the natural gas held in US storage, from the Energy Information Administration (usually Thursdays)."),

        // ----- other -----
        new(["bond auction", "note auction", "bill auction", "tips auction", "auction"],
            "Sale of government bonds of the stated term (10-y = 10 years). The yield and the demand show how keen investors are to lend to {where}."),
        new(["speaks", "speech", "testifies", "testimony", "press conference", "hearing", "remarks"],
            "A public speech, testimony or press conference by a central bank or government official. There are no numbers; markets listen for hints about future interest rates."),
    ];

    /// <summary>Text for a Holiday-impact event.</summary>
    public const string HolidayText = "Banks in {where} are closed. Trading in {cur} is usually thinner than normal.";

    /// <summary>Short explanation of the event, or null when the event is not in the glossary.</summary>
    public static string? Describe(NewsEvent e)
    {
        if (e.Impact == Impact.Holiday) return Fill(HolidayText, e);
        var norm = " " + Normalize(e.Title) + " ";
        foreach (var r in Rules)
        {
            if (r.Currencies is { } cs && !cs.Contains(e.Currency, StringComparer.OrdinalIgnoreCase)) continue;
            if (!r.AnyOf.Any(k => norm.Contains(" " + k + " ", StringComparison.Ordinal))) continue;
            if (r.NoneOf is { } no && no.Any(k => norm.Contains(" " + k + " ", StringComparison.Ordinal))) continue;
            return Fill(r.Text, e);
        }
        return null;
    }

    /// <summary>One line on how the number is measured, from the title's m/m, q/q or y/y suffix; null when it has none.</summary>
    public static string? MeasureNote(string title)
    {
        var t = " " + title.ToLowerInvariant() + " ";
        if (t.Contains(" 3m/3m ")) return "3m/3m: the last three months compared with the three months before.";
        if (t.Contains(" m/m ")) return "m/m: change from the previous month.";
        if (t.Contains(" q/q ")) return "q/q: change from the previous quarter.";
        if (t.Contains(" y/y ")) return "y/y: change from the same period a year earlier.";
        return null;
    }

    /// <summary>Country or area of the event: from its country code if the source gives one, else from a title prefix
    /// ("German ...") for euro events, else from the currency.</summary>
    public static string Where(NewsEvent e)
    {
        if (e.CountryCode is { } cc && CountryNames.TryGetValue(cc, out var byCode)) return byCode;
        if (e.Currency.Equals("EUR", StringComparison.OrdinalIgnoreCase))
            foreach (var (prefix, name) in EuroPrefixes)
                if (e.Title.StartsWith(prefix + " ", StringComparison.OrdinalIgnoreCase)) return name;
        return CurrencyAreas.TryGetValue(e.Currency.ToUpperInvariant(), out var byCur) ? byCur : e.Currency;
    }

    public static string Bank(string currency) =>
        Banks.TryGetValue(currency.ToUpperInvariant(), out var b) ? b : "central bank";

    private static string Fill(string text, NewsEvent e) =>
        text.Replace("{where}", Where(e)).Replace("{bank}", Bank(e.Currency)).Replace("{cur}", e.Currency);

    /// <summary>Lower case, punctuation to spaces, "nonfarm" spelled "non farm", single spaces.</summary>
    public static string Normalize(string title)
    {
        var sb = new StringBuilder(title.Length);
        foreach (var ch in title.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        var s = Spaces().Replace(sb.ToString(), " ").Trim();
        return s.Replace("nonfarm", "non farm");
    }

    /// <summary>"above forecast by 30K" when both numbers have the same unit; neutral wording, no good/bad colour.</summary>
    public static string? CompareText(string? actual, string? forecast)
    {
        if (actual is null || forecast is null) return null;
        var a = NumberRx().Match(actual.Trim());
        var f = NumberRx().Match(forecast.Trim());
        if (!a.Success || !f.Success || a.Groups[2].Value != f.Groups[2].Value) return null;
        if (!decimal.TryParse(a.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var av) ||
            !decimal.TryParse(f.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var fv)) return null;
        var diff = av - fv;
        if (diff == 0) return "as forecast";
        var places = Math.Max(Places(a.Groups[1].Value), Places(f.Groups[1].Value));
        var amount = Math.Abs(diff).ToString("F" + places, CultureInfo.InvariantCulture) + a.Groups[2].Value;
        return (diff > 0 ? "above" : "below") + " forecast by " + amount;
    }

    private static int Places(string s) => s.Contains('.') ? s.Length - s.IndexOf('.') - 1 : 0;

    [GeneratedRegex(@"^([-+]?\d+(?:\.\d+)?)\s*([KMBT]?%?)$")]
    private static partial Regex NumberRx();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    private static readonly Dictionary<string, string> CurrencyAreas = new()
    {
        ["USD"] = "the US", ["EUR"] = "the euro area", ["GBP"] = "the UK", ["JPY"] = "Japan", ["AUD"] = "Australia",
        ["NZD"] = "New Zealand", ["CAD"] = "Canada", ["CHF"] = "Switzerland", ["CNY"] = "China",
    };

    private static readonly Dictionary<string, string> CountryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["US"] = "the US", ["EU"] = "the euro area", ["DE"] = "Germany", ["FR"] = "France", ["IT"] = "Italy", ["ES"] = "Spain",
        ["GB"] = "the UK", ["UK"] = "the UK", ["JP"] = "Japan", ["AU"] = "Australia", ["NZ"] = "New Zealand", ["CA"] = "Canada",
        ["CH"] = "Switzerland", ["CN"] = "China",
    };

    private static readonly (string Prefix, string Name)[] EuroPrefixes =
        [("German", "Germany"), ("French", "France"), ("Italian", "Italy"), ("Spanish", "Spain")];

    private static readonly Dictionary<string, string> Banks = new()
    {
        ["USD"] = "Federal Reserve", ["EUR"] = "European Central Bank", ["GBP"] = "Bank of England", ["JPY"] = "Bank of Japan",
        ["AUD"] = "Reserve Bank of Australia", ["NZD"] = "Reserve Bank of New Zealand", ["CAD"] = "Bank of Canada",
        ["CHF"] = "Swiss National Bank", ["CNY"] = "People's Bank of China",
    };
}
