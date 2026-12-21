using System.Text.RegularExpressions;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace TaskbarClockWidget.Calendars;

/// <summary>Загруженный календарь в формате iCal.</summary>
public sealed partial class CalendarFeed
{
    private readonly Calendar calendar;

    private CalendarFeed(Calendar calendar) => this.calendar = calendar;

    public string Name => this.calendar.Properties.Get<string>("X-WR-CALNAME")?.Trim() ?? "";

    /// <exception cref="FormatException">Это не календарь.</exception>
    public static CalendarFeed Parse(string text)
    {
        if (!text.TrimStart('﻿', ' ', '\r', '\n').StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
        {
            throw new FormatException("Not an iCal file");
        }

        try
        {
            var feed = new CalendarFeed(Calendar.Load(RemoveUnknownZones(text)) ?? throw new FormatException("Empty iCal file"));

            // Часть ошибок в файле видна только при расчёте событий: узнаём о них сразу, а не при открытии календаря.
            feed.GetEntries(DateTime.Today, DateTime.Today.AddMonths(1), TimeZoneInfo.Utc);
            return feed;
        }
        catch (Exception e) when (e is not FormatException)
        {
            // Библиотека бросает разные исключения, снаружи важно одно: файл не разобрать.
            throw new FormatException("Broken iCal file", e);
        }
    }

    /// <summary>События, которые попадают в дни с <paramref name="from"/> по <paramref name="to"/>, не включая последний.</summary>
    public List<CalendarEntry> GetEntries(DateTime from, DateTime to, TimeZoneInfo zone)
    {
        // Запас в сутки с обеих сторон: границы дня в разных поясах не совпадают.
        var start = new CalDateTime(DateTime.SpecifyKind(from.AddDays(-1), DateTimeKind.Utc));
        var end = DateTime.SpecifyKind(to.AddDays(1), DateTimeKind.Utc);
        return this.calendar.GetOccurrences<CalendarEvent>(start)
            .TakeWhile(occurrence => occurrence.Period.StartTime.AsUtc < end)
            .Where(occurrence => !IsCancelled((CalendarEvent)occurrence.Source))
            .Select(occurrence => ToEntry(occurrence, zone))
            .Where(entry => entry.Start < to && (entry.End > from || entry.Start >= from))
            .OrderBy(entry => !entry.IsAllDay).ThenBy(entry => entry.Start).ThenBy(entry => entry.Title)
            .ToList();
    }

    /// <summary>Убирает незнакомые часовые пояса: время таких событий показываем как написано, иначе не открылся бы весь календарь.</summary>
    private static string RemoveUnknownZones(string text)
    {
        var unknown = ZoneParameter().Matches(text).Select(match => match.Value).Distinct().Where(parameter => !IsKnownZone(parameter[";TZID=".Length..].Trim('"')));
        return unknown.ToList().Aggregate(text, (result, parameter) => result.Replace(parameter, ""));
    }

    private static bool IsKnownZone(string id)
    {
        try
        {
            _ = new CalDateTime(2026, 1, 1, 0, 0, 0, id).AsUtc;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsCancelled(CalendarEvent item) => string.Equals(item.Status, EventStatus.Cancelled, StringComparison.OrdinalIgnoreCase);

    private static CalendarEntry ToEntry(Occurrence occurrence, TimeZoneInfo zone)
    {
        var item = (CalendarEvent)occurrence.Source;
        var start = occurrence.Period.StartTime;
        var end = occurrence.Period.EffectiveEndTime ?? start;
        var title = string.IsNullOrWhiteSpace(item.Summary) ? "(без названия)" : item.Summary.Trim();
        return new(title, ToZone(start, zone), ToZone(end, zone), !start.HasTime, FindVideoLink(item));
    }

    /// <summary>Дата без времени и время без пояса от пояса не зависят.</summary>
    private static DateTime ToZone(CalDateTime time, TimeZoneInfo zone) =>
        !time.HasTime || time.IsFloating ? time.Value : TimeZoneInfo.ConvertTimeFromUtc(time.AsUtc, zone);

    /// <summary>Google Meet лежит в отдельном поле, остальные сервисы — в месте, описании или своих полях «X-…».</summary>
    private static Uri? FindVideoLink(CalendarEvent item)
    {
        string?[] sources = [item.Properties.Get<string>("X-GOOGLE-CONFERENCE"), item.Location, item.Url?.ToString(), item.Description, .. item.Properties.Where(property => property.Name.StartsWith("X-", StringComparison.OrdinalIgnoreCase)).Select(property => property.Value?.ToString())];
        var link = sources.Select(text => VideoLink().Match(text ?? "")).FirstOrDefault(match => match.Success)?.Value;
        return Uri.TryCreate(link?.Replace("&amp;", "&"), UriKind.Absolute, out var uri) ? uri : null;
    }

    [GeneratedRegex(@";TZID=(""[^""\r\n]*""|[^:;\r\n]+)(?=[:;])")]
    private static partial Regex ZoneParameter();

    [GeneratedRegex(@"https://(meet\.google\.com|([\w-]+\.)*zoom\.us|teams\.microsoft\.com|teams\.live\.com|telemost\.yandex\.(ru|com)|telemost\.360\.yandex\.ru|([\w-]+\.)*ktalk\.ru|([\w-]+\.)*webex\.com|meet\.jit\.si)/[^\s""'<>\\]+", RegexOptions.IgnoreCase)]
    private static partial Regex VideoLink();
}
