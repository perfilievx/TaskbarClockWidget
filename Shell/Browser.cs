using System.Diagnostics;

namespace TaskbarClockWidget.Shell;

public static class Browser
{
    /// <summary>Открыть страницу программой по умолчанию. Не ждёт запуска: поток окна занимать нельзя.</summary>
    public static void Open(Uri page) => Task.Run(() =>
    {
        try
        {
            Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e)
        {
            // Адрес целиком в журнал не пишем: в нём может быть код встречи или почта.
            Log.Write($"open {page.Scheme}://{page.Host}", e);
        }
    });
}
