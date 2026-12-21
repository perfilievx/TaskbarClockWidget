using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TaskbarClockWidget;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Devices;
using TaskbarClockWidget.Shell;
using TaskbarClockWidget.Ui;

namespace Screenshots;

/// <summary>
/// Снимает картинки для README. Данные выдуманные, а картинка — это само окно, а не снимок экрана:
/// настоящие встречи, календари и чужие окна в неё попасть не могут.
/// Запуск: dotnet run --project tools/Screenshots -- docs/images
/// </summary>
public static class Program
{
    // Раскладку и перерисовку плашка выбирает сама по панели задач; здесь они переключаются напрямую.
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly Color LightBar = Color.FromRgb(0xE6, 0xEC, 0xF2);
    private static readonly Color DarkBar = Color.FromRgb(0x1F, 0x1F, 0x1F);
    private static string folder = "";

    [STAThread]
    public static int Main(string[] arguments)
    {
        if (arguments.Length != 1)
        {
            Console.WriteLine("Usage: Screenshots <folder for images>");
            return 1;
        }

        folder = Path.GetFullPath(arguments[0]);
        Directory.CreateDirectory(folder);
        var result = 0;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            try
            {
                await RunAsync();
            }
            catch (Exception e)
            {
                Console.WriteLine(e);
                result = 1;
            }

            app.Shutdown();
        };
        app.Run();
        return result;
    }

    private static async Task RunAsync()
    {
        var now = DateTime.Now;
        var today = now.Date;
        var nextAt = today.AddMinutes(Math.Ceiling(now.AddMinutes(25).TimeOfDay.TotalMinutes / 5) * 5);
        var isSoon = false;

        var settings = Settings.Load(Path.Combine(Path.GetTempPath(), $"screenshots-{Guid.NewGuid():N}.json"));
        settings.Zones.Clear();

        // Первые часы — по поясу компьютера: иначе время на них не сходилось бы со временем встречи.
        settings.Zones.Add(new() { Id = TimeZoneInfo.Local.Id, Name = "Омск" });
        settings.Zones.Add(new() { Id = "Russian Standard Time", Name = "Москва" });
        settings.Calendars.Add(new() { Name = "Работа", Color = "#4285F4", EncryptedLink = CalendarSource.Encrypt(new("https://calendar.google.com/calendar/ical/team%40example.com/private-1/basic.ics")) });
        settings.Calendars.Add(new() { Name = "Личный", Color = "#10B981", EncryptedLink = CalendarSource.Encrypt(new("https://calendar.yandex.ru/export/ics.xml?private_token=demo")) });
        settings.ShowDevices = true;

        string Work() => Calendar(
            Repeating("standup", today.AddHours(10), 15, "Планёрка", "FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR")
            + (isSoon
                ? Event("soon", now.AddMinutes(6), 30, "Созвон с заказчиком", "DESCRIPTION:https://telemost.yandex.ru/j/12345\r\n")
                : Event("next", nextAt, 30, "Созвон с командой", "DESCRIPTION:https://meet.google.com/abc-defg-hij\r\n"))
            + Event("review", today.AddDays(1).AddHours(15), 60, "Ревью архитектуры")
            + Event("demo", today.AddDays(2).AddHours(12), 60, "Демо спринта", "LOCATION:https://zoom.us/j/987654\r\n")
            + Event("plan", today.AddDays(6).AddHours(11), 60, "Планирование"));

        string Personal() => Calendar(
            Repeating("gym", today.AddDays(1).AddHours(19), 90, "Спортзал", "FREQ=WEEKLY;BYDAY=TU,TH")
            + $"BEGIN:VEVENT\r\nUID:birthday\r\nDTSTAMP:20260101T000000Z\r\nDTSTART;VALUE=DATE:{today.AddDays(2):yyyyMMdd}\r\nDTEND;VALUE=DATE:{today.AddDays(3):yyyyMMdd}\r\nSUMMARY:День рождения мамы\r\nEND:VEVENT\r\n"
            + Event("dentist", today.AddDays(9).AddHours(9), 60, "Стоматолог"));

        var calendars = new CalendarMonitor(settings, link => Task.FromResult(CalendarPage.IsYandex(link) ? Personal() : Work()));
        await calendars.RefreshAsync();
        var devices = new DeviceMonitor(
            new FakeDevices(
                new("kbd", "MX Keys", DeviceKind.Keyboard, true, 82),
                new("mouse", "MX Master 3", DeviceKind.Mouse, true, 18),
                new("phones", "WH-1000XM4", DeviceKind.Headphones, true, 64)),
            new FakeDevices(),
            new FakeConnector(),
            settings);
        var palette = new ThemePalette(settings);
        var window = new WidgetWindow(devices, calendars, settings, palette);
        window.Show();
        await devices.RefreshAsync();
        var plates = (FrameworkElement)window.FindName("Plates");

        async Task RedrawAsync(Theme theme)
        {
            settings.Theme = theme;
            palette.Update();
            typeof(WidgetWindow).GetMethod("Render", Hidden, Type.EmptyTypes)!.Invoke(window, null);
            await Task.Delay(300);
        }

        // Все три плашки, светлая тема: до встречи около получаса.
        await RedrawAsync(Theme.Light);
        Save(plates, "plates-light.png", LightBar, 8);

        // Часы отдельно: два пояса и один.
        var clocks = (FrameworkElement)window.FindName("ClockPlate");
        Save(clocks, "clocks-two-light.png", LightBar, 8);
        var second = settings.Zones[1];
        settings.Zones.Remove(second);
        await RedrawAsync(Theme.Light);
        Save(clocks, "clocks-one-light.png", LightBar, 8);
        settings.Zones.Add(second);

        // Устройства отдельно, тёмная тема.
        await RedrawAsync(Theme.Dark);
        Save((FrameworkElement)window.FindName("DevicePlate"), "devices-dark.png", DarkBar, 8);

        // Встреча вот-вот начнётся: плашка подсвечена. Заряд устройств выключен — в разделе про календари его быть не должно.
        isSoon = true;
        settings.ShowDevices = false;
        await calendars.RefreshAsync();
        await RedrawAsync(Theme.Dark);
        Save(plates, "plates-dark-soon.png", DarkBar, 8);
        settings.ShowDevices = true;
        isSoon = false;
        await calendars.RefreshAsync();

        // Всплывающие окна: список событий и календарь на месяц.
        var anchor = new PopupAnchor(TaskbarEdge.Bottom, new() { Left = 0, Top = 1032, Right = 1920, Bottom = 1080 }, new() { Right = 1920, Bottom = 1080 }, new() { Left = 1500, Top = 1036, Right = 1700, Bottom = 1076 });
        await RedrawAsync(Theme.Light);
        await SavePopupAsync(new EventListWindow(calendars, palette, anchor), "events-light.png");
        await RedrawAsync(Theme.Dark);
        await SavePopupAsync(new CalendarWindow(today, TimeZoneInfo.Local, calendars, palette, anchor), "calendar-dark.png");

        // Меню по правому клику.
        await RedrawAsync(Theme.Light);
        typeof(WidgetWindow).GetMethod("OpenMenu", Hidden)!.Invoke(window, null);
        var widgetMenu = typeof(WidgetWindow).GetField("menu", Hidden)!.GetValue(window)!;
        var menu = (ContextMenu)typeof(WidgetMenu).GetField("menu", Hidden)!.GetValue(widgetMenu)!;
        await Task.Delay(500);
        Save(menu, "menu-light.png");
        menu.IsOpen = false;

        // Панель сбоку: плашки столбиком.
        typeof(WidgetWindow).GetMethod("ApplyLayout", Hidden)!.Invoke(window, [TaskbarEdge.Left]);
        window.Width = 48;
        await RedrawAsync(Theme.Dark);
        Save(plates, "vertical-dark.png", DarkBar, 4);
        window.Discard();
    }

    private static async Task SavePopupAsync(PopupWindow popup, string name)
    {
        popup.Open();
        await Task.Delay(700);
        Save((FrameworkElement)popup.Content, name);
        popup.Close();
    }

    /// <summary>Картинка элемента в двойном масштабе — чётко и на экранах с высоким разрешением.</summary>
    private static void Save(FrameworkElement element, string name, Color? background = null, double padding = 0)
    {
        const double Scale = 2;
        element.UpdateLayout();
        var size = new Size(element.ActualWidth, element.ActualHeight);
        var (width, height) = (size.Width + (2 * padding), size.Height + (2 * padding));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            if (background is { } color)
            {
                context.DrawRectangle(new SolidColorBrush(color), null, new Rect(0, 0, width, height));
            }

            var brush = new VisualBrush(element) { Viewbox = new Rect((Point)VisualTreeHelper.GetOffset(element), size), ViewboxUnits = BrushMappingMode.Absolute };
            context.DrawRectangle(brush, null, new Rect(new Point(padding, padding), size));
        }

        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(width * Scale), (int)Math.Ceiling(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name));
        encoder.Save(file);
        Console.WriteLine($"{name}: {bitmap.PixelWidth}x{bitmap.PixelHeight}");
    }

    private static string Calendar(string events) => $"BEGIN:VCALENDAR\r\nPRODID:-//screenshots//EN\r\nVERSION:2.0\r\n{events}END:VCALENDAR\r\n";

    private static string Event(string id, DateTime start, int minutes, string title, string extra = "") =>
        $"BEGIN:VEVENT\r\nUID:{id}\r\nDTSTAMP:20260101T000000Z\r\nDTSTART:{start.ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}\r\nDTEND:{start.AddMinutes(minutes).ToUniversalTime():yyyyMMdd'T'HHmmss'Z'}\r\nSUMMARY:{title}\r\n{extra}END:VEVENT\r\n";

    private static string Repeating(string id, DateTime start, int minutes, string title, string rule) => Event(id, start, minutes, title, $"RRULE:{rule}\r\n");

    private sealed class FakeDevices(params Device[] devices) : IDeviceSource
    {
        public Task<List<Device>> ReadAsync() => Task.FromResult(devices.ToList());
    }

    private sealed class FakeConnector : IAudioConnector
    {
        public bool TryConnect(Device device) => true;
    }
}
