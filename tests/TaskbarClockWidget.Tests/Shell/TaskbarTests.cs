using NUnit.Framework;
using TaskbarClockWidget.Shell;

namespace TaskbarClockWidget.Tests.Shell;

[TestFixture]
public class TaskbarTests
{
    [TestCase(0, 1032, 1920, 1080, TaskbarEdge.Bottom)]
    [TestCase(0, 0, 1920, 48, TaskbarEdge.Top)]
    [TestCase(0, 0, 56, 1080, TaskbarEdge.Left)]
    [TestCase(1864, 0, 1920, 1080, TaskbarEdge.Right)]
    public void GetEdge_PrimaryMonitor_ReturnsEdgeOfBar(int left, int top, int right, int bottom, TaskbarEdge expected)
    {
        var edge = Taskbar.GetEdge(Rect(left, top, right, bottom), Rect(0, 0, 1920, 1080));

        Assert.That(edge, Is.EqualTo(expected));
    }

    [TestCase(3784, -200, 3840, 880, TaskbarEdge.Right)]
    [TestCase(1920, -200, 1976, 880, TaskbarEdge.Left)]
    public void GetEdge_MonitorWithOffset_CountsFromMonitorBounds(int left, int top, int right, int bottom, TaskbarEdge expected)
    {
        var edge = Taskbar.GetEdge(Rect(left, top, right, bottom), Rect(1920, -200, 3840, 880));

        Assert.That(edge, Is.EqualTo(expected));
    }

    [Test]
    public void FindEnd_FreeSpaceBeforeTray_EndsAtTray()
    {
        var end = Taskbar.FindEnd([(8, 300)], barStart: 0, trayStart: 950, length: 200);

        Assert.That(end, Is.EqualTo(946));
    }

    [Test]
    public void FindEnd_OtherPlateAtTray_StandsBeforeIt()
    {
        var end = Taskbar.FindEnd([(8, 300), (800, 946)], barStart: 0, trayStart: 950, length: 200);

        Assert.That(end, Is.EqualTo(796));
    }

    [Test]
    public void FindEnd_PlateBetweenButtonsDoesNotFit_SkipsToSpaceBeforeThem()
    {
        // Между 500 и 946 только 150 точек: плашка длиной 200 встаёт левее кнопок 350..500.
        var end = Taskbar.FindEnd([(8, 100), (350, 500), (650, 946)], barStart: 0, trayStart: 950, length: 200);

        Assert.That(end, Is.EqualTo(346));
    }

    [Test]
    public void FindEnd_NoRoomAtAll_StaysAtTray()
    {
        var end = Taskbar.FindEnd([(8, 900)], barStart: 0, trayStart: 950, length: 200);

        Assert.That(end, Is.EqualTo(946));
    }

    private static PixelRect Rect(int left, int top, int right, int bottom) => new() { Left = left, Top = top, Right = right, Bottom = bottom };
}
