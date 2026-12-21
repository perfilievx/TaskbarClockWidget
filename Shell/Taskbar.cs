using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using Microsoft.Win32;

namespace TaskbarClockWidget.Shell;

/// <summary>
/// Ищет свободное место на панели задач основного монитора. Все координаты — в точках экрана.
/// Место ищется вдоль панели: по горизонтали, когда она снизу или сверху, и по вертикали, когда сбоку.
/// </summary>
public sealed class Taskbar
{
    private const int Gap = 4;
    private const uint RootWindow = 2;
    private const int CloakedAttribute = 14;
    private const uint NearestMonitor = 2;
    private const int MaxFailedReads = 3;
    private const uint OwnerRelation = 4;
    private const int ExtendedStyle = -20;
    private const int ToolWindowStyle = 0x80;

    private const int CalmReads = 3;

    private static readonly TimeSpan ButtonsPeriod = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Чтение кнопок через UI Automation недешёвое и нагружает проводник. Если несколько чтений подряд дали одно и то же,
    /// а окна программ и сама панель не менялись, читаем реже.
    /// </summary>
    private static readonly TimeSpan CalmButtonsPeriod = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan CollisionTime = TimeSpan.FromSeconds(2);

    private List<PixelRect>? buttons;
    private DateTime buttonsReadAt;
    private bool isReadingButtons;
    private int failedReads;
    private int sameReads;
    private (int Left, int Top, int Right, int Bottom, int Windows) seenState;
    private int? end;
    private DateTime settledAt;

    private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

