namespace TaskbarClockWidget.Devices;

public interface IDeviceSource
{
    Task<List<Device>> ReadAsync();
}
