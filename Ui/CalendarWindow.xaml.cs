using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Shell;
using static TaskbarClockWidget.Ui.UiText;

namespace TaskbarClockWidget.Ui;

/// <summary>Календарь на месяц и события выбранного дня.</summary>
public partial class CalendarWindow : PopupWindow
{
    private const int WeekCount = 6;
    private const int MaxDots = 4;

    private readonly DateTime today;
    private readonly TimeZoneInfo zone;
    private List<(CalendarSource Source, CalendarEntry Entry)> entries = [];
    private DateTime month;
    private DateTime monday;
    private DateTime selected;

    /// <param name="zone">Пояс часов, по которым кликнули: в нём показываем время событий.</param>
    public CalendarWindow(DateTime today, TimeZoneInfo zone, ICalendarMonitor calendars, ThemePalette palette, PopupAnchor anchor)
        : base(calendars, palette, anchor)
    {
        this.InitializeComponent();
        this.today = today;
        this.selected = today;
        this.zone = zone;
        this.month = new(today.Year, today.Month, 1);

        this.PreviousButton.MouseLeftButtonUp += async (_, _) => await this.ShowMonthAsync(this.month.AddMonths(-1));
        this.NextButton.MouseLeftButtonUp += async (_, _) => await this.ShowMonthAsync(this.month.AddMonths(1));
        this.ReturnLink.MouseLeftButtonUp += async (_, _) =>
        {
            this.selected = today;
            await this.ShowMonthAsync(today);
        };
    }

    protected override Task ReloadAsync() => this.ShowMonthAsync(this.month);

    private static Border Cell(string text, string brush, double height, double size)
    {
        var block = Text(text, brush, size);
        block.HorizontalAlignment = HorizontalAlignment.Center;
        return new() { Child = block, Height = height };
    }

    private static bool IsWeekend(DateTime day) => day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    private async Task ShowMonthAsync(DateTime day)
    {
        // Месяц меняем сразу, не дожидаясь событий: быстрые клики по стрелке листают от него.
        this.month = new(day.Year, day.Month, 1);
        var first = this.month.AddDays(-(((int)this.month.DayOfWeek + 6) % 7));
        var (end, chosen, load) = (first.AddDays(WeekCount * 7), this.selected, this.BeginLoad());
        var loaded = await this.Calendars.GetEntriesAsync(first, end, this.zone);

        // Выбранный день может остаться в другом месяце: его события тоже нужны.
        if (chosen < first || chosen >= end)
        {
            loaded.AddRange(await this.Calendars.GetEntriesAsync(chosen, chosen.AddDays(1), this.zone));
        }

        if (!this.IsCurrent(load))
        {
            return;
        }

        (this.monday, this.entries) = (first, loaded);
        this.Redraw();
    }

    /// <summary>Показать по уже посчитанным событиям: расчёт повторов по большому календарю не мгновенный.</summary>
    private void Redraw()
    {
        this.ShowDays(this.monday);
        this.ShowEvents();
    }

    private void ShowDays(DateTime monday)
    {
        var title = this.month.ToString("MMMM yyyy", Russian);
        this.MonthTitle.Text = Capitalize(title);
        this.Days.Children.Clear();

        for (var i = 0; i < 7; i++)
        {
            this.Days.Children.Add(Cell(monday.AddDays(i).ToString("ddd", Russian), "Dim", 24, 12));
        }

        // Всегда шесть недель, чтобы при листании окно не меняло высоту.
        for (var i = 0; i < WeekCount * 7; i++)
        {
            this.Days.Children.Add(this.DayCell(monday.AddDays(i)));
        }
    }

    private Border DayCell(DateTime day)
    {
        var isToday = day == this.today;
        var number = Cell(day.Day.ToString(Russian), isToday ? "Plate" : IsWeekend(day) ? "Weekend" : "Text", 28, 14);
        number.Width = number.Height;
        number.CornerRadius = new CornerRadius(number.Height / 2);
        number.VerticalAlignment = VerticalAlignment.Top;
        if (isToday)
        {
            number.SetResourceReference(Border.BackgroundProperty, "Accent");
        }

        var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        foreach (var source in this.entries.Where(item => item.Entry.IsOn(day)).Select(item => item.Source).Distinct().Take(MaxDots))
        {
            dots.Children.Add(new Ellipse { Width = 4, Height = 4, Margin = new Thickness(1, 0, 1, 0), Fill = source.GetBrush() });
        }

        var cell = new Border { Child = new Grid { Children = { number, dots } }, Height = 33, Background = Brushes.Transparent, Opacity = day.Month == this.month.Month ? 1 : 0.4 };
        if (!this.Calendars.HasShown)
        {
            return cell;
        }

        if (day == this.selected && !isToday)
        {
            number.BorderThickness = new Thickness(1.5);
            number.SetResourceReference(Border.BorderBrushProperty, "Accent");
        }

        cell.Cursor = Cursors.Hand;
        cell.MouseLeftButtonUp += (_, _) =>
        {
            // День из видимых шести недель: его события уже посчитаны.
            this.selected = day;
            this.Redraw();
        };
        return cell;
    }

    private void ShowEvents()
    {
        var isToday = this.selected == this.today;
        var title = this.selected.ToString("dddd, d MMMM", Russian);
        this.DayTitle.Text = isToday ? $"Сегодня {title}" : Capitalize(title);
        this.ReturnLink.Visibility = isToday && this.month.Month == this.today.Month && this.month.Year == this.today.Year ? Visibility.Collapsed : Visibility.Visible;

        // Высота списка постоянная, иначе при выборе дня календарь прыгал бы под курсором.
        this.EventArea.Visibility = this.Calendars.HasShown ? Visibility.Visible : Visibility.Collapsed;
        this.EventArea.ScrollToTop();
        this.Events.Children.Clear();
        this.AddProblems(this.Events);
        if (!this.zone.HasSameRules(TimeZoneInfo.Local))
        {
            AddNote(this.Events, $"Время событий: {Zone.GetCity(this.zone)}", "Dim");
        }

        AddEvents(this.Events, this.entries, this.selected);
    }
}
