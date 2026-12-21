using System.IO;

namespace TaskbarClockWidget;

/// <summary>Журнал ошибок рядом с exe, а если туда нельзя писать — в профиле пользователя.</summary>
public static class Log
{
    /// <summary>Повторяющаяся ошибка не должна раздувать файл: больше этого — старое уходит в «.old».</summary>
    private const long MaxSize = 1024 * 1024;

    /// <summary>Одну и ту же ошибку пишем не чаще: сбой в опросе повторялся бы каждые несколько секунд.</summary>
    private static readonly TimeSpan RepeatTime = TimeSpan.FromMinutes(10);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, DateTime> Written = [];

    /// <summary>Куда писать: первое место, в которое получилось.</summary>
    public static string[] Paths { get; set; } = [.. Settings.DefaultPaths.Select(path => Path.Combine(Path.GetDirectoryName(path)!, "errors.log"))];

    /// <param name="where">Что делали, когда случилась ошибка.</param>
    public static void Write(string where, Exception error)
    {
        var key = $"{where}: {error.GetType().Name}: {error.Message}";
        var now = DateTime.UtcNow;

        // Пишут и поток окна, и фоновые потоки.
        lock (Gate)
        {
            if (Written.TryGetValue(key, out var last) && now - last < RepeatTime)
            {
                return;
            }

            if (Written.Count > 200)
            {
                Written.Clear();
            }

            Written[key] = now;
            var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {where}: {error}{Environment.NewLine}{Environment.NewLine}";
            _ = Paths.Any(path => TryAppend(path, text));
        }
    }

    private static bool TryAppend(string path, string text)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path) && new FileInfo(path).Length > MaxSize)
            {
                File.Move(path, path + ".old", true);
            }

            File.AppendAllText(path, text);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
