namespace TaskbarClockWidget.Calendars;

/// <summary>Загружает события подключённых календарей и держит последние удачно загруженные. Работает в потоке окна.</summary>
public interface ICalendarMonitor
{
    /// <summary>Календари загрузились заново.</summary>
    event Action? Changed;

    /// <summary>Есть хотя бы один показанный календарь.</summary>
    bool HasShown { get; }

    /// <summary>Когда загружен самый старый из календарей; null — есть незагруженный.</summary>
    DateTime? LoadedAt { get; }

    /// <summary>Загружены ли показанные календари.</summary>
    CalendarStatus Status { get; }

    /// <summary>Обновлять календари по расписанию, пока работает программа.</summary>
    Task RunAsync();

    /// <summary>Загрузить все календари заново. Если загрузка уже идёт, она повторится сразу после текущей.</summary>
    Task RefreshAsync();

    /// <summary>Обновить, не дожидаясь. Если загрузка уже идёт — ничего не делает: частые клики не должны множить запросы.</summary>
    void RefreshIfIdle();

    /// <summary>Загрузить и разобрать календарь по ссылке, например чтобы проверить её перед подключением.</summary>
    /// <exception cref="CalendarLoadException">Календарь не загрузился.</exception>
    Task<CalendarFeed> LoadAsync(Uri link);

    /// <summary>
    /// События показанных календарей в днях с <paramref name="from"/> по <paramref name="to"/>, не включая последний.
    /// Считаются в фоне: на большом календаре это не мгновенно, а поток окна занимать нельзя.
    /// </summary>
    Task<List<(CalendarSource Source, CalendarEntry Entry)>> GetEntriesAsync(DateTime from, DateTime to, TimeZoneInfo zone);

    /// <summary>Событие для плашки на сегодня и завтра, время — в поясе компьютера. Отдаёт посчитанное заранее.</summary>
    NextEvent? GetNextEvent(DateTime now);

    /// <summary>Что не так с показанными календарями, по строке на календарь.</summary>
    List<string> GetProblems();
}
