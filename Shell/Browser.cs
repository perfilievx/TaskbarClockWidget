using System.Diagnostics;

namespace TaskbarClockWidget.Shell;

public static class Browser
{
    public static void Open(Uri page) => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true });
}
