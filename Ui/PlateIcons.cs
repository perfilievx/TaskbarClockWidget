using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TaskbarClockWidget.Devices;
using static TaskbarClockWidget.Ui.UiText;

namespace TaskbarClockWidget.Ui;

/// <summary>Значки плашки. Цвета берутся из <see cref="ThemePalette"/> по ключу.</summary>
public static class PlateIcons
{
    public static Path Device(DeviceKind kind) => Line(kind switch
    {
        DeviceKind.Keyboard => "M2.6,4 H15.4 A1.6,1.6 0 0 1 17,5.6 V12.4 A1.6,1.6 0 0 1 15.4,14 H2.6 A1.6,1.6 0 0 1 1,12.4 V5.6 A1.6,1.6 0 0 1 2.6,4 Z M4.5,7.2 H4.6 M7.5,7.2 H7.6 M10.5,7.2 H10.6 M13.5,7.2 H13.6 M5.5,11 H12.5",
        DeviceKind.Mouse => "M9,1.5 A4.3,4.3 0 0 1 13.3,5.8 V12.2 A4.3,4.3 0 0 1 4.7,12.2 V5.8 A4.3,4.3 0 0 1 9,1.5 Z M9,4.6 V7.2",
        DeviceKind.Headphones => "M2.5,10.5 V9 A6.5,6.5 0 0 1 15.5,9 V10.5 M1.8,10.5 H5 V15.8 H1.8 Z M13,10.5 H16.2 V15.8 H13 Z",
        DeviceKind.Speaker => "M5,1.5 H13 V16.5 H5 Z M9,4.6 H9.1 M9,8 A2.7,2.7 0 1 1 8.99,8 Z",
        _ => "M5,5.5 L13,12.3 L9,16 V2 L13,5.7 L5,12.5",
    }, "Accent");

    public static Path Clock() => Line("M9,1.5 A7.5,7.5 0 1 1 8.99,1.5 Z M9,4.8 V9 L12,10.8", "Dim");

    /// <summary>Перечёркнутые клавиатура и мышь.</summary>
    public static Grid NoDevices()
    {
        var icon = new Grid { Width = 28, Height = 18, VerticalAlignment = VerticalAlignment.Center };
        void Add(string data, string brush, double thickness)
        {
            var path = new Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
            };
            path.SetResourceReference(Shape.StrokeProperty, brush);
            icon.Children.Add(path);
        }

        const string Slash = "M4.5,1.2 L23.5,16.8";
        Add("M2.6,4.5 H14.4 A1.6,1.6 0 0 1 16,6.1 V12.4 A1.6,1.6 0 0 1 14.4,14 H2.6 A1.6,1.6 0 0 1 1,12.4 V6.1 A1.6,1.6 0 0 1 2.6,4.5 Z M4.3,7.5 H4.4 M7,7.5 H7.1 M9.8,7.5 H9.9 M12.6,7.5 H12.7 M5.3,10.9 H11.7 M23,3.5 A3.5,3.5 0 0 1 26.5,7 V11.5 A3.5,3.5 0 0 1 19.5,11.5 V7 A3.5,3.5 0 0 1 23,3.5 Z M23,6.1 V7.9", "Dim", 1.5);

        // Просвет цвета плашки, чтобы черта не сливалась с рисунком.
        Add(Slash, "Plate", 4.6);
        Add(Slash, "Dim", 1.7);
        return icon;
    }

    /// <summary>Батарея с числом процентов внутри.</summary>
    public static Canvas Battery(int level)
    {
        var canvas = new Canvas { Width = 31, Height = 17, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var color = level > 50 ? Color.FromRgb(0x10, 0xB9, 0x81) : level > 20 ? Color.FromRgb(0xF5, 0x9E, 0x0B) : Color.FromRgb(0xEF, 0x44, 0x44);

        // Неяркая заливка, чтобы число читалось и поверх неё, и рядом.
        var charge = new Rectangle
        {
            Width = 28,
            Height = 17,
            Fill = new SolidColorBrush(color),
            Opacity = 0.45,
            Clip = new CombinedGeometry(
                GeometryCombineMode.Intersect,
                new RectangleGeometry(new Rect(1.3, 1.3, 25.4, 14.4), 3, 3),
                new RectangleGeometry(new Rect(1.3, 1.3, 25.4 * Math.Clamp(level, 0, 100) / 100, 14.4))),
        };
        var body = new Rectangle { Width = 28, Height = 17, RadiusX = 4, RadiusY = 4, StrokeThickness = 1.3 };
        body.SetResourceReference(Shape.StrokeProperty, "Case");
        var tip = new Rectangle { Width = 1.8, Height = 5, RadiusX = 0.9, RadiusY = 0.9 };
        tip.SetResourceReference(Shape.FillProperty, "Case");
        Canvas.SetLeft(tip, 29);
        Canvas.SetTop(tip, 6);
        var number = Text($"{level}", size: 11);
        number.FontWeight = FontWeights.SemiBold;
        number.HorizontalAlignment = HorizontalAlignment.Center;
        var center = new Grid { Width = 28, Height = 17, Children = { number } };
        canvas.Children.Add(charge);
        canvas.Children.Add(body);
        canvas.Children.Add(tip);
        canvas.Children.Add(center);
        return canvas;
    }

    /// <summary>Контурный значок 18×18.</summary>
    private static Path Line(string data, string brush)
    {
        var icon = new Path
        {
            Width = 18,
            Height = 18,
            StrokeThickness = 1.5,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Center,
            Data = Geometry.Parse(data),
        };
        icon.SetResourceReference(Shape.StrokeProperty, brush);
        return icon;
    }
}
