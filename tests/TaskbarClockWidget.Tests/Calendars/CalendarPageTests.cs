using NUnit.Framework;
using TaskbarClockWidget.Calendars;

namespace TaskbarClockWidget.Tests.Calendars;

[TestFixture]
public class CalendarPageTests
{
    private static readonly DateTime Day = new(2026, 12, 2);

    [Test]
    public void Find_GoogleMainCalendar_OpensDayInOwnerAccount()
    {
        var page = CalendarPage.Find(new("https://calendar.google.com/calendar/ical/ivan%40gmail.com/private-1/basic.ics"), Day);

        Assert.That(page, Is.EqualTo(new Uri("https://calendar.google.com/calendar/r/day/2026/12/2?authuser=ivan%40gmail.com")));
    }

    [Test]
    public void Find_GoogleSecondaryCalendar_OpensDayWithoutAccount()
    {
        var page = CalendarPage.Find(new("https://calendar.google.com/calendar/ical/abc123%40group.calendar.google.com/private-1/basic.ics"), Day);

        Assert.That(page, Is.EqualTo(new Uri("https://calendar.google.com/calendar/r/day/2026/12/2")));
    }

    [Test]
    public void Find_YandexCalendar_OpensDay()
    {
        var page = CalendarPage.Find(new("https://calendar.yandex.ru/export/ics.xml?private_token=abc"), Day);

        Assert.That(page, Is.EqualTo(new Uri("https://calendar.yandex.ru/day?show_date=2026-12-02")));
    }

    [Test]
    public void Find_UnknownService_ReturnsNull()
    {
        Assert.That(CalendarPage.Find(new("https://outlook.office365.com/owa/calendar/abc/calendar.ics"), Day), Is.Null);
    }
}
