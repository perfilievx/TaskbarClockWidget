using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Devices;
using TaskbarClockWidget.Shell;
using static TaskbarClockWidget.Ui.UiText;

namespace TaskbarClockWidget.Ui;

/// <summary>Меню по правому клику на плашке и команды из него: все они меняют и сохраняют настройки.</summary>
public sealed class WidgetMenu(Settings settings, IDeviceMonitor devices, ICalendarMonitor calendars, ThemePalette palette)
{
    /// <summary>Где у пункта меню галочка: отступ и первая колонка шаблона пункта в PlateStyles.xaml.</summary>
    private const double CheckWidth = 6 + 22;

    private ContextMenu? menu;

    public bool IsOpen => this.menu is { IsOpen: true };

    /// <summary>Меню строится заново при каждом открытии: в нём текущие устройства, календари и настройки.</summary>
    /// <param name="edge">Меню открывается от панели в сторону экрана.</param>
    public void Open(UIElement target, TaskbarEdge edge)
    {
        var autostart = Autostart.IsEnabled;
        var placement = edge switch
        {
            TaskbarEdge.Top => PlacementMode.Bottom,
            TaskbarEdge.Left => PlacementMode.Right,
            TaskbarEdge.Right => PlacementMode.Left,
            _ => PlacementMode.Top,
        };

        // Меню стоит у панели, но напротив указателя мыши: плашек бывает много, и у их края оно оказалось бы далеко.
        var (x, y) = NativeWindow.GetCursor();
        var mouse = target.PointFromScreen(new Point(x, y));
        var place = edge is TaskbarEdge.Left or TaskbarEdge.Right
            ? new Rect(0, mouse.Y, target.RenderSize.Width, 1)
            : new Rect(mouse.X, 0, 1, target.RenderSize.Height);
        this.menu = new ContextMenu { PlacementTarget = target, Placement = placement, PlacementRectangle = place };
        palette.AttachTo(this.menu.Resources);

        this.menu.Items.Add(Section("Часы", () => settings.ShowClocks, show => this.Change(() => settings.ShowClocks = show), this.ZoneItems));
        this.menu.Items.Add(Section("Календари", () => settings.ShowNextEvent, show => this.Change(() => settings.ShowNextEvent = show), this.CalendarItems));
        this.menu.Items.Add(Section("Устройства", () => settings.ShowDevices, this.ShowDevices, this.DeviceItems));
        this.menu.Items.Add(new Separator());
        this.menu.Items.Add(Submenu("Тема", [this.ThemeItem("Как в системе", Theme.System), this.ThemeItem("Светлая", Theme.Light), this.ThemeItem("Тёмная", Theme.Dark)]));
        this.menu.Items.Add(Item("Запускать вместе с Windows", () => Autostart.Set(!autostart), autostart));
        this.menu.Items.Add(new Separator());
        this.menu.Items.Add(Item("Выход", Application.Current.Shutdown));
        this.menu.IsOpen = true;
    }

    public void Close()
    {
        if (this.menu != null)
        {
            this.menu.IsOpen = false;
        }
    }

    private static MenuItem Item(string title, Action click, bool isChecked = false, bool isEnabled = true)
    {
        // Одиночное подчёркивание WPF принимает за быструю клавишу.
        var item = new MenuItem { Header = title.Replace("_", "__"), IsChecked = isChecked, IsEnabled = isEnabled };
        item.Click += (_, _) => click();
        return item;
    }

    private static MenuItem Submenu(string title, IEnumerable<Control> items, bool isEnabled = true)
    {
        var menu = new MenuItem { Header = title, IsEnabled = isEnabled };
        foreach (var item in items)
        {
            menu.Items.Add(item);
        }

        return menu;
    }

    /// <summary>
    /// Раздел плашки. Плашка выключена — обычный пункт без вложенного меню, клик включает её.
    /// Включена — пункт с галочкой и вложенным меню; клик именно по галочке выключает плашку.
    /// Меню после этого не закрывается: пункт сразу перестраивается под новое состояние.
    /// </summary>
    private static MenuItem Section(string title, Func<bool> isShown, Action<bool> show, Func<List<Control>> items)
    {
        // Пункт меняется на месте, а не заменяется новым: при замене меню теряет мышь и закрывается.
        var section = new MenuItem { Header = title };
        void Apply()
        {
            section.Items.Clear();
            var isOn = isShown();
            (section.IsChecked, section.StaysOpenOnClick) = (isOn, !isOn);
            if (isOn)
            {
                items().ForEach(item => section.Items.Add(item));
            }
        }

        // Раздел выключили нажатием на галочку: отпускание той же кнопки не должно включить его обратно.
        var isTurnedOff = false;

        // Клик по выключенному разделу. Клики по пунктам вложенного меню тоже доходят сюда — их пропускаем.
        section.Click += (_, e) =>
        {
            if (e.OriginalSource != section || section.HasItems)
            {
                return;
            }

            if (isTurnedOff)
            {
                isTurnedOff = false;
                return;
            }

            show(true);
            Apply();
        };

        // Нажатие на галочку включённого раздела. Иначе оно открыло бы вложенное меню.
        section.PreviewMouseLeftButtonDown += (_, e) =>
        {
            isTurnedOff = false;
            if (section.HasItems && e.GetPosition(section).X < CheckWidth)
            {
                e.Handled = true;
                section.IsSubmenuOpen = false;
                show(false);
                Apply();
                isTurnedOff = true;
            }
        };

        Apply();
        return section;
    }

