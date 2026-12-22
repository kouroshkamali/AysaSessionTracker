using Aysa.SessionTracker.Core.Model;
using Aysa.SessionTracker.Core.News;

namespace Aysa.SessionTracker.Core.Tests;

public class NewsGlossaryTests
{
    private static NewsEvent Ev(string title, string cur = "USD", Impact impact = Impact.High, string? cc = null) =>
        new(title, cur, DateTimeOffset.UnixEpoch, impact, null, null, CountryCode: cc);

    private static string D(string title, string cur = "USD", string? cc = null) =>
        NewsGlossary.Describe(Ev(title, cur, cc: cc)) ?? "(none)";

    [Theory]
    // Forex Factory spelling | MetaTrader 5 spelling -> words the right text contains
    [InlineData("Non-Farm Employment Change", "paid jobs in the US outside farming")]
    [InlineData("Nonfarm Payrolls", "paid jobs in the US outside farming")]
    [InlineData("ADP Non-Farm Employment Change", "ADP")]
    [InlineData("ADP Nonfarm Employment Change", "ADP")]
    [InlineData("Unemployment Claims", "first time in the past week")]
    [InlineData("Initial Jobless Claims", "first time in the past week")]
    [InlineData("Continuing Jobless Claims", "still receiving")]
    [InlineData("Unemployment Rate", "labour force in the US")]
    [InlineData("JOLTS Job Openings", "open jobs")]
    [InlineData("Average Hourly Earnings m/m", "hourly pay")]
    [InlineData("Core CPI m/m", "without the most volatile")]
    [InlineData("CPI m/m", "basket of goods")]
    [InlineData("Core PCE Price Index m/m", "preferred inflation gauge")]
    [InlineData("PCE Price Index m/m", "Includes food and energy")]
    [InlineData("Core PPI m/m", "Producer prices in the US without")]
    [InlineData("PPI m/m", "producers in the US receive")]
    [InlineData("Core Retail Sales m/m", "without the most volatile items (cars")]
    [InlineData("Retail Sales ex Autos m/m", "without the most volatile items (cars")]
    [InlineData("Retail Sales m/m", "total value of sales")]
    [InlineData("Advance GDP q/q", "broadest measure")]
    [InlineData("ISM Manufacturing PMI", "Institute for Supply Management")]
    [InlineData("ISM Services PMI", "US service companies")]
    [InlineData("ISM Non-Manufacturing PMI", "US service companies")]
    [InlineData("ISM Manufacturing Prices", "prices US manufacturers pay")]
    [InlineData("Flash Manufacturing PMI", "manufacturers in the US")]
    [InlineData("Flash Services PMI", "service companies in the US")]
    [InlineData("Federal Funds Rate", "Federal Reserve's decision on its main interest rate")]
    [InlineData("Fed Interest Rate Decision", "Federal Reserve's decision on its main interest rate")]
    [InlineData("FOMC Statement", "written statement")]
    [InlineData("FOMC Press Conference", "Fed Chair explains")]
    [InlineData("FOMC Meeting Minutes", "three weeks after")]
    [InlineData("FOMC Member Daly Speaks", "public speech")]
    [InlineData("Fed Chair Powell Testifies", "public speech")]
    [InlineData("Prelim UoM Consumer Sentiment", "University of Michigan")]
    [InlineData("Michigan Consumer Sentiment", "University of Michigan")]
    [InlineData("Revised UoM Inflation Expectations", "next 12 months")]
    [InlineData("CB Consumer Confidence", "Conference Board")]
    [InlineData("Philly Fed Manufacturing Index", "Philadelphia Fed")]
    [InlineData("Empire State Manufacturing Index", "New York Fed")]
    [InlineData("Durable Goods Orders m/m", "three years or more")]
    [InlineData("Core Durable Goods Orders m/m", "without transportation")]
    [InlineData("Crude Oil Inventories", "Energy Information Administration")]
    [InlineData("EIA Crude Oil Stocks Change", "Energy Information Administration")]
    [InlineData("Existing Home Sales", "previously owned")]
    [InlineData("Building Permits", "permits for new homes")]
    [InlineData("10-y Bond Auction", "government bonds")]
    [InlineData("10-y TIPS Auction", "government bonds")]
    public void Common_us_events_have_the_right_text(string title, string expected) =>
        Assert.Contains(expected, D(title));

