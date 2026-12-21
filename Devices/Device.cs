namespace TaskbarClockWidget.Devices;

/// <param name="Level">Заряд в процентах; null — устройство его не сообщает.</param>
public sealed record Device(string Id, string Name, DeviceKind Kind, bool IsConnected, int? Level)
{
    /// <summary>Номер, под которым устройство было известно раньше: по нему находим режим показа, выбранный до смены номера.</summary>
    public string? OldId { get; init; }

    public bool IsAudio => this.Kind is DeviceKind.Headphones or DeviceKind.Speaker;
}