    /// <summary>Вопрос «Да / Нет»; по умолчанию «Нет», чтобы случайный Enter ничего не удалил.</summary>
    private static bool Confirm(string text, string title) =>
        MessageBox.Show(text, title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Change(Action change)
    {
        change();
        settings.Save();
    }

    private MenuItem ThemeItem(string title, Theme theme) => Item(title, () => this.Change(() => settings.Theme = theme), settings.Theme == theme);

    /// <summary>Вложенное меню включённых часов: первым — выключение плашки.</summary>
    private List<Control> ZoneItems()
    {
        List<Control> items = [Item("Показывать часы", () => this.Change(() => settings.ShowClocks = false), isChecked: true), new Separator()];
        items.AddRange(settings.Zones.Select(this.ZoneItem));
        if (settings.Zones.Count > 0)
        {
            items.Add(new Separator());
        }

        items.Add(Item("Добавить…", this.AddZone));
        return items;
    }

    /// <summary>Как у календаря: «Показывать» только прячет часы, «Удалить…» убирает пояс из списка.</summary>
    private MenuItem ZoneItem(Zone zone)
    {
        var item = Submenu(zone.Name.Replace("_", "__"), [
            Item("Показывать", () => this.Change(() => zone.IsShown = !zone.IsShown), zone.IsShown),
            Item("Удалить…", () => this.RemoveZone(zone))]);

        // Галочка у названия — видно, какие часы показаны, не открывая вложенное меню.
        item.IsChecked = zone.IsShown;
        return item;
    }

    private void RemoveZone(Zone zone)
    {
        if (Confirm($"Удалить часы «{zone.Name}»?{Environment.NewLine}{Environment.NewLine}Вернуть их можно через «Часы → Добавить…».", "Удаление часов"))
        {
            this.Change(() => settings.Zones.Remove(zone));
        }
    }

    /// <summary>Вложенное меню включённых календарей: первым — выключение плашки.</summary>
    private List<Control> CalendarItems()
    {
        List<Control> items = [Item("Показывать календари", () => this.Change(() => settings.ShowNextEvent = false), isChecked: true), new Separator()];
        items.AddRange(settings.Calendars.Select(this.CalendarItem));
        if (settings.Calendars.Count > 0)
        {
            var time = calendars.LoadedAt;
            items.Add(new Separator());
            items.Add(Item(time == null ? "Обновить события" : $"Обновить события (загружены в {time:HH:mm})", async () => await calendars.RefreshAsync()));
        }

        items.Add(Item("Добавить…", this.AddCalendar));
        return items;
    }

    private MenuItem CalendarItem(CalendarSource source)
    {
        var dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 1, 8, 0), Fill = source.GetBrush(), Opacity = source.IsShown ? 1 : 0.35 };
        var title = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, Text(source.Name, source.IsShown ? "Text" : "Dim", SystemFonts.MenuFontSize) } };
        var item = Submenu("", [
            Item("Показывать", () => this.Change(() => source.IsShown = !source.IsShown), source.IsShown),
            Item("Удалить…", () => this.RemoveCalendar(source))]);
        item.Header = title;
        return item;
    }

    /// <summary>Случайно удалённый календарь пришлось бы подключать заново, поэтому переспрашиваем.</summary>
    private void RemoveCalendar(CalendarSource source)
    {
        if (Confirm($"Удалить календарь «{source.Name}»?{Environment.NewLine}{Environment.NewLine}Чтобы вернуть его, ссылку придётся добавить заново.", "Удаление календаря"))
        {
            this.Change(() => settings.Calendars.Remove(source));
        }
    }

    /// <summary>Вложенное меню включённых устройств: первым — выключение плашки.</summary>
    private List<Control> DeviceItems()
    {
        var list = devices.Devices.Select(this.DeviceItem).ToList<Control>();
        return [
            Item("Показывать заряд устройств", () => this.ShowDevices(false), isChecked: true),
            Item("Обновить статус", async () => await devices.RefreshAsync()),
            new Separator(),
            .. list.Count > 0 ? list : [Item("Сопряжённых устройств нет", () => { }, isEnabled: false)],
            new Separator(),
            Item("Параметры Bluetooth", () => Browser.Open(new("ms-settings:bluetooth")))];
    }

    private MenuItem DeviceItem(Device device)
    {
        var current = settings.GetMode(device.Id);
        MenuItem Mode(string title, DeviceMode mode) => Item(title, () => this.Change(() => settings.DeviceModes[device.Id] = mode), mode == current);
        var items = new List<Control> { Mode("Показывать, когда на связи", DeviceMode.WhenConnected), Mode("Показывать всегда", DeviceMode.Always), Mode("Не показывать", DeviceMode.Never) };
        if (device.IsAudio && !device.IsConnected)
        {
            items.Add(new Separator());
            items.Add(Item("Подключить", async () => await devices.ConnectAsync(device)));
        }

        return Submenu(device.Name.Replace("_", "__"), items);
    }

    private async void ShowDevices(bool show)
    {
        this.Change(() => settings.ShowDevices = show);

        // Не ждём очередного опроса: до него плашка показывала бы старые данные.
        await devices.RefreshAsync();
    }

    private void AddZone()
    {
        var window = new ZoneWindow(palette);
        if (window.ShowDialog() == true)
        {
            this.Change(() =>
            {
                settings.Zones.RemoveAll(zone => zone.Id == window.Result!.Id);
                settings.Zones.Add(window.Result!);
            });
        }
    }

    private async void AddCalendar()
    {
        var window = new CalendarSourceWindow(palette, calendars, settings);
        if (window.ShowDialog() == true)
        {
            this.Change(() => settings.Calendars.Add(window.Result!));
            await calendars.RefreshAsync();
        }
    }
}
