using System.IO;

namespace TaskbarClockWidget;

/// <summary>Журнал ошибок рядом с exe, а если туда нельзя писать — в профиле пользователя.</summary>
public static class Log
{
    /// <summary>Повторяющаяся ошибка не должна раздувать файл: больше этого — старое уходит в «.old».</summary>
    private const long MaxSize = 1024 * 1024;

    private static readonly string[] Paths = [.. Settings.DefaultPaths.Select(path => Path.Combine(Path.GetDirectoryName(path)!, "errors.log"))];

    public static void Write(string where, Exception error)
    {
        var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {where}: {error}{Environment.NewLine}{Environment.NewLine}";
        _ = Paths.Any(path => TryAppend(path, text));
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
