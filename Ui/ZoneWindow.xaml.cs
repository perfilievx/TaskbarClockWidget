using System.Windows;

namespace TaskbarClockWidget.Ui;

public partial class ZoneWindow : Window
{
    public ZoneWindow(ThemePalette palette)
    {
        this.InitializeComponent();
#pragma warning disable WPF0001 // Готовые темы WPF помечены как экспериментальные.
        this.ThemeMode = palette.IsLight ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
        var zones = TimeZoneInfo.GetSystemTimeZones();
        this.ZoneList.ItemsSource = zones;
        this.SearchBox.TextChanged += (_, _) => this.ZoneList.ItemsSource = zones
            .Where(zone => zone.DisplayName.Contains(this.SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList();
        this.ZoneList.SelectionChanged += (_, _) =>
            this.NameBox.Text = this.ZoneList.SelectedItem is TimeZoneInfo zone ? Zone.GetCity(zone) : "";
        this.NameBox.TextChanged += (_, _) => this.AddButton.IsEnabled = this.ZoneList.SelectedItem != null && this.NameBox.Text.Trim() != "";
        this.AddButton.Click += (_, _) =>
        {
            this.Result = new() { Id = ((TimeZoneInfo)this.ZoneList.SelectedItem!).Id, Name = this.NameBox.Text.Trim() };
            this.DialogResult = true;
        };
        this.Loaded += (_, _) =>
        {
            this.Activate();
            this.SearchBox.Focus();
        };
    }

    public Zone? Result { get; private set; }
}
