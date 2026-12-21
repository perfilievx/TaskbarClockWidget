namespace TaskbarClockWidget.Calendars;

/// <summary>Календарь не загрузился; текст ошибки — для пользователя.</summary>
public sealed class CalendarLoadException(string message, Exception inner) : Exception(message, inner);
