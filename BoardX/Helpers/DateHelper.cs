using System.Globalization;
using BoardX.Localization;
using BoardX.Models;

namespace BoardX.Helpers;

// Dates are always stored as plain DateTime; the calendar only changes how they are shown and picked.
// Month/day names come from the UI language, the calendar from the user's separate calendar setting.
public static class DateHelper
{
    private static readonly PersianCalendar Persian = new();
    private static readonly GregorianCalendar Gregorian = new();

    private static readonly string[] JalaliMonthsEn =
        ["Farvardin", "Ordibehesht", "Khordad", "Tir", "Mordad", "Shahrivar", "Mehr", "Aban", "Azar", "Dey", "Bahman", "Esfand"];

    private static readonly string[] JalaliMonthsFa =
        ["فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند"];

    private static readonly string[] GregorianMonthsEn =
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    private static readonly string[] GregorianMonthsFa =
        ["ژانویه", "فوریه", "مارس", "آوریل", "مه", "ژوئن", "ژوئیه", "اوت", "سپتامبر", "اکتبر", "نوامبر", "دسامبر"];

    // Indexed by DayOfWeek (Sunday = 0).
    private static readonly string[] WeekdaysEn = ["Su", "Mo", "Tu", "We", "Th", "Fr", "Sa"];
    private static readonly string[] WeekdaysFa = ["ی", "د", "س", "چ", "پ", "ج", "ش"];

    public static Calendar GetCalendar(CalendarType type) => type == CalendarType.Jalali ? Persian : Gregorian;

    // First day of the month (in the chosen calendar) that contains the date, plus or minus whole months.
    public static DateTime MonthStart(DateTime date, CalendarType type, int addMonths = 0)
    {
        var cal = GetCalendar(type);
        var first = cal.AddMonths(cal.ToDateTime(cal.GetYear(date), cal.GetMonth(date), 1, 0, 0, 0, 0), addMonths);
        return first;
    }

    public static DayOfWeek FirstDayOfWeek(CalendarType type) =>
        type == CalendarType.Jalali ? DayOfWeek.Saturday : DayOfWeek.Sunday;

    public static string MonthName(CalendarType type, int month)
    {
        var names = (type, AppCultures.IsPersian) switch
        {
            (CalendarType.Jalali, true) => JalaliMonthsFa,
            (CalendarType.Jalali, false) => JalaliMonthsEn,
            (_, true) => GregorianMonthsFa,
            _ => GregorianMonthsEn
        };
        return names[month - 1];
    }

    public static IReadOnlyList<string> WeekdayHeaders(CalendarType type)
    {
        var names = AppCultures.IsPersian ? WeekdaysFa : WeekdaysEn;
        var first = (int)FirstDayOfWeek(type);
        return Enumerable.Range(0, 7).Select(i => names[(first + i) % 7]).ToList();
    }

    // Number of empty cells before day 1 in a month grid that starts on FirstDayOfWeek.
    public static int LeadingBlankDays(CalendarType type, DateTime firstOfMonth) =>
        ((int)firstOfMonth.DayOfWeek - (int)FirstDayOfWeek(type) + 7) % 7;

    public static string Format(DateTime date, CalendarType type)
    {
        var calendar = GetCalendar(type);
        var day = calendar.GetDayOfMonth(date);
        var month = MonthName(type, calendar.GetMonth(date));
        var year = calendar.GetYear(date);

        return AppCultures.IsPersian
            ? Digits($"{day} {month} {year}")
            : $"{month} {day}, {year}";
    }

    public static int DayOfMonth(DateTime date, CalendarType type) => GetCalendar(type).GetDayOfMonth(date);

    public static string Digits(int number) => Digits(number.ToString(CultureInfo.InvariantCulture));

    // Persian UI shows Persian digits (۰-۹); English keeps Latin digits.
    public static string Digits(string text)
    {
        if (!AppCultures.IsPersian) return text;

        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= '0' and <= '9') chars[i] = (char)('۰' + (chars[i] - '0'));
        }
        return new string(chars);
    }
}
