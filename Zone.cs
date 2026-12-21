namespace TaskbarClockWidget;

public sealed class Zone
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public bool IsShown { get; set; } = true;

    /// <summary>«(UTC+03:00) Москва, Санкт-Петербург» → «Москва».</summary>
    public static string GetCity(TimeZoneInfo zone) => zone.DisplayName[(zone.DisplayName.IndexOf(')') + 1)..].Split(',')[0].Trim();
}
