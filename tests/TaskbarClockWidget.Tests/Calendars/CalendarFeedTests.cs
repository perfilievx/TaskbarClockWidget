using NUnit.Framework;
using TaskbarClockWidget.Calendars;

namespace TaskbarClockWidget.Tests.Calendars;

[TestFixture]
public class CalendarFeedTests
{
    private static readonly DateTime Day = new(2026, 5, 20);

    [TestCase("<html><body>Sign in</body></html>")]
    [TestCase("")]
    public void Parse_NotCalendar_ThrowsFormatException(string text)
    {
        Assert.That(() => CalendarFeed.Parse(text), Throws.TypeOf<FormatException>());
    }

    [Test]
    public void Parse_CalendarWithName_ReadsName()
    {
        var feed = CalendarFeed.Parse(Ical.Calendar("", name: "Team"));

        Assert.That(feed.Name, Is.EqualTo("Team"));
    }

    [Test]
    public void GetEntries_TimedEvent_ConvertsToRequestedZone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("plus3", TimeSpan.FromHours(3), "plus3", "plus3");
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.Event("a", Day.AddHours(9), Day.AddHours(10), "Sync")));

        var entry = feed.GetEntries(Day, Day.AddDays(1), zone).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Title, Is.EqualTo("Sync"));
            Assert.That(entry.Start, Is.EqualTo(Day.AddHours(12)));
            Assert.That(entry.End, Is.EqualTo(Day.AddHours(13)));
            Assert.That(entry.IsAllDay, Is.False);
        });
    }

    [Test]
    public void GetEntries_AllDayEvent_CoversWholeDayInAnyZone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("plus3", TimeSpan.FromHours(3), "plus3", "plus3");
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.AllDay("a", Day, Day.AddDays(1), "Holiday")));

        var entry = feed.GetEntries(Day, Day.AddDays(1), zone).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.IsAllDay, Is.True);
            Assert.That(entry.Start, Is.EqualTo(Day));
            Assert.That(entry.End, Is.EqualTo(Day.AddDays(1)));
            Assert.That(feed.GetEntries(Day.AddDays(1), Day.AddDays(2), zone), Is.Empty);
        });
    }

    [Test]
    public void GetEntries_EventsStartedBeforeRequestedDay_AreShownWhileTheyLast()
    {
        var feed = CalendarFeed.Parse(Ical.Calendar(
            Ical.AllDay("vacation", Day.AddDays(-5), Day.AddDays(5), "Vacation")
            + Ical.Event("trip", Day.AddDays(-3).AddHours(10), Day.AddDays(2).AddHours(18), "Trip")
            + Ical.Event("night", Day.AddDays(-1).AddHours(22), Day.AddHours(2), "Night shift")));

        var today = feed.GetEntries(Day, Day.AddDays(1), TimeZoneInfo.Utc).Select(entry => entry.Title);
        var tomorrow = feed.GetEntries(Day.AddDays(1), Day.AddDays(2), TimeZoneInfo.Utc).Select(entry => entry.Title);

        Assert.Multiple(() =>
        {
            Assert.That(today, Is.EqualTo(new[] { "Vacation", "Trip", "Night shift" }));
            Assert.That(tomorrow, Is.EqualTo(new[] { "Vacation", "Trip" }));
        });
    }

    [Test]
    public void GetEntries_WeeklyEvent_RepeatsOnItsDays()
    {
        // 20 мая 2026 — среда.
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.Event("a", Day.AddHours(9), Day.AddHours(10), "Standup", "RRULE:FREQ=WEEKLY;BYDAY=MO,WE,FR\r\n")));

        var days = feed.GetEntries(Day, Day.AddDays(7), TimeZoneInfo.Utc).Select(entry => entry.Start.DayOfWeek);

        Assert.That(days, Is.EqualTo(new[] { DayOfWeek.Wednesday, DayOfWeek.Friday, DayOfWeek.Monday }));
    }

    [Test]
    public void GetEntries_CancelledEvent_IsSkipped()
    {
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.Event("a", Day.AddHours(9), Day.AddHours(10), "Cancelled", "STATUS:CANCELLED\r\n")));

        Assert.That(feed.GetEntries(Day, Day.AddDays(1), TimeZoneInfo.Utc), Is.Empty);
    }

    [Test]
    public void GetEntries_EventWithoutTitle_GetsPlaceholder()
    {
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.Event("a", Day.AddHours(9), Day.AddHours(10), "")));

        Assert.That(feed.GetEntries(Day, Day.AddDays(1), TimeZoneInfo.Utc).Single().Title, Is.EqualTo("(без названия)"));
    }

    [Test]
    public void GetEntries_UnknownTimeZone_KeepsTimeAsWritten()
    {
        var text = Ical.Calendar("BEGIN:VEVENT\r\nUID:a\r\nDTSTAMP:20260101T000000Z\r\nDTSTART;TZID=Custom Office Zone:20260520T100000\r\nDTEND;TZID=Custom Office Zone:20260520T110000\r\nSUMMARY:Sync\r\nEND:VEVENT\r\n");

        var entry = CalendarFeed.Parse(text).GetEntries(Day, Day.AddDays(1), TimeZoneInfo.Utc).Single();

        Assert.That(entry.Start, Is.EqualTo(Day.AddHours(10)));
    }

    [TestCase("X-GOOGLE-CONFERENCE:https://meet.google.com/abc-defg-hij", "https://meet.google.com/abc-defg-hij")]
    [TestCase("LOCATION:https://zoom.us/j/123456?pwd=abc", "https://zoom.us/j/123456?pwd=abc")]
    [TestCase("DESCRIPTION:<a href=\"https://telemost.yandex.ru/j/777\">link</a>", "https://telemost.yandex.ru/j/777")]
    [TestCase("DESCRIPTION:Join: https://zoom.us/j/123456.", "https://zoom.us/j/123456")]
    [TestCase("DESCRIPTION:Meeting (https://meet.google.com/abc-defg-hij)\\, do not be late", "https://meet.google.com/abc-defg-hij")]
    [TestCase("DESCRIPTION:https://teams.microsoft.com/l/meetup-join/19%3ameeting?context=%7b%7d&amp;x=1", "https://teams.microsoft.com/l/meetup-join/19%3ameeting?context=%7b%7d&x=1")]
    public void GetEntries_EventWithMeetingLink_FindsLink(string property, string expected)
    {
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.Event("a", Day.AddHours(9), Day.AddHours(10), "Sync", property + "\r\n")));

        Assert.That(feed.GetEntries(Day, Day.AddDays(1), TimeZoneInfo.Utc).Single().VideoLink, Is.EqualTo(new Uri(expected)));
    }

    [TestCase("DESCRIPTION:Docs: https://example.com/meeting/123")]
    [TestCase("DESCRIPTION:No link here")]
    public void GetEntries_EventWithoutMeetingLink_HasNoLink(string property)
    {
        var feed = CalendarFeed.Parse(Ical.Calendar(Ical.Event("a", Day.AddHours(9), Day.AddHours(10), "Sync", property + "\r\n")));

        Assert.That(feed.GetEntries(Day, Day.AddDays(1), TimeZoneInfo.Utc).Single().VideoLink, Is.Null);
    }
}
