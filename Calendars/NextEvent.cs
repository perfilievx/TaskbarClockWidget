namespace TaskbarClockWidget.Calendars;

/// <summary>Событие для плашки: идущее сейчас или ближайшее.</summary>
/// <param name="OtherCount">Сколько ещё событий приходится на то же время.</param>
/// <param name="Brief">Коротко, когда начнётся или закончится: для узкой плашки на панели сбоку.</param>
public sealed record NextEvent(CalendarSource Source, CalendarEntry Entry, int OtherCount, bool IsRunning, bool IsSoon, string When, string Brief)
{
    private const int SoonMinutes = 10;

    /// <param name="entries">События сегодняшнего и завтрашнего дня.</param>
    public static NextEvent? Find(IEnumerable<(CalendarSource Source, CalendarEntry Entry)> entries, DateTime now)
    {
        // События длиной от суток — фон, а не встреча: иначе командировка закрыла бы собой все остальные.
        var timed = entries.Where(item => !item.Entry.IsAllDay && item.Entry.End - item.Entry.Start < TimeSpan.FromDays(1)).ToList();
        var starting = timed.Where(item => item.Entry.Start > now).GroupBy(item => item.Entry.Start).MinBy(group => group.Key)?.ToList();
        var minutes = starting == null ? int.MaxValue : (int)Math.Ceiling((starting[0].Entry.Start - now).TotalMinutes);
        var isSoon = minutes <= SoonMinutes;
        var running = timed.Where(item => item.Entry.Start <= now && item.Entry.End > now).OrderByDescending(item => item.Entry.Start).ToList();
        if (running.Count > 0 && !isSoon)
        {
            var (source, entry) = running[0];
            return new(source, entry, running.Count - 1, true, false, $"идёт до {entry.End:HH:mm}", $"до {entry.End:HH:mm}");
        }

        if (starting == null)
        {
            return null;
        }

        var (nextSource, nextEntry) = starting[0];
        if (nextEntry.Start.Date > now.Date && minutes > 60)
        {
            return new(nextSource, nextEntry, starting.Count - 1, false, isSoon, $"завтра в {nextEntry.Start:HH:mm}", "завтра");
        }

        var time = nextEntry.Start == nextEntry.End ? $"{nextEntry.Start:HH:mm}" : $"{nextEntry.Start:HH:mm}–{nextEntry.End:HH:mm}";
        return new(nextSource, nextEntry, starting.Count - 1, false, isSoon, $"{time} · через {GetLeft(minutes, "мин")}", GetLeft(minutes, ""));
    }

    /// <summary>Сколько осталось до начала.</summary>
    /// <param name="minuteUnit">Подпись минут после часов: в узкой плашке без неё.</param>
    private static string GetLeft(int minutes, string minuteUnit) => minutes switch
    {
        < 60 => $"{minutes} мин",
        >= 180 => $"{Math.Round(minutes / 60.0, MidpointRounding.AwayFromZero)} ч",
        _ when minutes % 60 == 0 => $"{minutes / 60} ч",
        _ => $"{minutes / 60} ч {minutes % 60} {minuteUnit}".TrimEnd(),
    };
}
