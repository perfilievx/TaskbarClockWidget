namespace TaskbarClockWidget.Shell;

/// <summary>Куда ставить окно, открытое кликом по плашке. Все координаты — в точках экрана.</summary>
/// <param name="Bar">Панель задач.</param>
/// <param name="Screen">Монитор панели: за его край окно не выходит.</param>
/// <param name="Plate">Часть плашки, по которой кликнули.</param>
public sealed record PopupAnchor(TaskbarEdge Edge, PixelRect Bar, PixelRect Screen, PixelRect Plate)
{
    private const int Gap = 8;

    /// <summary>
    /// Снизу и сверху окно у панели, правым краем по плашке; сбоку — рядом с панелью, верхним краем по плашке.
    /// </summary>
    public (int X, int Y) Place(int width, int height)
    {
        var (x, y) = this.Edge switch
        {
            TaskbarEdge.Top => (this.Plate.Right - width, this.Bar.Bottom + Gap),
            TaskbarEdge.Left => (this.Bar.Right + Gap, this.Plate.Top),
            TaskbarEdge.Right => (this.Bar.Left - Gap - width, this.Plate.Top),
            _ => (this.Plate.Right - width, this.Bar.Top - Gap - height),
        };
        return (Fit(x, width, this.Screen.Left, this.Screen.Right), Fit(y, height, this.Screen.Top, this.Screen.Bottom));
    }

    private static int Fit(int start, int length, int min, int max) => Math.Max(min + Gap, Math.Min(start, max - Gap - length));
}
