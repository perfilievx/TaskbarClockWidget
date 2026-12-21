using NUnit.Framework;
using TaskbarClockWidget.Shell;

namespace TaskbarClockWidget.Tests.Shell;

[TestFixture]
public class PopupAnchorTests
{
    private const int Width = 300;
    private const int Height = 400;

    private static readonly PixelRect Screen = Rect(0, 0, 1920, 1080);
    private static readonly PixelRect BottomBar = Rect(0, 1032, 1920, 1080);
    private static readonly PixelRect LeftBar = Rect(0, 0, 56, 1080);

    [Test]
    public void Place_BarAtBottom_AbovePlateAlignedToItsRightEdge()
    {
        var place = new PopupAnchor(TaskbarEdge.Bottom, BottomBar, Screen, Rect(1500, 1036, 1700, 1076)).Place(Width, Height);

        Assert.That(place, Is.EqualTo((1400, 624)));
    }

    [Test]
    public void Place_PlateAtScreenCorner_StaysInsideScreen()
    {
        var place = new PopupAnchor(TaskbarEdge.Bottom, BottomBar, Screen, Rect(1800, 1036, 1950, 1076)).Place(Width, Height);

        Assert.That(place, Is.EqualTo((1612, 624)));
    }

    [Test]
    public void Place_BarAtTop_BelowBar()
    {
        var place = new PopupAnchor(TaskbarEdge.Top, Rect(0, 0, 1920, 48), Screen, Rect(1500, 4, 1700, 44)).Place(Width, Height);

        Assert.That(place, Is.EqualTo((1400, 56)));
    }

    [Test]
    public void Place_BarAtLeft_RightOfBarAtPlateTop()
    {
        var place = new PopupAnchor(TaskbarEdge.Left, LeftBar, Screen, Rect(4, 600, 52, 680)).Place(Width, Height);

        Assert.That(place, Is.EqualTo((64, 600)));
    }

    [Test]
    public void Place_BarAtRight_LeftOfBarAtPlateTop()
    {
        var place = new PopupAnchor(TaskbarEdge.Right, Rect(1864, 0, 1920, 1080), Screen, Rect(1868, 600, 1916, 680)).Place(Width, Height);

        Assert.That(place, Is.EqualTo((1556, 600)));
    }

    [TestCase(900, 980, 672)]
    [TestCase(0, 40, 8)]
    public void Place_SideBarAndPlateNearScreenEdge_StaysInsideScreen(int plateTop, int plateBottom, int expectedTop)
    {
        var place = new PopupAnchor(TaskbarEdge.Left, LeftBar, Screen, Rect(4, plateTop, 52, plateBottom)).Place(Width, Height);

        Assert.That(place, Is.EqualTo((64, expectedTop)));
    }

    private static PixelRect Rect(int left, int top, int right, int bottom) => new() { Left = left, Top = top, Right = right, Bottom = bottom };
}
