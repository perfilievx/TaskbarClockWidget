using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Devices;
using TaskbarClockWidget.Shell;
using static TaskbarClockWidget.Ui.UiText;

namespace TaskbarClockWidget.Ui;

/// <summary>Плашки на панели задач: устройства, ближайшее событие и часы. Открывает меню и всплывающие окна.</summary>
public partial class WidgetWindow : Window
{
    private const int Indent = 4;

    private readonly IDeviceMonitor monitor;
    private readonly ICalendarMonitor calendars;
    private readonly Settings settings;
    private readonly ThemePalette palette;
    private readonly WidgetMenu menu;
    private readonly Taskbar taskbar = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private PopupWindow? popup;
    private NextEvent? nextEvent;
    private IntPtr owner;
    private TaskbarEdge? edge;
    private bool isVertical;
    private bool isDiscarded;
    private string rendered = "";

    public WidgetWindow(IDeviceMonitor monitor, ICalendarMonitor calendars, Settings settings, ThemePalette palette)
    {
        this.InitializeComponent();
        this.monitor = monitor;
        this.calendars = calendars;
        this.settings = settings;
        this.palette = palette;
        this.menu = new(settings, monitor, calendars, palette);
        palette.AttachTo(this.Resources);

        this.timer.Tick += (_, _) => this.Update();
        this.SizeChanged += (_, _) => this.Place();
        this.DevicePlate.MouseLeftButtonUp += async (_, _) => await this.monitor.RefreshAsync();
        this.EventPlate.MouseLeftButtonUp += (_, _) => this.ToggleEventList();
        foreach (var button in new[] { this.VideoButton, this.NarrowVideoButton })
        {
            button.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Browser.Open(this.nextEvent!.Entry.VideoLink!);
            };
        }

