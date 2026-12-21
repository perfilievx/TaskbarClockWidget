using NUnit.Framework;
using TaskbarClockWidget.Shell;

namespace TaskbarClockWidget.Tests.Shell;

[TestFixture]
public class LocalTimeZoneTests
{
    [Test]
    public void Read_Always_ReturnsZoneThatWindowsReportsToDotNet()
    {
        Assert.That(LocalTimeZone.Read(), Does.StartWith($"{TimeZoneInfo.Local.Id}|{-TimeZoneInfo.Local.BaseUtcOffset.TotalMinutes}|"));
    }

    [Test]
    public void Refresh_ZoneNotChanged_ReturnsFalse()
    {
        LocalTimeZone.Refresh();

        Assert.That(LocalTimeZone.Refresh(), Is.False);
    }
}
