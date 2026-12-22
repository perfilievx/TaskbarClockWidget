namespace TaskbarClockWidget.Calendars;

/// <summary>Загружены ли показанные календари: от этого зависит, что стоит на плашке встречи, пока встречи нет.</summary>
public enum CalendarStatus
{
    /// <summary>Хотя бы один показанный календарь загружен, и ближайшее событие посчитано.</summary>
    Ready,

    /// <summary>Ни один ещё не загружен, загрузка идёт или вот-вот начнётся.</summary>
    Loading,

    /// <summary>Ни один не загружен, и у каждого ошибка: программа повторит загрузку сама.</summary>
    Failed,
}
