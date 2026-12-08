using System.Globalization;

namespace BoardX.Localization;

public static class AppCultures
{
    public const string English = "en";
    public const string Persian = "fa";

    public static readonly string[] Supported = [English, Persian];

    public static string? Normalize(string? language)
    {
        var value = language?.Trim().ToLowerInvariant();
        return value is not null && Supported.Contains(value) ? value : null;
    }

    public static bool IsRightToLeft => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;

    public static bool IsPersian => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Persian;

    // The calendar is a separate user setting, so the culture itself always formats with the Gregorian calendar;
    // otherwise "fa" would silently turn every DateTime.ToString() into a Jalali date.
    public static CultureInfo Create(string language)
    {
        var culture = (CultureInfo)CultureInfo.GetCultureInfo(language).Clone();
        if (culture.DateTimeFormat.Calendar is not GregorianCalendar)
        {
            try
            {
                culture.DateTimeFormat.Calendar = new GregorianCalendar();
            }
            catch (ArgumentOutOfRangeException)
            {
                // Some ICU builds don't list Gregorian as an optional calendar for "fa"; DateHelper handles display anyway.
            }
        }

        return culture;
    }
}
