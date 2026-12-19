namespace Aysa.SessionTracker.Core.Model;

/// <summary>Set of weekdays. Bit n = (int)DayOfWeek n (Sunday = bit 0).</summary>
[Flags]
public enum Days
{
    None = 0,
    Sunday = 1 << 0,
    Monday = 1 << 1,
    Tuesday = 1 << 2,
    Wednesday = 1 << 3,
    Thursday = 1 << 4,
    Friday = 1 << 5,
    Saturday = 1 << 6,
    Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
    All = Weekdays | Saturday | Sunday,
}

public static class DaysExtensions
{
    public static Days ToFlag(this DayOfWeek d) => (Days)(1 << (int)d);
    public static bool Has(this Days days, DayOfWeek d) => (days & d.ToFlag()) != 0;
    public static Days With(this Days days, DayOfWeek d, bool on) => on ? days | d.ToFlag() : days & ~d.ToFlag();

    /// <summary>Monday-first order used by the UI.</summary>
    public static readonly DayOfWeek[] MondayFirst =
    [
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    ];

    public static string Describe(this Days days)
    {
        if (days == Days.All) return "Every day";
        if (days == Days.Weekdays) return "Mon–Fri";
        if (days == Days.None) return "Never";
        return string.Join(" ", MondayFirst.Where(d => days.Has(d)).Select(d => d.ToString()[..3]));
    }
}
