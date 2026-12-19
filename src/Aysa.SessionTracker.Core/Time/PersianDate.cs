using System.Globalization;

namespace Aysa.SessionTracker.Core;

public static class PersianDate
{
    private static readonly PersianCalendar Calendar = new();

    public static readonly string[] MonthNames =
    [
        "Farvardin", "Ordibehesht", "Khordad", "Tir", "Mordad", "Shahrivar",
        "Mehr", "Aban", "Azar", "Dey", "Bahman", "Esfand",
    ];

    public static (int Year, int Month, int Day) From(DateTime date) =>
        (Calendar.GetYear(date), Calendar.GetMonth(date), Calendar.GetDayOfMonth(date));

    /// <summary>e.g. "25 Azar 1405".</summary>
    public static string Format(DateTime date)
    {
        var (y, m, d) = From(date);
        return $"{d} {MonthNames[m - 1]} {y}";
    }
}
