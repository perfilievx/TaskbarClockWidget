using System.Runtime.InteropServices;

namespace TaskbarClockWidget.Shell;

/// <summary>Вызовы Windows для окон плашки и всплывающих окон. Координаты — в точках экрана.</summary>
public static class NativeWindow
{
    private const int OwnerWindow = -8;
    private const int ExtendedStyle = -20;
    private const int ToolWindowStyle = 0x80;
    private const int NoActivateStyle = 0x8000000;
    private const uint NoSizeNoOrderNoActivate = 0x15;

    /// <summary>Окно не попадает в Alt+Tab и не забирает фокус по клику.</summary>
    public static void MakeToolWindowNoActivate(IntPtr window) =>
        _ = SetWindowLong(window, ExtendedStyle, GetWindowLong(window, ExtendedStyle) | ToolWindowStyle | NoActivateStyle);

    /// <summary>Окно владельца всегда ниже: так плашка остаётся над панелью задач.</summary>
    public static void SetOwner(IntPtr window, IntPtr owner) => SetWindowLongPtr(window, OwnerWindow, owner);

    /// <summary>Переставить окно, не меняя размер, порядок и активность.</summary>
    public static void Move(IntPtr window, int x, int y) => SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, NoSizeNoOrderNoActivate);

    public static void BringToFront(IntPtr window) => SetForegroundWindow(window);

    /// <summary>Где сейчас указатель мыши. WPF помнит только последнее положение над своими окнами.</summary>
    public static (int X, int Y) GetCursor() => GetCursorPos(out var point) ? (point.X, point.Y) : default;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr window, int index, int value);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out PixelPoint point);

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelPoint
    {
        public int X;
        public int Y;
    }
}
