namespace Aysa.SessionTracker.Core.Model;

public static class Defaults
{
    public static class Ids
    {
        public const string FfSydney = "ff-sydney";
        public const string FfTokyo = "ff-tokyo";
        public const string FfLondon = "ff-london";
        public const string FfNewYork = "ff-newyork";
        public const string MyTokyo = "my-tokyo";
        public const string MyLondon = "my-london";
        public const string MyNyAm = "my-nyam";
        public const string MyNyPm = "my-nypm";
        public const string KeyRange = "key-0900";
        public const string KzAsian = "kz-asian";
        public const string KzLondon = "kz-london";
        public const string KzNyAm = "kz-nyam";
        public const string KzLondonClose = "kz-lclose";
    }

    public static class Colors
    {
        public const string Sydney = "#B79CFA";
        public const string Tokyo = "#4FD1C5";
        public const string London = "#7FB2F7";
        public const string NewYork = "#F5B041";
        public const string NyPm = "#F28DB2";
        public const string KeyRange = "#FFD95A";
        public const string Killzone = "#56606E";
    }

    public static AppSettings Create()
    {
        var s = new AppSettings
        {
            Clocks =
            [
                new() { Id = "clk-tehran", Label = "Tehran", ZoneId = TimeZones.Tehran, IsHome = true },
                new() { Id = "clk-newyork", Label = "New York", ZoneId = TimeZones.NewYork, SessionId = Ids.FfNewYork },
                new() { Id = "clk-london", Label = "London", ZoneId = TimeZones.London, SessionId = Ids.FfLondon },
                new() { Id = "clk-tokyo", Label = "Tokyo", ZoneId = TimeZones.Tokyo, SessionId = Ids.FfTokyo },
            ],
            Sessions = DefaultSessions(),
            Ranges = DefaultRanges(),
            Alarms =
            [
                new()
                {
                    Name = "5 min before key range", Trigger = AlarmTrigger.Relative, TargetId = Ids.KeyRange,
                    Edge = Edge.Start, OffsetMinutes = -5, Days = Days.Weekdays,
                },
            ],
        };
        return s;
    }

    /// <summary>
    /// Forex Factory style sessions, defined in each city's local time so DST shifts apply automatically.
    /// Values are editable; verify against forexfactory.com market hours.
    /// </summary>
    public static List<SessionConfig> DefaultSessions() =>
    [
        new() { Id = Ids.FfSydney, Name = "Sydney", Group = SessionGroup.ForexFactory, Start = new(7, 0), End = new(16, 0), ZoneId = TimeZones.Sydney, Color = Colors.Sydney },
        new() { Id = Ids.FfTokyo, Name = "Tokyo", Group = SessionGroup.ForexFactory, Start = new(9, 0), End = new(18, 0), ZoneId = TimeZones.Tokyo, Color = Colors.Tokyo },
        new() { Id = Ids.FfLondon, Name = "London", Group = SessionGroup.ForexFactory, Start = new(8, 0), End = new(17, 0), ZoneId = TimeZones.London, Color = Colors.London },
        new() { Id = Ids.FfNewYork, Name = "New York", Group = SessionGroup.ForexFactory, Start = new(8, 0), End = new(17, 0), ZoneId = TimeZones.NewYork, Color = Colors.NewYork },

        new() { Id = Ids.MyTokyo, Name = "Tokyo", Group = SessionGroup.Mine, Start = new(18, 0), End = new(0, 0), ZoneId = TimeZones.NewYork, Color = Colors.Tokyo },
        new() { Id = Ids.MyLondon, Name = "London", Group = SessionGroup.Mine, Start = new(0, 0), End = new(6, 0), ZoneId = TimeZones.NewYork, Color = Colors.London },
        new() { Id = Ids.MyNyAm, Name = "NY-AM", Group = SessionGroup.Mine, Start = new(6, 0), End = new(12, 0), ZoneId = TimeZones.NewYork, Color = Colors.NewYork },
        new() { Id = Ids.MyNyPm, Name = "NY-PM", Group = SessionGroup.Mine, Start = new(12, 0), End = new(18, 0), ZoneId = TimeZones.NewYork, Color = Colors.NyPm },
    ];

    public static List<RangeConfig> DefaultRanges() =>
    [
        new() { Id = Ids.KeyRange, Name = "Key range", Kind = RangeKind.KeyRange, Start = new(9, 0), End = new(10, 30), Color = Colors.KeyRange },
        new() { Id = Ids.KzAsian, Name = "Asian KZ", Kind = RangeKind.Killzone, Start = new(20, 0), End = new(0, 0), Color = Colors.Killzone },
        new() { Id = Ids.KzLondon, Name = "London KZ", Kind = RangeKind.Killzone, Start = new(2, 0), End = new(5, 0), Color = Colors.Killzone },
        new() { Id = Ids.KzNyAm, Name = "NY AM KZ", Kind = RangeKind.Killzone, Start = new(7, 0), End = new(10, 0), Color = Colors.Killzone },
        new() { Id = Ids.KzLondonClose, Name = "London Close KZ", Kind = RangeKind.Killzone, Start = new(10, 0), End = new(12, 0), Color = Colors.Killzone, Enabled = false },
    ];
}
