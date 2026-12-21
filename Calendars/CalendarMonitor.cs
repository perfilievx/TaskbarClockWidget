using System.Net;
using System.Net.Http;

namespace TaskbarClockWidget.Calendars;

/// <inheritdoc/>
public sealed class CalendarMonitor(Settings settings, Func<Uri, Task<string>> download) : ICalendarMonitor
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    /// <summary>После сбоя повторяем раньше: при входе в Windows сеть появляется не сразу.</summary>
    private static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(1);

    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 50 * 1024 * 1024 };

    private readonly Dictionary<CalendarSource, State> states = [];
    private List<(CalendarSource Source, CalendarEntry Entry)> nearest = [];
    private DateTime? nearestDay;
    private Task? refreshing;

    /// <inheritdoc/>
    public event Action? Changed;

    /// <inheritdoc/>
    public bool HasShown => settings.Calendars.Exists(source => source.IsShown);

    /// <inheritdoc/>
    public DateTime? LoadedAt => settings.Calendars.Select(source => this.states.GetValueOrDefault(source)?.LoadedAt).OrderBy(time => time ?? DateTime.MinValue).FirstOrDefault();

    /// <summary>Скачать календарь по ссылке: настоящая загрузка для конструктора.</summary>
    public static Task<string> DownloadAsync(Uri link) => Client.GetStringAsync(link);

    /// <inheritdoc/>
    public async Task RunAsync()
    {
        while (true)
        {
            try
            {
                await this.RefreshAsync();
            }
            catch (Exception e)
            {
                // Один сбой не должен останавливать обновление навсегда.
                Log.Write("calendar refresh", e);
            }

            var hasErrors = settings.Calendars.Exists(source => this.states.GetValueOrDefault(source)?.Error != null);
            await Task.Delay(hasErrors ? RetryInterval : Interval);
        }
    }

    /// <inheritdoc/>
    public Task RefreshAsync() => this.refreshing = this.RefreshAllAsync();

    /// <inheritdoc/>
    public void RefreshIfIdle()
    {
        if (this.refreshing is not { IsCompleted: false })
        {
            _ = this.RefreshAsync();
        }
    }

    private async Task RefreshAllAsync()
    {
        await Task.WhenAll(settings.Calendars.ToList().Select(this.RefreshAsync));
        this.nearestDay = null;
        this.Changed?.Invoke();
    }

    /// <inheritdoc/>
    public async Task<CalendarFeed> LoadAsync(Uri link)
    {
        try
        {
            var text = await download(link);
            return await Task.Run(() => CalendarFeed.Parse(text));
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.Gone)
        {
            throw new CalendarLoadException("ссылка не работает, возможно, её сбросили", e);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
        {
            throw new CalendarLoadException("нет связи с сервером календаря", e);
        }
        catch (FormatException e)
        {
            throw new CalendarLoadException("по ссылке пришёл не календарь", e);
        }
    }

    /// <inheritdoc/>
    public List<(CalendarSource Source, CalendarEntry Entry)> GetEntries(DateTime from, DateTime to, TimeZoneInfo zone) =>
        this.GetEntries(settings.Calendars.Where(source => source.IsShown), from, to, zone);

    /// <inheritdoc/>
    public NextEvent? GetNextEvent(DateTime now)
    {
        // Плашка спрашивает дважды в секунду, а расчёт повторов по большому календарю не мгновенный.
        if (this.nearestDay != now.Date)
        {
            this.nearestDay = now.Date;
            this.nearest = this.GetEntries(settings.Calendars, now.Date, now.Date.AddDays(2), TimeZoneInfo.Local);
        }

        return NextEvent.Find(this.nearest.Where(item => item.Source.IsShown && settings.Calendars.Contains(item.Source)), now);
    }

    /// <inheritdoc/>
    public List<string> GetProblems() => settings.Calendars
        .Where(source => source.IsShown)
        .Select(source => (source.Name, State: this.states.GetValueOrDefault(source)))
        .Where(item => item.State?.Error != null)
        .Select(item => $"{item.Name}: {item.State!.Error}{(item.State.LoadedAt is { } time ? $". События на {time:HH:mm}" : "")}")
        .ToList();

    private List<(CalendarSource Source, CalendarEntry Entry)> GetEntries(IEnumerable<CalendarSource> sources, DateTime from, DateTime to, TimeZoneInfo zone) => sources
        .SelectMany(source => (this.states.GetValueOrDefault(source)?.Feed?.GetEntries(from, to, zone) ?? []).Select(entry => (source, entry)))
        .OrderBy(item => !item.entry.IsAllDay).ThenBy(item => item.entry.Start)
        .ToList();

    private async Task RefreshAsync(CalendarSource source)
    {
        try
        {
            var link = source.GetLink();
            if (link == null)
            {
                this.SetError(source, "ссылка сохранена на другом компьютере, добавь календарь заново");
                return;
            }

            this.states[source] = new(await this.LoadAsync(link), DateTime.Now, null);
        }
        catch (CalendarLoadException e)
        {
            this.SetError(source, e.Message);
        }
    }

    private void SetError(CalendarSource source, string error)
    {
        var last = this.states.GetValueOrDefault(source);
        this.states[source] = new(last?.Feed, last?.LoadedAt, error);
    }

    private sealed record State(CalendarFeed? Feed, DateTime? LoadedAt, string? Error);
}
