using System.Windows;
using System.Windows.Media;
using TaskbarClockWidget.Shell;

namespace TaskbarClockWidget.Ui;

/// <summary>
/// Цвета светлой и тёмной темы и стили подсказок и меню. Окна подключают их через <see cref="AttachTo"/> и берут цвета по ключу,
/// поэтому при смене темы перекрашиваются сразу все открытые окна.
/// </summary>
public sealed class ThemePalette
{
    private static readonly (string Key, string Light, string Dark)[] Brushes =
    [
        ("Plate", "#F7FAFD", "#2C3138"),
        ("Edge", "#9DB4CB", "#4B5560"),
        ("Separator", "#CFD8E2", "#4B5560"),
        ("Hover", "#E3EBF3", "#3D444D"),
        ("Text", "#1B1B1B", "#FFFFFF"),
        ("Dim", "#5A6572", "#AAB3BE"),
        ("Accent", "#0B62A8", "#6CB0FF"),
        ("Weekend", "#C0271D", "#FF9A90"),
        ("Case", "#6B7683", "#AAB3BE"),
        ("Soon", "#B45309", "#FFC56B"),
        ("SoonPlate", "#FFF4DC", "#43392A"),
        ("Good", "#1C7A3D", "#62C884"),
    ];

    private readonly Settings settings;
    private readonly ResourceDictionary colors = [];
    private readonly ResourceDictionary styles = new() { Source = new("/TaskbarClockWidget;component/Ui/PlateStyles.xaml", UriKind.Relative) };
    private bool? applied;

    public ThemePalette(Settings settings)
    {
        this.settings = settings;
        this.Update();
    }

    /// <summary>По настройке, а при «Как в системе» — как у панели задач.</summary>
    public bool IsLight => this.settings.Theme == Theme.System ? Taskbar.IsLight : this.settings.Theme == Theme.Light;

    /// <summary>Подключить цвета и стили к ресурсам окна или меню.</summary>
    public void AttachTo(ResourceDictionary resources)
    {
        resources.MergedDictionaries.Add(this.colors);
        resources.MergedDictionaries.Add(this.styles);
    }

    /// <summary>Перекрасить, если тема сменилась в настройках или в Windows.</summary>
    public void Update()
    {
        var isLight = this.IsLight;
        if (isLight == this.applied)
        {
            return;
        }

        this.applied = isLight;
        foreach (var (key, light, dark) in Brushes)
        {
            this.colors[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(isLight ? light : dark));
        }
    }
}
