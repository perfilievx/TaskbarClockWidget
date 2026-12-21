namespace TaskbarClockWidget.Calendars;

/// <summary>Событие в выбранном часовом поясе. У события на весь день конец — полночь следующего дня.</summary>
public sealed record CalendarEntry(string Title, DateTime Start, DateTime End, bool IsAllDay, Uri? VideoLink)
{
    public bool IsOn(DateTime day) => this.Start < day.AddDays(1) && (this.End > day || this.Start >= day);
}
