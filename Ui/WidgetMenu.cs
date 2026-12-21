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
    private ContextMenu? menu;

    public bool IsOpen => this.menu is { IsOpen: true };

    /// <summary>Меню строится заново при каждом открытии: в нём текущие устройства, календари и настройки.</summary>
    /// <param name="edge">Меню открывается от панели в сторону экрана.</param>
    public void Open(UIElement target, TaskbarEdge edge)
    {
        var showDevices = settings.ShowDevices;
        var autostart = Autostart.IsEnabled;
        var deviceItems = devices.Devices.Select(this.DeviceItem).ToList();
        if (deviceItems.Count == 0)
        {
            deviceItems.Add(Item("Сопряжённых устройств нет", () => { }, isEnabled: false));
        }

        var placement = edge switch
        {
            TaskbarEdge.Top => PlacementMode.Bottom,
            TaskbarEdge.Left => PlacementMode.Right,
            TaskbarEdge.Right => PlacementMode.Left,
            _ => PlacementMode.Top,
        };
        this.menu = new ContextMenu { PlacementTarget = target, Placement = placement };
        palette.AttachTo(this.menu.Resources);
        this.menu.Items.Add(Item("Обновить устройства", async () => await devices.RefreshAsync(), isEnabled: showDevices));
        this.menu.Items.Add(new Separator());
        this.menu.Items.Add(Submenu("Часы", this.ZoneItems()));
        this.menu.Items.Add(Submenu("Календари", this.CalendarItems()));
        this.menu.Items.Add(Submenu("Устройства", deviceItems, showDevices));
        this.menu.Items.Add(Item("Показывать заряд устройств", this.ToggleDevices, showDevices));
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

    private void Change(Action change)
    {
        change();
        settings.Save();
    }

    private MenuItem ThemeItem(string title, Theme theme) => Item(title, () => this.Change(() => settings.Theme = theme), settings.Theme == theme);

    /// <summary>Галочка у пояса только прячет часы; совсем убрать пояс из списка — в «Удалить».</summary>
    private List<Control> ZoneItems()
    {
        var items = new List<Control>(settings.Zones.Select(zone => Item(zone.Name, () => this.Change(() => zone.IsShown = !zone.IsShown), zone.IsShown)));
        if (items.Count > 0)
        {
            items.Add(new Separator());
            items.Add(Submenu("Удалить", settings.Zones.Select(zone => Item(zone.Name, () => this.Change(() => settings.Zones.Remove(zone))))));
        }

        items.Add(Item("Добавить…", this.AddZone));
        return items;
    }

    private List<Control> CalendarItems()
    {
        var items = new List<Control>(settings.Calendars.Select(this.CalendarItem));
        if (items.Count > 0)
        {
            var time = calendars.LoadedAt;
            var showNext = settings.ShowNextEvent;
            items.Add(new Separator());
            items.Add(Item("Показывать предстоящее событие", () => this.Change(() => settings.ShowNextEvent = !showNext), showNext));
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

            // Случайно удалённый календарь пришлось бы подключать заново, поэтому переспрашиваем.
            Submenu("Удалить", [Item("Да, удалить", () => this.Change(() => settings.Calendars.Remove(source)))])]);
        item.Header = title;
        return item;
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

    private async void ToggleDevices()
    {
        this.Change(() => settings.ShowDevices = !settings.ShowDevices);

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
