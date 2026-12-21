namespace TaskbarClockWidget.Devices;

/// <summary>Опрашивает устройства и подключает наушники. Работает в потоке интерфейса.</summary>
public interface IDeviceMonitor
{
    /// <summary>Изменились устройства или надпись.</summary>
    event Action? Changed;

    /// <summary>Все сопряжённые устройства: сначала по виду, потом по имени.</summary>
    IEnumerable<Device> Devices { get; }

    /// <summary>Устройства для плашки: с учётом настройки показа и режима каждого устройства.</summary>
    IEnumerable<Device> Shown { get; }

    /// <summary>Что сейчас происходит («Обновляю…», «Подключаю…»); null — ничего.</summary>
    string? Message { get; }

    /// <summary>Устройства прочитаны хотя бы раз: до этого рано говорить, что их нет.</summary>
    bool HasRead { get; }

    /// <summary>Опрашивать устройства, пока работает программа.</summary>
    Task RunAsync();

    /// <summary>Заново читает устройства и подключает наушники и колонки с режимом «Всегда», если ни одни ещё не подключены.</summary>
    Task RefreshAsync();

    /// <summary>Подключает одно устройство, даже если другие уже подключены.</summary>
    Task ConnectAsync(Device target);
}