    public static bool IsLight =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 1) is not 0;

    public IntPtr Handle { get; private set; }

    public PixelRect Bounds { get; private set; }

    /// <summary>Монитор, на котором стоит панель.</summary>
    public PixelRect Screen { get; private set; }

    public TaskbarEdge Edge { get; private set; }

    public bool IsVertical => IsSide(this.Edge);

    public double Scale { get; private set; } = 1;

    /// <summary>У какого края монитора стоит панель.</summary>
    public static TaskbarEdge GetEdge(PixelRect bar, PixelRect screen) => bar.Height > bar.Width
        ? (bar.Left - screen.Left <= screen.Right - bar.Right ? TaskbarEdge.Left : TaskbarEdge.Right)
        : (bar.Top - screen.Top < screen.Bottom - bar.Bottom ? TaskbarEdge.Top : TaskbarEdge.Bottom);

    public static bool IsSide(TaskbarEdge edge) => edge is TaskbarEdge.Left or TaskbarEdge.Right;

    /// <summary>
    /// Конец самого дальнего свободного места длиной <paramref name="length"/> перед значками у часов Windows.
    /// </summary>
    /// <param name="occupied">Занятые места вдоль панели.</param>
    public static int FindEnd(IEnumerable<(int Start, int End)> occupied, int barStart, int trayStart, int length)
    {
        var edge = trayStart - Gap;
        var result = edge;
        foreach (var item in occupied.OrderByDescending(item => item.End))
        {
            if (item.Start < result + Gap && item.End > result - length - Gap)
            {
                result = Math.Min(result, item.Start - Gap);
            }
        }

        // Свободного места нет совсем — остаёмся у значков, иначе пропало бы и меню.
        return result - length >= barStart ? result : edge;
    }

    /// <summary>false — место неизвестно или панели не видно: скрылась сама либо её закрыла программа на весь экран.</summary>
    public bool Update()
    {
        this.Handle = FindWindow("Shell_TrayWnd", null);
        if (this.Handle == IntPtr.Zero || !IsWindowVisible(this.Handle) || !GetWindowRect(this.Handle, out var bounds))
        {
            return false;
        }

        var monitor = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        var screen = GetMonitorInfo(MonitorFromWindow(this.Handle, NearestMonitor), ref monitor) ? monitor.Bounds : bounds;
        var edge = GetEdge(bounds, screen);
        if (edge != this.Edge)
        {
            // Панель переставили: прежнее место и найденные кнопки больше не годятся.
            this.end = null;
            this.buttons = null;
            this.buttonsReadAt = default;
        }

        (this.Bounds, this.Screen, this.Edge) = (bounds, screen, edge);
        this.Scale = GetDpiForWindow(this.Handle) / 96.0;
        var isOnTop = this.IsVertical
            ? this.IsOnTop((bounds.Left + bounds.Right) / 2, bounds.Top + 5) || this.IsOnTop((bounds.Left + bounds.Right) / 2, bounds.Bottom - 5)
            : this.IsOnTop(bounds.Left + 5, (bounds.Top + bounds.Bottom) / 2) || this.IsOnTop(bounds.Right - 5, (bounds.Top + bounds.Bottom) / 2);
        if (!isOnTop)
        {
            return false;
        }

        // Открылось или закрылось окно программы либо изменилась сама панель — кнопки могли сдвинуться: снова читаем их часто.
        var state = (bounds.Left, bounds.Top, bounds.Right, bounds.Bottom, CountAppWindows());
        if (state != this.seenState)
        {
            this.seenState = state;
            this.sameReads = 0;
        }

        this.ReadButtons();
        return this.buttons != null;
    }

    /// <summary>
    /// Начало плашки вдоль панели: самое дальнее от начала свободное место у часов Windows. Занятое другими не трогаем.
    /// Без нужды не переезжаем: другие плашки тоже ищут свободное место, и при мгновенном ответе все начали бы перескакивать друг через друга.
    /// </summary>
    public int GetStart(int length)
    {
        var occupied = this.buttons!.Concat(this.GetOtherPlates()).Select(this.Along).ToList();
        var (barStart, barEnd) = this.Along(this.Bounds);
        var best = FindEnd(occupied, barStart, this.GetTrayStart(), length);
        var isFree = this.end is { } current && current - length >= barStart && current <= barEnd
            && !occupied.Exists(item => item.Start < current && item.End > current - length);
        if (best == this.end)
        {
            this.settledAt = DateTime.UtcNow;
        }
        else if (this.end == null || DateTime.UtcNow - this.settledAt > (isFree ? SettleTime : CollisionTime))
        {
            this.end = best;
            this.settledAt = DateTime.UtcNow;
        }

        return this.end!.Value - length;
    }

    /// <summary>Сколько окон претендует на кнопку в панели: видимые, без владельца и не служебные. Считается быстро, в отличие от чтения кнопок.</summary>
    private static int CountAppWindows()
    {
        var count = 0;
        EnumWindows(
            (window, _) =>
            {
                if (IsWindowVisible(window) && GetWindow(window, OwnerRelation) == IntPtr.Zero && (GetWindowLong(window, ExtendedStyle) & ToolWindowStyle) == 0)
                {
                    count++;
                }

                return true;
            },
            IntPtr.Zero);
        return count;
    }

    private static string GetClass(IntPtr window)
    {
        var name = new StringBuilder(128);
        _ = GetClassName(window, name, name.Capacity);
        return name.ToString();
    }

    /// <summary>Значки, погода и кнопки программ — не окна, их положение даёт только UI Automation.</summary>
    /// <param name="maxLength">Длиннее вдоль панели кнопок не бывает: это уже вся панель или её часть.</param>
    private static List<PixelRect> FindButtons(IntPtr taskbar, int maxLength, bool isVertical)
    {
        var cache = new CacheRequest();
        cache.Add(AutomationElement.BoundingRectangleProperty);
        using (cache.Activate())
        {
            var result = new List<PixelRect>();
            var condition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
            foreach (AutomationElement button in AutomationElement.FromHandle(taskbar).FindAll(TreeScope.Descendants, condition))
            {
                var rect = button.Cached.BoundingRectangle;
                var length = isVertical ? rect.Height : rect.Width;
                if (!rect.IsEmpty && rect.Width > 0 && rect.Height > 0 && length < maxLength)
                {
                    result.Add(new() { Left = (int)rect.Left, Top = (int)rect.Top, Right = (int)rect.Right, Bottom = (int)rect.Bottom });
                }
            }

            return result;
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? title);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? title);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out PixelRect rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(PixelPoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint relation);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int length);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int size);

    private (int Start, int End) Along(PixelRect rect) => this.IsVertical ? (rect.Top, rect.Bottom) : (rect.Left, rect.Right);

    private bool IsOnTop(int x, int y) => GetAncestor(WindowFromPoint(new() { X = x, Y = y }), RootWindow) == this.Handle;

    /// <summary>Где вдоль панели начинаются значки у часов Windows: справа у панели снизу и сверху, внизу — у панели сбоку.</summary>
    private int GetTrayStart()
    {
        var tray = FindWindowEx(this.Handle, IntPtr.Zero, "TrayNotifyWnd", null);
        return tray != IntPtr.Zero && GetWindowRect(tray, out var bounds) && bounds.Width > 0 && bounds.Height > 0
            ? this.Along(bounds).Start
            : this.Along(this.Bounds).End;
    }

    private bool IsOtherPlate(IntPtr window, int explorerId, out PixelRect rect)
    {
        var bar = this.Bounds;
        return GetWindowRect(window, out rect) && IsWindowVisible(window)
            && rect.Width > 8 && rect.Height > 8 && this.Along(rect) is var (start, end) && end - start < (this.Along(bar).End - this.Along(bar).Start) / 2
            && rect.Top >= bar.Top - 4 && rect.Bottom <= bar.Bottom + 4 && rect.Left >= bar.Left - 4 && rect.Right <= bar.Right + 4
            && GetWindowThreadProcessId(window, out var processId) != 0 && processId != Environment.ProcessId && processId != explorerId
            && (DwmGetWindowAttribute(window, CloakedAttribute, out var cloaked, sizeof(int)) != 0 || cloaked == 0)
            && !GetClass(window).Contains("tooltip", StringComparison.OrdinalIgnoreCase);
    }

    private List<PixelRect> GetOtherPlates()
    {
        var plates = new List<PixelRect>();
        _ = GetWindowThreadProcessId(this.Handle, out var explorerId);
        EnumWindows(
            (window, _) =>
            {
                if (this.IsOtherPlate(window, explorerId, out var rect))
                {
                    plates.Add(rect);
                }

                return true;
            },
            IntPtr.Zero);
        return plates;
    }

    private async void ReadButtons()
    {
        var period = this.sameReads >= CalmReads ? CalmButtonsPeriod : ButtonsPeriod;
        if (this.isReadingButtons || DateTime.UtcNow - this.buttonsReadAt < period)
        {
            return;
        }

        this.isReadingButtons = true;
        var (taskbar, maxLength, isVertical) = (this.Handle, (this.Along(this.Bounds).End - this.Along(this.Bounds).Start) / 2, this.IsVertical);
        try
        {
            var read = await Task.Run(() => FindButtons(taskbar, maxLength, isVertical));
            this.sameReads = this.buttons != null && read.SequenceEqual(this.buttons) ? this.sameReads + 1 : 0;
            this.buttons = read;
            this.failedReads = 0;
        }
        catch (Exception e)
        {
            // Панель задач перезапускается — остаёмся с прежними данными до следующего чтения.
            Log.Write("taskbar buttons", e);

            // Кнопки не читаются совсем — встаём у значков без них, иначе плашки не было бы вовсе.
            if (++this.failedReads >= MaxFailedReads)
            {
                this.buttons ??= [];
            }
        }

        this.buttonsReadAt = DateTime.UtcNow;
        this.isReadingButtons = false;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelPoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public PixelRect Bounds;
        public PixelRect WorkArea;
        public int Flags;
    }
}
