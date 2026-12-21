using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace TaskbarClockWidget.Ui;

/// <summary>Надписи плашки и всплывающих окон.</summary>
public static class UiText
{
    public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    /// <param name="brush">Ключ цвета из <see cref="ThemePalette"/>.</param>
    public static TextBlock Text(string text, string brush = "Text", double size = 14)
    {
        var block = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    public static string Capitalize(string text) => char.ToUpper(text[0], Russian) + text[1..];
}
