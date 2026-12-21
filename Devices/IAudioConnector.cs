namespace TaskbarClockWidget.Devices;

public interface IAudioConnector
{
    /// <summary>Просит Windows подключить сопряжённое аудиоустройство; false — команда для него недоступна.</summary>
    bool TryConnect(Device device);
}
