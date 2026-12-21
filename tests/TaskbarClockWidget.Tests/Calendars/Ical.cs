namespace TaskbarClockWidget.Tests.Calendars;

/// <summary>Текст календаря iCal для тестов. Время событий — UTC.</summary>
public static class Ical
{
    public static string Calendar(string events, string name = "Test") =>
        $"BEGIN:VCALENDAR\r\nPRODID:-//tests//EN\r\nVERSION:2.0\r\nX-WR-CALNAME:{name}\r\n{events}END:VCALENDAR\r\n";

    /// <param name="extra">Дополнительные строки события, каждая с переводом строки в конце.</param>
    public static string Event(string id, DateTime start, DateTime end, string title, string extra = "") =>
        $"BEGIN:VEVENT\r\nUID:{id}\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:{start:yyyyMMdd'T'HHmmss'Z'}\r\nDTEND:{end:yyyyMMdd'T'HHmmss'Z'}\r\nSUMMARY:{title}\r\n{extra}END:VEVENT\r\n";

    public static string AllDay(string id, DateTime start, DateTime end, string title) =>
        $"BEGIN:VEVENT\r\nUID:{id}\r\nDTSTAMP:20260101T000000Z\r\nDTSTART;VALUE=DATE:{start:yyyyMMdd}\r\nDTEND;VALUE=DATE:{end:yyyyMMdd}\r\nSUMMARY:{title}\r\nEND:VEVENT\r\n";
}
