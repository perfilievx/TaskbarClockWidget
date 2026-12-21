namespace TaskbarClockWidget;

public sealed class Zone
{
    // Файл настроек могли править вручную: null вместо текста не должен ронять программу.
    public string Id { get; init => field = value ?? ""; } = "";

    public string Name { get; init => field = value ?? ""; } = "";

    public bool IsShown { get; set; } = true;

    /// <summary>«(UTC+03:00) Москва, Санкт-Петербург» → «Москва».</summary>
    public static string GetCity(TimeZoneInfo zone) => zone.DisplayName[(zone.DisplayName.IndexOf(')') + 1)..].Split(',')[0].Trim();
}
