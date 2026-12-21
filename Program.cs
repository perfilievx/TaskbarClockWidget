using System.Windows;
using System.Windows.Threading;
using TaskbarClockWidget.Calendars;
using TaskbarClockWidget.Devices;
using TaskbarClockWidget.Ui;

namespace TaskbarClockWidget;

public static class Program
{
    private static readonly TimeSpan RetryTime = TimeSpan.FromSeconds(5);

    [STAThread]
    public static void Main()
    {
        using var mutex = new Mutex(true, @"Local\TaskbarClockWidget", out var isFirst);
        if (!isFirst)
        {
            return;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

        // Сбой в одном клике или опросе не должен закрывать программу: значка в трее нет, плашка просто пропала бы.
        app.DispatcherUnhandledException += (_, e) =>
        {
            Log.Write("interface", e.Exception);
            e.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Write("background task", e.Exception);
            e.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("crash", (Exception)e.ExceptionObject);
        var settings = Settings.Load(Settings.DefaultPaths);
        var monitor = new DeviceMonitor(new BluetoothSource(), new LogitechReceiverSource(), new AudioConnector(), settings);
        var calendars = new CalendarMonitor(settings, CalendarMonitor.DownloadAsync);
        var palette = new ThemePalette(settings);

        // Плашка принадлежит панели задач: перезапустился проводник — Windows закрывает и её, открываем заново.
        void Open()
        {
            WidgetWindow? window = null;
            try
            {
                window = new WidgetWindow(monitor, calendars, settings, palette);
                window.Start();
                window.Closed += (_, _) => app.Dispatcher.BeginInvoke(Open);
            }
            catch (Exception e)
            {
                // Без окна программа работала бы невидимо, и выйти из неё было бы нечем — пробуем снова.
                Log.Write("widget window", e);
                window?.Discard();
                var retry = new DispatcherTimer { Interval = RetryTime };
                retry.Tick += (_, _) =>
                {
                    retry.Stop();
                    Open();
                };
                retry.Start();
            }
        }

        app.Startup += async (_, _) =>
        {
            Open();
            await Task.WhenAll(monitor.RunAsync(), calendars.RunAsync());
        };
        app.Run();
    }
}
