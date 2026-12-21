using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Shell;
using static TaskbarClockWidget.Ui.UiText;

namespace TaskbarClockWidget.Ui;

/// <summary>
/// Окно с событиями у панели задач. Закрывается по клику мимо и по Esc.
/// События считаются в фоне: поток окна делит очередь ввода с панелью задач, и его нельзя занимать.
/// </summary>
public abstract class PopupWindow : Window
{
    private readonly PopupAnchor anchor;
    private bool isClosing;
    private bool isClosed;
    private int loadNumber;

    protected PopupWindow(ICalendarMonitor calendars, ThemePalette palette, PopupAnchor anchor)
    {
        this.Calendars = calendars;
        this.anchor = anchor;

        this.WindowStyle = WindowStyle.None;
        this.AllowsTransparency = true;
        this.Background = Brushes.Transparent;
        this.ResizeMode = ResizeMode.NoResize;
        this.SizeToContent = SizeToContent.WidthAndHeight;
        this.Left = this.Top = -32000;
        this.ShowInTaskbar = false;
        this.Topmost = true;
        this.FontFamily = new FontFamily("Segoe UI");
        this.FontSize = 14;
        this.UseLayoutRounding = true;
        this.Resources.MergedDictionaries.Add(new() { Source = new("/TaskbarClockWidget;component/Ui/PopupStyles.xaml", UriKind.Relative) });
        palette.AttachTo(this.Resources);

        this.SizeChanged += (_, _) => this.Place();
        this.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                this.Close();
            }
        };
        this.Calendars.Changed += this.Reload;
    }

    /// <summary>Окно показано или вот-вот появится: события для него ещё считаются.</summary>
    public bool IsOpen => !this.isClosed;

    protected ICalendarMonitor Calendars { get; }

    /// <summary>Показать окно, когда события посчитаны: пустое окно не мелькает.</summary>
    public async void Open()
    {
        await this.ReloadAsync();
        if (!this.isClosed)
        {
            this.Show();

            // Без активности окно не узнало бы о клике мимо и не закрылось.
            this.Activate();
        }
    }

    /// <summary>Посчитать события и показать их: при открытии и когда календари обновились.</summary>
    protected abstract Task ReloadAsync();

    /// <summary>Начать запрос событий. Пока он считается, может начаться следующий — см. <see cref="IsCurrent"/>.</summary>
    protected int BeginLoad() => ++this.loadNumber;

    /// <summary>false — после этого запроса начат новый или окно закрыли: его результат показывать нельзя.</summary>
    protected bool IsCurrent(int load) => load == this.loadNumber && !this.isClosed;

    protected override void OnClosing(CancelEventArgs e)
    {
        this.isClosing = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        this.isClosed = true;
        this.Calendars.Changed -= this.Reload;
        base.OnClosed(e);
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);

        // Закрытие само снимает активность с окна, а повторный Close в этот момент — ошибка.
        if (!this.isClosing)
        {
            this.Close();
        }
    }

    protected static void AddNote(StackPanel panel, string text, string brush)
    {
        var note = Text(text, brush, 12);
        note.TextWrapping = TextWrapping.Wrap;
        note.Margin = new Thickness(0, 2, 6, 2);
        panel.Children.Add(note);
    }

    protected static void AddEvents(StackPanel panel, IEnumerable<(CalendarSource Source, CalendarEntry Entry)> entries, DateTime day)
    {
        var events = entries.Where(item => item.Entry.IsOn(day)).ToList();
        if (events.Count == 0)
        {
            AddNote(panel, "Событий нет", "Dim");
        }

        foreach (var (source, entry) in events)
        {
            panel.Children.Add(EventRow(source, entry, day));
        }
    }

    protected void AddProblems(StackPanel panel)
    {
        foreach (var problem in this.Calendars.GetProblems())
        {
            AddNote(panel, problem, "Weekend");
        }
    }

    /// <summary>Часть события, которая приходится на этот день.</summary>
    private static string GetTime(CalendarEntry entry, DateTime day)
    {
        var startsBefore = entry.Start < day;
        var endsAfter = entry.End > day.AddDays(1);
        return (startsBefore, endsAfter) switch
        {
            _ when entry.IsAllDay => "весь день",
            (true, true) => "весь день",
            (true, false) => $"до {entry.End:HH:mm}",
            (false, true) => $"с {entry.Start:HH:mm}",
            _ when entry.Start == entry.End => $"{entry.Start:HH:mm}",
            _ => $"{entry.Start:HH:mm}–{entry.End:HH:mm}",
        };
    }

    private static Grid EventRow(CalendarSource source, CalendarEntry entry, DateTime day)
    {
        var row = new Grid { Margin = new Thickness(0, 3, 6, 3), Background = Brushes.Transparent, ToolTip = $"{source.Name}: {entry.Title}" };
        if (source.GetLink() is { } calendar && CalendarPage.Find(calendar, day) is { } page)
        {
            row.Cursor = Cursors.Hand;
            row.ToolTip += $"{Environment.NewLine}Клик — открыть календарь на {day.ToString("d MMMM", Russian)}";
            row.MouseLeftButtonUp += (_, _) => Browser.Open(page);
        }

        foreach (var width in new[] { new GridLength(12), new GridLength(86), new GridLength(1, GridUnitType.Star), GridLength.Auto })
        {
            row.ColumnDefinitions.Add(new() { Width = width });
        }

        void Add(FrameworkElement part, int column)
        {
            Grid.SetColumn(part, column);
            row.Children.Add(part);
        }

        var time = Text(GetTime(entry, day), "Text", 13);
        time.FontWeight = FontWeights.SemiBold;
        var title = Text(entry.Title.ReplaceLineEndings(" "), "Text", 13);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        Add(new Rectangle { Width = 3, RadiusX = 1.5, RadiusY = 1.5, HorizontalAlignment = HorizontalAlignment.Left, Fill = source.GetBrush() }, 0);
        Add(time, 1);
        Add(title, 2);
        if (entry.VideoLink is { } link)
        {
            var video = Text("видео", "Accent", 13);
            video.Padding = new Thickness(8, 0, 0, 0);
            video.Background = Brushes.Transparent;
            video.Cursor = Cursors.Hand;
            video.ToolTip = $"Открыть встречу на {link.Host}";
            video.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Browser.Open(link);
            };
            Add(video, 3);
        }

        return row;
    }

    private async void Reload() => await this.ReloadAsync();

    private void Place()
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var (width, height) = ((int)Math.Ceiling(this.ActualWidth * scale), (int)Math.Ceiling(this.ActualHeight * scale));
        var (x, y) = this.anchor.Place(width, height);
        NativeWindow.Move(new WindowInteropHelper(this).Handle, x, y);
    }
}