        this.MouseRightButtonUp += (_, _) => this.OpenMenu();
        this.Render();
    }

    private IntPtr Handle => new WindowInteropHelper(this).Handle;

    public void Start()
    {
        this.Show();
        this.monitor.Changed += this.Update;
        this.calendars.Changed += this.Update;
        this.settings.Changed += this.Update;
        this.Update();
        this.timer.Start();
    }

    /// <summary>Закрыть окно, которое не удалось запустить: обычное закрытие плашке запрещено.</summary>
    public void Discard()
    {
        this.isDiscarded = true;
        this.Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        NativeWindow.MakeToolWindowNoActivate(this.Handle);
    }

    protected override void OnClosing(CancelEventArgs e) => e.Cancel = !this.isDiscarded;

    protected override void OnClosed(EventArgs e)
    {
        this.timer.Stop();
        this.monitor.Changed -= this.Update;
        this.calendars.Changed -= this.Update;
        this.settings.Changed -= this.Update;
        base.OnClosed(e);
    }

    private static string KindName(DeviceKind kind) => kind switch
    {
        DeviceKind.Keyboard => "Клавиатура",
        DeviceKind.Mouse => "Мышь",
        DeviceKind.Headphones => "Наушники",
        DeviceKind.Speaker => "Колонка",
        _ => "Устройство",
    };

    /// <summary>«Москва» → «МОС»: подпись пояса для узкой плашки.</summary>
    private static string ShortName(string name) => name.Length <= 4 ? name : name[..3].ToUpper(Russian);

    private void Update()
    {
        // После смены пояса Windows время событий и «сегодня» считались бы по старому до перезапуска.
        LocalTimeZone.Refresh();
        this.palette.Update();
        var isVisible = this.taskbar.Update();
        if (isVisible && this.taskbar.Edge != this.edge)
        {
            this.ApplyLayout(this.taskbar.Edge);
        }

        this.Render();
        if (isVisible)
        {
            this.AttachToTaskbar();
            this.Place();
        }

        this.Visibility = isVisible ? Visibility.Visible : Visibility.Hidden;
    }

    /// <summary>Панель снизу или сверху — плашки в строку, сбоку — столбиком шириной с панель.</summary>
    private void ApplyLayout(TaskbarEdge edge)
    {
        // Окно и меню стояли у прежнего места панели.
        if (this.popup is { IsOpen: true })
        {
            this.popup.Close();
        }

        this.menu.Close();

        this.edge = edge;
        this.isVertical = Taskbar.IsSide(edge);
        var orientation = this.isVertical ? Orientation.Vertical : Orientation.Horizontal;
        (this.Plates.Orientation, this.DeviceItems.Orientation, this.ClockItems.Orientation) = (orientation, orientation, orientation);
        var gap = this.isVertical ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 2, 0);
        (this.DevicePlate.Margin, this.EventPlate.Margin) = (gap, gap);
        this.EventWide.Visibility = this.isVertical ? Visibility.Collapsed : Visibility.Visible;
        this.EventNarrow.Visibility = this.isVertical ? Visibility.Visible : Visibility.Collapsed;
        this.SizeToContent = this.isVertical ? SizeToContent.Height : SizeToContent.Width;
        this.rendered = "";
    }

    /// <summary>Активная панель задач сама поднимается над чужими окнами; выше неё всегда только окна, которыми она владеет.</summary>
    private void AttachToTaskbar()
    {
        if (this.owner != this.taskbar.Handle)
        {
            this.owner = this.taskbar.Handle;
            NativeWindow.SetOwner(this.Handle, this.owner);
        }
    }

    private void Render()
    {
        var devices = this.monitor.Shown.ToList();
        var clocks = this.settings.Zones.Where(zone => this.settings.ShowClocks && zone.IsShown)
            .Select(zone => (zone.Name, zone.Id, Time: TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, zone.Id))).ToList();
        var isEmpty = this.settings.ShowDevices && this.monitor.HasRead && this.monitor.Message == null && devices.Count == 0;
        var emptyText = !isEmpty ? null : this.monitor.Devices.Any(device => device.IsConnected)
            ? "У подключённых устройств неизвестен заряд или выключен показ в меню"
            : "Беспроводные устройства не обнаружены";
        var next = this.settings.ShowNextEvent ? this.calendars.GetNextEvent(DateTime.Now) : null;
        CalendarStatus? waiting = next == null && this.settings.ShowNextEvent && this.calendars.HasShown && this.calendars.Status != CalendarStatus.Ready
            ? this.calendars.Status : null;
        var problems = waiting == CalendarStatus.Failed ? string.Join(Environment.NewLine, this.calendars.GetProblems()) : null;
        var key = string.Join("|", [
            this.monitor.Message,
            emptyText,
            next?.ToString(),
            waiting?.ToString(),
            problems,
            .. devices.Select(device => device.ToString()),
            .. clocks.Select(clock => $"{clock.Name}:{clock.Time:yyyy-MM-dd HH:mm}")]);
        if (key == this.rendered)
        {
            return;
        }

        this.rendered = key;
        this.DeviceItems.Children.Clear();
        this.ClockItems.Children.Clear();
        if (this.monitor.Message != null)
        {
            // В узкую плашку текст не влезает — он в подсказке.
            this.AddItem(this.DeviceItems, this.isVertical ? this.monitor.Message : "Подождите", Text(this.isVertical ? "···" : this.monitor.Message, "Dim"));
        }

        if (emptyText != null)
        {
            this.AddItem(this.DeviceItems, emptyText, PlateIcons.NoDevices());
        }

        foreach (var device in devices)
        {
            this.AddDevice(device);
        }

        this.DevicePlate.Visibility = this.DeviceItems.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        this.ShowNextEvent(next);
        if (waiting != null)
        {
            this.ShowWaiting(problems);
        }

        // Один и тот же день недели у нескольких поясов пишем один раз, в конце. В узкой плашке — под каждым временем.
        var isSameDay = !this.isVertical && clocks.Count > 1 && clocks.TrueForAll(clock => clock.Time.Date == clocks[0].Time.Date);
        foreach (var (name, id, time) in clocks)
        {
            var clock = Text(time.ToString("HH:mm", Russian), size: this.isVertical ? 14 : 15);
            clock.FontWeight = FontWeights.SemiBold;
            clock.Margin = new Thickness(7, 0, isSameDay ? 0 : 7, 0);
            var toolTip = $"{name}: {time.ToString("dddd, d MMMM", Russian)}, UTC{time:zzz}";
            FrameworkElement[] day = isSameDay ? [] : [Text(time.ToString("ddd", Russian), size: this.isVertical ? 12 : 14)];

            // Полное название пояса в узкую плашку не влезает, а у единственных часов подпись не нужна.
            FrameworkElement[] label = !this.isVertical ? [Text(name, "Dim")] : clocks.Count > 1 ? [Text(ShortName(name), "Dim", 10.5)] : [];
            this.AddClockItem(id, time, toolTip, [.. label, clock, .. day]);
        }

        if (isSameDay)
        {
            var time = clocks[0].Time;
            this.AddClockItem(clocks[0].Id, time, time.ToString("dddd, d MMMM", Russian), Text(time.ToString("ddd", Russian)));
        }

        // Совсем без плашек было бы некуда нажать, чтобы открыть меню и включить их обратно.
        if (clocks.Count == 0 && this.DeviceItems.Children.Count == 0 && next == null && waiting == null)
        {
            var item = this.AddItem(this.ClockItems, $"Плашки выключены или им нечего показать{Environment.NewLine}Клик — меню, где их можно включить", PlateIcons.Clock());
            item.MouseLeftButtonUp += (_, _) => this.OpenMenu();
        }

        this.ClockPlate.Visibility = this.ClockItems.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowNextEvent(NextEvent? next)
    {
        this.nextEvent = next;
        this.EventPlate.Visibility = next == null ? Visibility.Collapsed : Visibility.Visible;
        if (next == null)
        {
            return;
        }

        this.EventPlate.SetResourceReference(Border.BackgroundProperty, next.IsSoon ? "SoonPlate" : "Plate");
        this.EventPlate.SetResourceReference(Border.BorderBrushProperty, next.IsSoon ? "Soon" : "Edge");
        this.EventPlate.ToolTip = $"{next.Source.Name}: {next.Entry.Title}{Environment.NewLine}Клик — события на три дня";
        this.EventColor.Fill = this.EventBar.Fill = next.Source.GetBrush();
        this.EventStart.Text = next.IsRunning ? "идёт" : next.Entry.Start.ToString("HH:mm", Russian);
        this.EventLeft.Text = next.Brief;
        this.EventLeft.SetResourceReference(TextBlock.ForegroundProperty, next.IsSoon ? "Soon" : "Dim");
        this.EventTitle.Text = next.Entry.Title.ReplaceLineEndings(" ");
        this.EventTitle.SetResourceReference(TextBlock.ForegroundProperty, "Text");
        this.EventOthers.Text = next.OtherCount == 0 ? "" : $" и ещё {next.OtherCount}";
        this.EventTime.Text = next.When;
        this.EventTime.Visibility = Visibility.Visible;
        this.EventTime.FontWeight = next.IsSoon ? FontWeights.SemiBold : FontWeights.Normal;
        this.EventTime.SetResourceReference(TextBlock.ForegroundProperty, next.IsSoon ? "Soon" : "Dim");
        foreach (var button in new[] { this.VideoButton, this.NarrowVideoButton })
        {
            button.Visibility = next.Entry.VideoLink == null ? Visibility.Collapsed : Visibility.Visible;
            button.ToolTip = $"Открыть встречу на {next.Entry.VideoLink?.Host}";
        }
    }

    /// <summary>Календари ещё ни разу не загрузились: место встречи занимает заглушка.</summary>
    /// <param name="problems">Почему не загрузились; null — загрузка идёт.</param>
    private void ShowWaiting(string? problems)
    {
        var isFailed = problems != null;
        var title = isFailed ? "Нет связи с календарём" : "Загрузка календарей…";
        var bar = isFailed ? "Weekend" : "Dim";
        this.EventPlate.Visibility = Visibility.Visible;
        this.EventPlate.SetResourceReference(Border.BackgroundProperty, "Plate");
        this.EventPlate.SetResourceReference(Border.BorderBrushProperty, "Edge");
        this.EventPlate.ToolTip = isFailed ? $"{title}, повторю через минуту{Environment.NewLine}{problems}" : title;
        this.EventColor.SetResourceReference(Shape.FillProperty, bar);
        this.EventBar.SetResourceReference(Shape.FillProperty, bar);
        this.EventTitle.Text = title;
        this.EventTitle.SetResourceReference(TextBlock.ForegroundProperty, isFailed ? "Text" : "Dim");
        this.EventTime.Text = "повторю через минуту";
        this.EventTime.Visibility = isFailed ? Visibility.Visible : Visibility.Collapsed;
        this.EventTime.FontWeight = FontWeights.Normal;
        this.EventTime.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        this.EventStart.Text = "···";
        this.EventOthers.Text = this.EventLeft.Text = "";
        this.VideoButton.Visibility = this.NarrowVideoButton.Visibility = Visibility.Collapsed;
    }

    /// <summary>Ячейка плашки: части в строку, а на панели сбоку — столбиком.</summary>
    private Border AddItem(StackPanel items, string toolTip, params FrameworkElement[] parts)
    {
        var panel = new StackPanel { Orientation = this.isVertical ? Orientation.Vertical : Orientation.Horizontal };
        foreach (var part in parts)
        {
            if (this.isVertical)
            {
                part.Margin = new Thickness(0, panel.Children.Count == 0 ? 0 : 2, 0, 0);
                part.HorizontalAlignment = HorizontalAlignment.Center;
            }

            panel.Children.Add(part);
        }

        var isFirst = items.Children.Count == 0;
        var line = this.isVertical
            ? new Border { Child = panel, Padding = new Thickness(0, 6, 0, 6), BorderThickness = new Thickness(0, isFirst ? 0 : 1, 0, 0) }
            : new Border { Child = panel, Height = 24, Padding = new Thickness(12, 0, 12, 0), BorderThickness = new Thickness(isFirst ? 0 : 1, 0, 0, 0) };
        line.SetResourceReference(Border.BorderBrushProperty, "Separator");

        // Прозрачный фон нужен, чтобы подсказка и клик работали и между значками.
        var item = new Border { Child = line, Background = Brushes.Transparent, ToolTip = toolTip };
        items.Children.Add(item);
        return item;
    }

    private void AddClockItem(string zoneId, DateTimeOffset time, string toolTip, params FrameworkElement[] parts)
    {
        var item = this.AddItem(this.ClockItems, toolTip, parts);
        item.MouseLeftButtonUp += (_, _) => this.ToggleCalendar(item, time.Date, TimeZoneInfo.FindSystemTimeZoneById(zoneId));
    }

    private void AddDevice(Device device)
    {
        var title = $"{KindName(device.Kind)} {device.Name}";
        if (device.IsConnected)
        {
            FrameworkElement[] level = device.Level is { } value ? [PlateIcons.Battery(value)] : [];
            this.AddItem(this.DeviceItems, device.Level == null ? $"{title}: заряд неизвестен" : $"{title}: {device.Level}%", [PlateIcons.Device(device.Kind), .. level]);
            return;
        }

        var icon = PlateIcons.Device(device.Kind);
        icon.Opacity = 0.45;
        var state = Text("выкл", "Dim");
        state.Margin = new Thickness(7, 0, 0, 0);
        var item = this.AddItem(this.DeviceItems, $"{title}: не на связи{(device.IsAudio ? ". Клик — подключить" : "")}", icon, state);
        item.MouseLeftButtonUp += async (_, e) =>
        {
            e.Handled = true;
            await this.monitor.ConnectAsync(device);
        };
    }

    private void ToggleCalendar(FrameworkElement clock, DateTime today, TimeZoneInfo zone) =>
        this.TogglePopup<CalendarWindow>(clock, anchor => new(today, zone, this.calendars, this.palette, anchor));

    private void ToggleEventList()
    {
        // Список показываем сразу по загруженному, а свежие события он подхватит сам, когда загрузятся.
        if (this.TogglePopup<EventListWindow>(this.EventPlate, anchor => new(this.calendars, this.palette, anchor)))
        {
            this.calendars.RefreshIfIdle();
        }
    }

    /// <returns>true — окно открыто, false — закрыто повторным кликом.</returns>
    private bool TogglePopup<T>(FrameworkElement plate, Func<PopupAnchor, T> create)
        where T : PopupWindow
    {
        // Плашка не становится активным окном, поэтому клик по ней сам открытое окно не закрывает.
        if (this.popup is { IsOpen: true })
        {
            var isSame = this.popup is T;
            this.popup.Close();
            if (isSame)
            {
                return false;
            }
        }

        var (start, end) = (plate.PointToScreen(default), plate.PointToScreen(new Point(plate.ActualWidth, plate.ActualHeight)));
        var rect = new PixelRect { Left = (int)start.X, Top = (int)start.Y, Right = (int)end.X, Bottom = (int)end.Y };
        this.popup = create(new(this.taskbar.Edge, this.taskbar.Bounds, this.taskbar.Screen, rect));
        this.popup.Open();
        return true;
    }

    private void OpenMenu()
    {
        // Без этого меню не закроется по клику мимо: плашка сама не становится активным окном.
        NativeWindow.BringToFront(this.Handle);
        this.menu.Open(this, this.taskbar.Edge);
    }

    private void Place()
    {
        // Переставляем и при открытом меню: из него включают и выключают плашки, и окно меняет размер.
        if (this.owner == IntPtr.Zero)
        {
            return;
        }

        var (bar, scale, indent) = (this.taskbar.Bounds, VisualTreeHelper.GetDpi(this).DpiScaleX, (int)Math.Round(Indent * this.taskbar.Scale));
        if (this.isVertical)
        {
            this.Width = (bar.Width / this.taskbar.Scale) - (2 * Indent);
            NativeWindow.Move(this.Handle, bar.Left + indent, this.taskbar.GetStart((int)Math.Ceiling(this.ActualHeight * scale)));
            return;
        }

        this.Height = (bar.Height / this.taskbar.Scale) - (2 * Indent);
        NativeWindow.Move(this.Handle, this.taskbar.GetStart((int)Math.Ceiling(this.ActualWidth * scale)), bar.Top + indent);
    }
}
