namespace TaskbarClockWidget.Devices;

/// <param name="Level">Заряд в процентах; null — устройство его не сообщает.</param>
public sealed record Device(string Id, string Name, DeviceKind Kind, bool IsConnected, int? Level)
{
    public bool IsAudio => this.Kind is DeviceKind.Headphones or DeviceKind.Speaker;
}
