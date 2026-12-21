using System.Windows;
using System.Windows.Controls;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Shell;

namespace TaskbarClockWidget.Ui;

/// <summary>Подключение календаря Google или Яндекса по закрытой ссылке. Ссылка проверяется сразу после вставки.</summary>
public partial class CalendarSourceWindow : Window
{
    private const string GooglePage = "https://calendar.google.com/calendar/r/settings";
    private const string YandexPage = "https://calendar.yandex.ru";

    private readonly ICalendarMonitor monitor;
    private readonly Settings settings;
    private Uri? checkedLink;
    private int checkNumber;

    public CalendarSourceWindow(ThemePalette palette, ICalendarMonitor monitor, Settings settings)
    {
        this.InitializeComponent();
#pragma warning disable WPF0001 // Готовые темы WPF помечены как экспериментальные.
        this.ThemeMode = palette.IsLight ? ThemeMode.Light : ThemeMode.Dark;
#pragma warning restore WPF0001
        palette.AttachTo(this.Resources);
        this.monitor = monitor;
        this.settings = settings;

        this.GoogleLink.Click += (_, _) => Browser.Open(new(GooglePage));
        this.YandexLink.Click += (_, _) => Browser.Open(new(YandexPage));
        this.YandexButton.Checked += (_, _) => this.ShowHint(isYandex: true);
        this.GoogleButton.Checked += (_, _) => this.ShowHint(isYandex: false);
        this.LinkBox.TextChanged += async (_, _) => await this.CheckLinkAsync();
        this.NameBox.TextChanged += (_, _) => this.UpdateButton();
        this.AddButton.Click += (_, _) =>
        {
            this.Result = new() { Name = this.NameBox.Text.Trim(), Color = CalendarColors.GetFree(settings.Calendars), EncryptedLink = CalendarSource.Encrypt(this.checkedLink!) };
            this.DialogResult = true;
        };
        this.Loaded += (_, _) =>
        {
            this.Activate();
            this.LinkBox.Focus();
        };
    }

    public CalendarSource? Result { get; private set; }

    private static bool IsPublicGoogleLink(Uri link) => CalendarPage.IsGoogle(link) && link.AbsolutePath.Contains("/public/");

    private void ShowHint(bool isYandex)
    {
        this.GoogleHint.Visibility = isYandex ? Visibility.Collapsed : Visibility.Visible;
        this.YandexHint.Visibility = isYandex ? Visibility.Visible : Visibility.Collapsed;
        this.LinkBox.Focus();
    }

    /// <summary>Что не так с текстом, который видно и без загрузки.</summary>
    private string? GetProblem(string text, out Uri? link)
    {
        // Так начинаются ссылки на календарь, которые открывает программа, а не браузер.
        const string Webcal = "webcal://";
        text = text.StartsWith(Webcal, StringComparison.OrdinalIgnoreCase) ? "https://" + text[Webcal.Length..] : text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out link) || link.Scheme != Uri.UriSchemeHttps)
        {
            return "Это не ссылка. Нужен адрес, который начинается с https:// (пункт 4).";
        }

        // Вставили ссылку другого сервиса: показываем подсказку для него.
        (CalendarPage.IsYandex(link) ? this.YandexButton : CalendarPage.IsGoogle(link) ? this.GoogleButton : null)?.IsChecked = true;
        if (CalendarPage.IsYandex(link) && !link.AbsolutePath.EndsWith("/ics.xml", StringComparison.OrdinalIgnoreCase))
        {
            var name = link.Host.StartsWith("caldav", StringComparison.OrdinalIgnoreCase) ? "ссылка CalDAV, она"
                : link.AbsolutePath.EndsWith("/html.xml", StringComparison.OrdinalIgnoreCase) ? "ссылка HTML, она" : "адрес страницы календаря, он";
            return $"Это {name} не подойдёт. Скопируй ссылку из строки iCal на вкладке «Экспорт» (пункт 4).";
        }

        if (CalendarPage.IsGoogle(link) && !link.AbsolutePath.EndsWith(".ics", StringComparison.OrdinalIgnoreCase))
        {
            return "Это адрес страницы календаря, а не закрытая ссылка. Нужна ссылка, которая заканчивается на .ics (пункт 4).";
        }

        var added = link;
        return this.settings.Calendars.Exists(source => source.GetLink() == added) ? "Этот календарь уже добавлен." : null;
    }

    private async Task CheckLinkAsync()
    {
        var number = ++this.checkNumber;
        var text = this.LinkBox.Text.Trim();
        this.checkedLink = null;
        this.LinkHint.Visibility = this.LinkBox.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        this.NamePanel.Visibility = Visibility.Collapsed;
        this.UpdateButton();
        if (text == "")
        {
            this.Status.Visibility = Visibility.Collapsed;
            return;
        }

        if (this.GetProblem(text, out var link) is { } problem)
        {
            this.ShowStatus(problem, "Weekend");
            return;
        }

        this.ShowStatus("Проверяю ссылку…", "Dim");
        try
        {
            // Пауза, чтобы при наборе вручную не проверять каждую букву.
            await Task.Delay(400);
            if (number != this.checkNumber)
            {
                return;
            }

            var feed = await this.monitor.LoadAsync(link!);

            // Считаем в фоне: поток окна занимать нельзя.
            var count = await Task.Run(() => feed.GetEntries(DateTime.Today, DateTime.Today.AddMonths(1), TimeZoneInfo.Local).Count);
            if (number != this.checkNumber)
            {
                return;
            }

            this.checkedLink = link;
            this.NameBox.Text = feed.Name != "" ? feed.Name : CalendarPage.IsYandex(link!) ? "Яндекс" : "";
            this.NamePanel.Visibility = Visibility.Visible;
            this.ShowStatus($"✓ Календарь найден, событий на ближайший месяц: {count}", "Good");
            this.UpdateButton();
        }
        catch (CalendarLoadException e)
        {
            if (number == this.checkNumber)
            {
                this.ShowStatus(IsPublicGoogleLink(link!)
                    ? "Это «Общедоступный адрес», а календарь закрыт. Скопируй «Закрытый адрес в формате iCal» (пункт 4)."
                    : $"Не получилось: {e.Message}.", "Weekend");
            }
        }
    }

    private void ShowStatus(string text, string brush)
    {
        this.Status.Text = text;
        this.Status.SetResourceReference(TextBlock.ForegroundProperty, brush);
        this.Status.Visibility = Visibility.Visible;
    }

    private void UpdateButton() => this.AddButton.IsEnabled = this.checkedLink != null && this.NameBox.Text.Trim() != "";
}
