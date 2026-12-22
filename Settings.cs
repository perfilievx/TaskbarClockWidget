using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskbarClockWidget;

public sealed class Settings
{
    /// <summary>Рядом с exe, а если туда нельзя писать — в профиле пользователя.</summary>
    public static readonly string[] DefaultPaths =
    [
        Path.Combine(AppContext.BaseDirectory, "settings.json"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TaskbarClockWidget", "settings.json"),
    ];

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private string[] paths = [];

    public event Action? Changed;

    // Файл могли править вручную: null вместо списка не должен ронять программу.
    public List<Zone> Zones { get; init => field = value ?? []; } = [];

    public List<CalendarSource> Calendars { get; init => field = value ?? []; } = [];

    /// <summary>Показывать плашку часов. Выключенные часы остаются в списке поясов.</summary>
    public bool ShowClocks { get; set; } = true;

    /// <summary>Показывать плашку предстоящего события.</summary>
    public bool ShowNextEvent { get; set; } = true;

    public bool ShowDevices { get; set; }

    public Theme Theme { get; set; }

    /// <summary>Режим показа по устройству; нет в списке — показываем, когда на связи.</summary>
    public Dictionary<string, DeviceMode> DeviceModes { get; init => field = value ?? []; } = [];

    /// <summary>Берёт самый новый файл, который читается.</summary>
    public static Settings Load(params string[] paths)
    {
        var existing = paths.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc);
        var loaded = existing.Select(TryReadOrKeep).FirstOrDefault(settings => settings != null) ?? new();
        loaded.paths = paths;
        loaded.Zones.RemoveAll(zone => zone == null || !TimeZoneInfo.TryFindSystemTimeZoneById(zone.Id, out _));
        loaded.Calendars.RemoveAll(source => source == null);
        if (loaded.Zones.Count == 0)
        {
            loaded.Zones.Add(new() { Id = TimeZoneInfo.Local.Id, Name = Zone.GetCity(TimeZoneInfo.Local) });
        }

        return loaded;
    }

    public DeviceMode GetMode(string deviceId) => this.DeviceModes.GetValueOrDefault(deviceId);

    /// <summary>Пишет в первое доступное место; если не вышло нигде, выбор действует до перезапуска.</summary>
    public void Save()
    {
        var json = JsonSerializer.Serialize(this, Options) + Environment.NewLine;
        if (!this.paths.Any(path => TryWrite(path, json)))
        {
            Log.Write("settings save", new IOException($"Settings were not saved, no writable place among: {string.Join("; ", this.paths)}"));
        }

        this.Changed?.Invoke();
    }

    /// <summary>Нечитаемый файл сохраняем копией «.broken»: следующее сохранение его перезапишет, а в нём могут быть календари.</summary>
    private static Settings? TryReadOrKeep(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Options);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Write($"settings {path}", e);
            try
            {
                File.Copy(path, path + ".broken", true);
            }
            catch (Exception copyError) when (copyError is IOException or UnauthorizedAccessException)
            {
                Log.Write($"settings copy {path}", copyError);
            }

            return null;
        }
    }

    /// <summary>Сначала во временный файл, потом замена: при сбое посередине старый файл остаётся целым.</summary>
    private static bool TryWrite(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, text);
            File.Move(temporary, path, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
