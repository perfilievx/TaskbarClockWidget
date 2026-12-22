using System.Net.Http;
using NUnit.Framework;
using TaskbarClockWidget.Calendars;

namespace TaskbarClockWidget.Tests.Calendars;

[TestFixture]
public class CalendarMonitorTests
{
    private static readonly Uri WorkLink = new("https://calendar.google.com/calendar/ical/work%40example.com/private-1/basic.ics");
    private static readonly Uri HomeLink = new("https://calendar.yandex.ru/export/ics.xml?private_token=home");

    [Test]
    public async Task RefreshAsync_CalendarLoaded_NextEventIsReadyAndChangedIsRaised()
    {
        var settings = NewSettings(WorkLink);
        var monitor = new CalendarMonitor(settings, _ => Task.FromResult(Soon("Sync")));
        var raised = 0;
        monitor.Changed += () => raised++;

        await monitor.RefreshAsync();

        Assert.Multiple(() =>
        {
            Assert.That(monitor.GetNextEvent(DateTime.Now)?.Entry.Title, Is.EqualTo("Sync"));
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(monitor.LoadedAt, Is.Not.Null);
            Assert.That(monitor.GetProblems(), Is.Empty);
        });
    }

    [Test]
    public async Task RefreshAsync_DownloadFailsAfterSuccess_KeepsEventsAndReportsProblem()
    {
        var settings = NewSettings(WorkLink);
        var isOffline = false;
        var monitor = new CalendarMonitor(settings, _ => isOffline ? throw new HttpRequestException("offline") : Task.FromResult(Soon("Sync")));
        await monitor.RefreshAsync();

        isOffline = true;
        await monitor.RefreshAsync();

        Assert.Multiple(() =>
        {
            Assert.That(monitor.GetNextEvent(DateTime.Now)?.Entry.Title, Is.EqualTo("Sync"));
            Assert.That(monitor.GetProblems().Single(), Does.StartWith("Work: нет связи с сервером календаря. События на "));
        });
    }

    [Test]
    public async Task RefreshAsync_PageInsteadOfCalendar_ReportsProblem()
    {
        var monitor = new CalendarMonitor(NewSettings(WorkLink), _ => Task.FromResult("<html>Sign in</html>"));

        await monitor.RefreshAsync();

        Assert.That(monitor.GetProblems(), Is.EqualTo(new[] { "Work: по ссылке пришёл не календарь" }));
    }

    [Test]
    public async Task RefreshAsync_LinkEncryptedOnAnotherComputer_ReportsProblemWithoutDownload()
    {
        var settings = NewSettings();
        settings.Calendars.Add(new() { Name = "Work", EncryptedLink = "abc" });
        var downloads = 0;
        var monitor = new CalendarMonitor(settings, _ => Task.FromResult(Soon($"Sync {++downloads}")));

        await monitor.RefreshAsync();

        Assert.Multiple(() =>
        {
            Assert.That(monitor.GetProblems().Single(), Does.Contain("ссылка сохранена на другом компьютере"));
            Assert.That(downloads, Is.Zero);
        });
    }

    [Test]
    public async Task RefreshAsync_WhileLoading_RepeatsAfterCurrentLoadInsteadOfSecondOne()
    {
        var (downloads, server) = (0, new TaskCompletionSource<string>());
        var monitor = new CalendarMonitor(NewSettings(WorkLink), _ =>
        {
            downloads++;
            return server.Task;
        });

        var first = monitor.RefreshAsync();
        var second = monitor.RefreshAsync();
        var downloadsWhileLoading = downloads;
        server.SetResult(Soon("Sync"));
        await Task.WhenAll(first, second);

        Assert.Multiple(() =>
        {
            Assert.That(downloadsWhileLoading, Is.EqualTo(1));
            Assert.That(downloads, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task RefreshIfIdle_WhileLoading_DoesNothing()
    {
        var (downloads, server) = (0, new TaskCompletionSource<string>());
        var monitor = new CalendarMonitor(NewSettings(WorkLink), _ =>
        {
            downloads++;
            return server.Task;
        });

        var loading = monitor.RefreshAsync();
        monitor.RefreshIfIdle();
        server.SetResult(Soon("Sync"));
        await loading;

        Assert.That(downloads, Is.EqualTo(1));
    }

    [Test]
    public async Task GetEntriesAsync_HiddenCalendar_IsSkipped()
    {
        var settings = NewSettings(WorkLink, HomeLink);
        settings.Calendars[1].IsShown = false;
        var monitor = new CalendarMonitor(settings, link => Task.FromResult(Soon(link == WorkLink ? "Sync" : "Gym")));
        await monitor.RefreshAsync();

        var entries = await monitor.GetEntriesAsync(DateTime.Today, DateTime.Today.AddDays(2), TimeZoneInfo.Local);

        Assert.That(entries.Select(item => (item.Source.Name, item.Entry.Title)), Is.EqualTo(new[] { ("Work", "Sync") }));
    }

    [Test]
    public async Task GetNextEvent_CalendarHiddenAfterLoad_IsSkippedWithoutReload()
    {
        var settings = NewSettings(WorkLink);
        var monitor = new CalendarMonitor(settings, _ => Task.FromResult(Soon("Sync")));
        await monitor.RefreshAsync();

        settings.Calendars[0].IsShown = false;

        Assert.That(monitor.GetNextEvent(DateTime.Now), Is.Null);
    }

    [Test]
    public async Task Status_OneOfTwoCalendarsStillLoading_IsLoadingUntilEventsAreReady()
    {
        var home = new TaskCompletionSource<string>();
        var monitor = new CalendarMonitor(NewSettings(WorkLink, HomeLink), link => link == WorkLink ? Task.FromResult(Soon("Sync")) : home.Task);

        var before = monitor.Status;
        var loading = monitor.RefreshAsync();
        var during = monitor.Status;
        home.SetResult(Soon("Gym"));
        await loading;

        Assert.That((before, during, monitor.Status), Is.EqualTo((CalendarStatus.Loading, CalendarStatus.Loading, CalendarStatus.Ready)));
    }

    [Test]
    public async Task Status_NothingLoaded_IsFailedUntilFirstSuccess()
    {
        var isOffline = true;
        var monitor = new CalendarMonitor(NewSettings(WorkLink), _ => isOffline ? throw new HttpRequestException("offline") : Task.FromResult(Soon("Sync")));

        await monitor.RefreshAsync();
        var offline = monitor.Status;
        isOffline = false;
        await monitor.RefreshAsync();
        var online = monitor.Status;
        isOffline = true;
        await monitor.RefreshAsync();

        Assert.That((offline, online, monitor.Status), Is.EqualTo((CalendarStatus.Failed, CalendarStatus.Ready, CalendarStatus.Ready)));
    }

    /// <summary>Календарь с одним событием через полчаса.</summary>
    private static string Soon(string title)
    {
        var start = DateTime.UtcNow.AddMinutes(30);
        return Ical.Calendar(Ical.Event("a", start, start.AddMinutes(30), title));
    }

    private static Settings NewSettings(params Uri[] links)
    {
        var settings = Settings.Load(TestFolder.NewFile(".json"));
        string[] names = ["Work", "Home"];
        settings.Calendars.AddRange(links.Select((link, i) => new CalendarSource { Name = names[i], EncryptedLink = CalendarSource.Encrypt(link) }));
        return settings;
    }
}
