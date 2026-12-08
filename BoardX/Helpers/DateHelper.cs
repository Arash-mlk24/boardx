using System.Globalization;

namespace BoardX.Helpers;

public static class DateHelper
{
    private static readonly PersianCalendar Pc = new();
    
    public static readonly string[] MonthNames =
    [
        "Farvardin", "Ordibehesht", "Khordad",
        "Tir", "Mordad", "Shahrivar",
        "Mehr", "Aban", "Azar",
        "Dey", "Bahman", "Esfand"
    ];

    public static string FormatJalali(DateTime date)
    {
        return $"{MonthNames[Pc.GetMonth(date) - 1]} {Pc.GetDayOfMonth(date)}, {Pc.GetYear(date)}";
    }
}
