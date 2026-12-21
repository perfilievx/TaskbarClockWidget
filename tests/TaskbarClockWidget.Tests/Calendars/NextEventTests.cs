using NUnit.Framework;
using TaskbarClockWidget.Calendars;

namespace TaskbarClockWidget.Tests.Calendars;

[TestFixture]
public class NextEventTests
{
    private static readonly DateTime Now = new(2026, 5, 20, 12, 0, 0);
    private static readonly CalendarSource Source = new() { Name = "Work" };

    [Test]
    public void Find_NoEvents_ReturnsNull()
    {
        Assert.That(NextEvent.Find([], Now), Is.Null);
    }

    [Test]
    public void Find_EventLaterToday_ShowsTimeAndMinutesLeft()
    {
        var next = NextEvent.Find([Event("Sync", Now.AddMinutes(25), 30)], Now)!;

        Assert.Multiple(() =>
        {
            Assert.That(next.Entry.Title, Is.EqualTo("Sync"));
            Assert.That(next.IsRunning, Is.False);
            Assert.That(next.IsSoon, Is.False);
            Assert.That(next.When, Is.EqualTo("12:25–12:55 · через 25 мин"));
            Assert.That(next.Brief, Is.EqualTo("25 мин"));
        });
    }

    [TestCase(10, true)]
    [TestCase(11, false)]
    public void Find_EventStartsWithinTenMinutes_IsSoon(int minutes, bool expected)
    {
        var next = NextEvent.Find([Event("Sync", Now.AddMinutes(minutes), 30)], Now)!;

        Assert.That(next.IsSoon, Is.EqualTo(expected));
    }

    [Test]
    public void Find_RunningEventAndNextIsFar_ShowsRunning()
    {
        var next = NextEvent.Find([Event("Running", Now.AddMinutes(-20), 60), Event("Later", Now.AddHours(2), 30)], Now)!;

        Assert.Multiple(() =>
        {
            Assert.That(next.Entry.Title, Is.EqualTo("Running"));
            Assert.That(next.IsRunning, Is.True);
            Assert.That(next.When, Is.EqualTo("идёт до 12:40"));
            Assert.That(next.Brief, Is.EqualTo("до 12:40"));
        });
    }

    [Test]
    public void Find_RunningEventAndNextIsSoon_ShowsNext()
    {
        var next = NextEvent.Find([Event("Running", Now.AddMinutes(-20), 60), Event("Soon", Now.AddMinutes(5), 30)], Now)!;

        Assert.Multiple(() =>
        {
            Assert.That(next.Entry.Title, Is.EqualTo("Soon"));
            Assert.That(next.IsRunning, Is.False);
        });
    }

    [Test]
    public void Find_EventTomorrow_SaysTomorrow()
    {
        var next = NextEvent.Find([Event("Standup", Now.Date.AddDays(1).AddHours(10), 15)], Now)!;

        Assert.Multiple(() =>
        {
            Assert.That(next.When, Is.EqualTo("завтра в 10:00"));
            Assert.That(next.Brief, Is.EqualTo("завтра"));
        });
    }

    [Test]
    public void Find_EventJustAfterMidnight_CountsMinutesNotTomorrow()
    {
        var late = Now.Date.AddHours(23).AddMinutes(30);

        var next = NextEvent.Find([Event("Night", Now.Date.AddDays(1).AddMinutes(10), 30)], late)!;

        Assert.That(next.When, Is.EqualTo("00:10–00:40 · через 40 мин"));
    }

    [Test]
    public void Find_AllDayAndMultiDayEvents_AreIgnored()
    {
        var allDay = (Source, new CalendarEntry("Holiday", Now.Date, Now.Date.AddDays(1), true, null));
        var trip = (Source, new CalendarEntry("Trip", Now.AddHours(-5), Now.AddDays(2), false, null));

        Assert.That(NextEvent.Find([allDay, trip], Now), Is.Null);
    }

    [Test]
    public void Find_TwoEventsAtSameTime_CountsTheOther()
    {
        var next = NextEvent.Find([Event("A", Now.AddMinutes(30), 30), Event("B", Now.AddMinutes(30), 60)], Now)!;

        Assert.That(next.OtherCount, Is.EqualTo(1));
    }

    [TestCase(90, "1 ч 30 мин", "1 ч 30")]
    [TestCase(120, "2 ч", "2 ч")]
    [TestCase(200, "3 ч", "3 ч")]
    public void Find_EventInHours_RoundsTimeLeft(int minutes, string expectedLeft, string expectedBrief)
    {
        var next = NextEvent.Find([Event("Sync", Now.AddMinutes(minutes), 30)], Now)!;

        Assert.Multiple(() =>
        {
            Assert.That(next.When, Does.EndWith($"через {expectedLeft}"));
            Assert.That(next.Brief, Is.EqualTo(expectedBrief));
        });
    }

    private static (CalendarSource Source, CalendarEntry Entry) Event(string title, DateTime start, int minutes) =>
        (Source, new CalendarEntry(title, start, start.AddMinutes(minutes), false, null));
}
