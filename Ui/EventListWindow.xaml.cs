using System.Windows;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Shell;
using static TaskbarClockWidget.Ui.UiText;

namespace TaskbarClockWidget.Ui;

/// <summary>События на сегодня и два следующих дня, время — в поясе компьютера.</summary>
public partial class EventListWindow : PopupWindow
{
    private const int DayCount = 3;

    public EventListWindow(ICalendarMonitor calendars, ThemePalette palette, PopupAnchor anchor)
        : base(calendars, palette, anchor)
    {
        this.InitializeComponent();
    }

    protected override async Task ReloadAsync()
    {
        var now = DateTime.Now;
        var load = this.BeginLoad();
        var all = await this.Calendars.GetEntriesAsync(now.Date, now.Date.AddDays(DayCount), TimeZoneInfo.Local);
        if (!this.IsCurrent(load))
        {
            return;
        }

        // Закончившиеся события здесь только мешали бы, их видно в календаре.
        var entries = all.Where(item => item.Entry.IsAllDay || item.Entry.End > now || item.Entry.Start >= now).ToList();
        this.Events.Children.Clear();
        this.AddProblems(this.Events);
        for (var i = 0; i < DayCount; i++)
        {
            var day = now.Date.AddDays(i);
            var date = day.ToString("dddd, d MMMM", Russian);
            var title = Text(i switch { 0 => $"Сегодня, {date}", 1 => $"Завтра, {date}", _ => Capitalize(date) }, "Dim", 13);
            title.Margin = new Thickness(0, i == 0 ? 0 : 12, 0, 3);
            this.Events.Children.Add(title);
            AddEvents(this.Events, entries, day);
        }
    }
}
