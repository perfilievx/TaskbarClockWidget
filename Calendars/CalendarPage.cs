using System.Text.RegularExpressions;

namespace TaskbarClockWidget.Calendars;

/// <summary>Страница календаря в браузере.</summary>
public static partial class CalendarPage
{
    public static bool IsGoogle(Uri link) => link.Host == "calendar.google.com";

    public static bool IsYandex(Uri link) => YandexHost().IsMatch(link.Host);

    /// <summary>Страница с событиями этого дня или null, если сервис незнаком.</summary>
    /// <param name="link">Закрытая ссылка iCal.</param>
    public static Uri? Find(Uri link, DateTime day)
    {
        if (IsYandex(link))
        {
            return new($"https://{link.Host}/day?show_date={day:yyyy-MM-dd}");
        }

        if (!IsGoogle(link))
        {
            return null;
        }

        // У основного календаря вместо номера стоит почта: по ней Google откроет нужный аккаунт, если их несколько.
        var id = Uri.UnescapeDataString(GoogleId().Match(link.AbsolutePath).Groups[1].Value);
        var account = id.Contains('@') && !id.EndsWith("calendar.google.com", StringComparison.OrdinalIgnoreCase) ? $"?authuser={Uri.EscapeDataString(id)}" : "";
        return new($"https://{link.Host}/calendar/r/day/{day.Year}/{day.Month}/{day.Day}{account}");
    }

    [GeneratedRegex(@"^(calendar|caldav)\.([\w-]+\.)*yandex\.[a-z.]+$", RegexOptions.IgnoreCase)]
    private static partial Regex YandexHost();

    [GeneratedRegex("/ical/([^/]+)/")]
    private static partial Regex GoogleId();
}
