using System.Runtime.InteropServices;

namespace TaskbarClockWidget.Shell;

/// <summary>Прямоугольник в точках экрана, как его отдаёт Windows.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct PixelRect
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;

    public readonly int Width => this.Right - this.Left;

    public readonly int Height => this.Bottom - this.Top;
}