    [Fact]
    public void Other_currencies_use_their_country_and_bank()
    {
        Assert.Contains("Bank of England's decision", D("Official Bank Rate", "GBP"));
        Assert.Contains("European Central Bank's decision", D("Main Refinancing Rate", "EUR"));
        Assert.Contains("Reserve Bank of New Zealand", D("Official Cash Rate", "NZD"));
        Assert.Contains("Reserve Bank of Australia", D("Cash Rate", "AUD"));
        Assert.Contains("Bank of Canada", D("Overnight Rate", "CAD"));
        Assert.Contains("Bank of Japan", D("BOJ Policy Rate", "JPY"));
        Assert.Contains("labour force in Canada", D("Unemployment Rate", "CAD"));
        Assert.Contains("employed people in Australia", D("Employment Change", "AUD"));
        Assert.Contains("claiming unemployment", D("Claimant Count Change", "GBP"));
        Assert.Contains("ECB President", D("ECB Press Conference", "EUR"));
        Assert.Contains("Tokyo", D("Tokyo Core CPI y/y", "JPY"));
        Assert.Contains("ifo Institute", D("German ifo Business Climate", "EUR"));
        Assert.Contains("ifo Institute", D("Ifo Business Climate", "EUR", "DE"));
        Assert.Contains("ZEW", D("German ZEW Economic Sentiment", "EUR"));
        // Euro data: the title prefix (Forex Factory) or the country code names the country.
        Assert.Contains("consumers in Germany", D("German Prelim CPI m/m", "EUR"));
        Assert.Contains("consumers in Germany", D("CPI m/m", "EUR", "DE"));
        Assert.Contains("consumers in the euro area", D("CPI Flash Estimate y/y", "EUR"));
        // Michigan text is only for USD.
        Assert.DoesNotContain("Michigan", D("Consumer Sentiment", "AUD"));
    }

    [Fact]
    public void Holiday_and_unknown_events()
    {
        Assert.Contains("Banks in the UK are closed", NewsGlossary.Describe(Ev("Bank Holiday", "GBP", Impact.Holiday)));
        Assert.Null(NewsGlossary.Describe(Ev("Federal Budget Balance")));
        Assert.Null(NewsGlossary.Describe(Ev("Nonfarm Productivity q/q")));
    }

    [Theory]
    [InlineData("CPI m/m", "previous month")]
    [InlineData("GDP q/q", "previous quarter")]
    [InlineData("CPI y/y", "a year earlier")]
    [InlineData("Average Earnings Index 3m/y", null)]
    [InlineData("Unemployment Rate", null)]
    public void Measure_note_from_suffix(string title, string? expected)
    {
        var note = NewsGlossary.MeasureNote(title);
        if (expected is null) Assert.Null(note); else Assert.Contains(expected, note);
    }

    [Theory]
    [InlineData("180K", "150K", "above forecast by 30K")]
    [InlineData("0.2%", "0.4%", "below forecast by 0.2%")]
    [InlineData("0.3%", "0.3%", "as forecast")]
    [InlineData("-1.5M", "-2.0M", "above forecast by 0.5M")]
    [InlineData("180K", "0.4%", null)]
    [InlineData(null, "150K", null)]
    public void Compare_actual_with_forecast(string? actual, string forecast, string? expected) =>
        Assert.Equal(expected, NewsGlossary.CompareText(actual, forecast));

    [Fact]
    public void Feed_reads_optional_detail_fields()
    {
        var events = ForexFactoryFeed.Parse("""
        [{"title":"Nonfarm Payrolls","country":"USD","date":"2026-12-18T13:30:00+00:00","impact":"High","forecast":"150K","previous":"227K",
          "actual":"180K","revised":"230K","url":"https://www.bls.gov/","countryCode":"us"},
         {"title":"CPI m/m","country":"USD","date":"2026-12-18T13:30:00+00:00","impact":"High","forecast":"","previous":"","url":"javascript:alert(1)"}]
        """);
        var nfp = events.Single(e => e.Title == "Nonfarm Payrolls");
        Assert.Equal(("180K", "230K", "https://www.bls.gov/", "US"), (nfp.Actual, nfp.Revised, nfp.SourceUrl, nfp.CountryCode));
        var cpi = events.Single(e => e.Title == "CPI m/m");
        Assert.Null(cpi.SourceUrl); // only http(s) links
        Assert.Null(cpi.Actual);
    }
}
