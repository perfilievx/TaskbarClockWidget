using System.Windows.Media;

namespace TaskbarClockWidget.Ui;

/// <summary>Цвета календарей: точки, полоски и плашка события.</summary>
public static class CalendarColors
{
    private static readonly string[] Palette = ["#4285F4", "#10B981", "#F59E0B", "#A855F7", "#EF4444", "#14B8A6", "#EC4899", "#84CC16"];

    public static string GetFree(IEnumerable<CalendarSource> sources)
    {
        var used = sources.Select(source => source.Color).ToList();
        return Palette.MinBy(color => used.Count(item => item == color))!;
    }

    public static Brush GetBrush(this CalendarSource source)
    {
        try
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(source.Color));
        }
        catch (FormatException)
        {
            // Цвет могли поправить в файле настроек вручную.
            return Brushes.Gray;
        }
    }
}
