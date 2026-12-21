using System.IO;
using NUnit.Framework;

namespace TaskbarClockWidget.Tests;

/// <summary>Журнал ошибок и файлы тестов — во временной папке, а не рядом с тестами.</summary>
[SetUpFixture]
public class TestFolder
{
    public static string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TaskbarClockWidget.Tests", Guid.NewGuid().ToString("N"));

    public static string LogPath => System.IO.Path.Combine(Path, "errors.log");

    /// <summary>Путь к файлу, которого ещё нет.</summary>
    public static string NewFile(string extension) => System.IO.Path.Combine(Path, Guid.NewGuid().ToString("N") + extension);

    [OneTimeSetUp]
    public void Create()
    {
        Directory.CreateDirectory(Path);
        Log.Paths = [LogPath];
    }

    [OneTimeTearDown]
    public void Remove() => Directory.Delete(Path, true);
}
