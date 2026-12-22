using System.Collections.Concurrent;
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

    private readonly ConcurrentDictionary<CalendarSource, State> states = [];
    private List<(CalendarSource Source, CalendarEntry Entry)> nearest = [];
    private HashSet<CalendarSource> nearestSources = [];
    private (DateTime Day, string Zone, TimeSpan Offset)? nearestKey;
    private int nearestNumber;
    private Task? refreshing;
    private bool isRefreshQueued;

    /// <inheritdoc/>
    public event Action? Changed;

    /// <inheritdoc/>
    public bool HasShown => settings.Calendars.Exists(source => source.IsShown);

    /// <inheritdoc/>
    public DateTime? LoadedAt => settings.Calendars.Select(source => this.states.GetValueOrDefault(source)?.LoadedAt).OrderBy(time => time ?? DateTime.MinValue).FirstOrDefault();

    /// <inheritdoc/>
    public CalendarStatus Status
    {
        get
        {
            var shown = settings.Calendars.Where(source => source.IsShown).Select(source => this.states.GetValueOrDefault(source)).ToList();

            // Загруженного мало: пока ближайшее событие не посчитано, плашке показать нечего.
            return settings.Calendars.Exists(source => source.IsShown && this.nearestSources.Contains(source)) ? CalendarStatus.Ready
                : shown.Count > 0 && shown.TrueForAll(state => state?.Error != null) ? CalendarStatus.Failed
                : CalendarStatus.Loading;
        }
    }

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
    public Task RefreshAsync()
    {
        // Две загрузки сразу перезаписывали бы результаты друг друга. Вторую не начинаем, а повторяем после первой:
        // иначе календарь, добавленный во время загрузки, остался бы без событий.
        if (this.refreshing is { IsCompleted: false })
        {
            this.isRefreshQueued = true;
            return this.refreshing;
        }

        return this.refreshing = this.RefreshUntilDoneAsync();
    }

    /// <inheritdoc/>
    public void RefreshIfIdle()
    {
        if (this.refreshing is not { IsCompleted: false })
        {
            _ = this.RefreshAsync();
        }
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
    public Task<List<(CalendarSource Source, CalendarEntry Entry)>> GetEntriesAsync(DateTime from, DateTime to, TimeZoneInfo zone)
    {
        var feeds = this.GetFeeds(settings.Calendars.Where(source => source.IsShown));
        return Task.Run(() => GetEntries(feeds, from, to, zone));
    }

    /// <inheritdoc/>
    public NextEvent? GetNextEvent(DateTime now)
    {
        // Плашка спрашивает дважды в секунду, поэтому отдаём посчитанное заранее.
        // Наступил новый день или сменился пояс Windows — пересчитываем в фоне, а пока годится прежний список.
        if (this.nearestKey != GetKey(now))
        {
            _ = this.UpdateNearestSafelyAsync(now);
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

    private static (DateTime Day, string Zone, TimeSpan Offset) GetKey(DateTime now) => (now.Date, TimeZoneInfo.Local.Id, TimeZoneInfo.Local.GetUtcOffset(now));

    /// <summary>Расчёт повторов по большому календарю не мгновенный, поэтому вызывается только из фоновых потоков.</summary>
    private static List<(CalendarSource Source, CalendarEntry Entry)> GetEntries(List<(CalendarSource Source, CalendarFeed Feed)> feeds, DateTime from, DateTime to, TimeZoneInfo zone) => feeds
        .SelectMany(item => item.Feed.GetEntries(from, to, zone).Select(entry => (item.Source, entry)))
        .OrderBy(item => !item.entry.IsAllDay).ThenBy(item => item.entry.Start)
        .ToList();

    private List<(CalendarSource Source, CalendarFeed Feed)> GetFeeds(IEnumerable<CalendarSource> sources) =>
        [.. sources.Select(source => (Source: source, this.states.GetValueOrDefault(source)?.Feed)).Where(item => item.Feed != null).Select(item => (item.Source, item.Feed!))];

    private async Task RefreshUntilDoneAsync()
    {
        do
        {
            this.isRefreshQueued = false;
            await Task.WhenAll(settings.Calendars.ToList().Select(this.RefreshAsync));
            foreach (var removed in this.states.Keys.Except(settings.Calendars).ToList())
            {
                this.states.TryRemove(removed, out _);
            }

            await this.UpdateNearestAsync(DateTime.Now);
            this.Changed?.Invoke();
        }
        while (this.isRefreshQueued);
    }

    /// <summary>События сегодняшнего и завтрашнего дня для плашки, время — в поясе компьютера.</summary>
    private async Task UpdateNearestAsync(DateTime now)
    {
        // Ключ ставим сразу: иначе каждый запрос плашки запускал бы ещё один расчёт.
        var key = GetKey(now);
        this.nearestKey = key;
        var number = ++this.nearestNumber;
        var (feeds, zone) = (this.GetFeeds(settings.Calendars), TimeZoneInfo.Local);
        var entries = await Task.Run(() => GetEntries(feeds, key.Day, key.Day.AddDays(2), zone));

        // Пока считали, мог начаться расчёт по более свежим календарям.
        if (number == this.nearestNumber)
        {
            this.nearest = entries;
            this.nearestSources = [.. feeds.Select(item => item.Source)];
        }
    }

    private async Task UpdateNearestSafelyAsync(DateTime now)
    {
        try
        {
            await this.UpdateNearestAsync(now);
        }
        catch (Exception e)
        {
            Log.Write("next event", e);
        }
    }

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
