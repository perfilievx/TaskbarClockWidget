using System.IO;
using NUnit.Framework;

namespace TaskbarClockWidget.Tests;

[TestFixture]
public class LogTests
{
    [Test]
    public void Write_Error_AppendsPlaceAndExceptionToFile()
    {
        var message = Guid.NewGuid().ToString();

        Log.Write("test place", new InvalidOperationException(message));

        Assert.That(File.ReadAllText(TestFolder.LogPath), Does.Contain($"test place: System.InvalidOperationException: {message}"));
    }

    [Test]
    public void Write_SameErrorRepeated_IsWrittenOnce()
    {
        var message = Guid.NewGuid().ToString();

        Log.Write("polling", new InvalidOperationException(message));
        Log.Write("polling", new InvalidOperationException(message));

        Assert.That(File.ReadAllText(TestFolder.LogPath).Split(message).Length - 1, Is.EqualTo(1));
    }

    [Test]
    public void Write_SameErrorFromAnotherPlace_IsWrittenAgain()
    {
        var message = Guid.NewGuid().ToString();

        Log.Write("first place", new InvalidOperationException(message));
        Log.Write("second place", new InvalidOperationException(message));

        Assert.That(File.ReadAllText(TestFolder.LogPath).Split(message).Length - 1, Is.EqualTo(2));
    }
}
