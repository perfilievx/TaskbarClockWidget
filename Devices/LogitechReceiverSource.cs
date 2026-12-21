using System.Text;
using System.Text.RegularExpressions;
using Windows.Devices.Enumeration;

namespace TaskbarClockWidget.Devices;

/// <summary>Устройства за USB-приёмником Logitech, протокол HID++. Подключённые по Bluetooth видит <see cref="BluetoothSource"/>.</summary>
public sealed partial class LogitechReceiverSource : IDeviceSource
{
    private const string HidSelector = "System.Devices.InterfaceClassGuid:=\"{4d1e55b2-f16f-11cf-88cb-001111000030}\" AND System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True";
    private const byte Receiver = 0xFF;
    private const string OldProtocol = "8F:01";

    private static readonly TimeSpan SleepTime = TimeSpan.FromHours(1);

    private readonly Dictionary<string, (Device Device, DateTime SeenAt)> seen = [];

    public async Task<List<Device>> ReadAsync()
    {
        var interfaces = await DeviceInformation.FindAllAsync(HidSelector);
        var result = new List<Device>();

        // Короткие и длинные сообщения идут через соседние коллекции одного интерфейса, отличаются только номером &colNN.
        var groups = interfaces.Where(item => item.Id.Contains("vid_046d", StringComparison.OrdinalIgnoreCase)).GroupBy(item => Collection().Replace(item.Id, "$1$2"));
        foreach (var group in groups)
        {
            using var channel = HidppChannel.Open(group.Select(item => item.Id));

            // На этот запрос отвечает само устройство (подключено кабелем), приёмник сообщает, что не понимает его.
            if (channel == null || (await channel.AskAsync(Receiver, 0, 0x1A, 0, 0, 0x5A)).Error != OldProtocol)
            {
                continue;
            }

            for (byte slot = 1; slot <= 6; slot++)
            {
                // Номер по порту и слоту менялся, стоило переставить приёмник; серийный номер — постоянный.
                var portId = $"{group.Key}/{slot}";
                var serial = await ReadSerialAsync(channel, slot);
                if (await this.ReadSlotAsync(channel, slot, serial == null ? portId : $"logitech-{serial}") is { } device)
                {
                    result.Add(serial == null ? device : device with { OldId = portId });
                }
            }
        }

        return result;
    }

    private static async Task<int?> ReadLevelAsync(HidppChannel channel, byte slot)
    {
        if (await FindFeatureAsync(channel, slot, 0x1004) is { } unified)
        {
            var status = (await channel.AskAsync(slot, unified, 0x1A)).Data;
            return status == null ? null : status[4] > 0 ? status[4] : FromFlags(status[5]);
        }

        if (await FindFeatureAsync(channel, slot, 0x1000) is { } battery)
        {
            var status = (await channel.AskAsync(slot, battery, 0x0A)).Data;
            return status == null || status[4] == 0 ? null : status[4];
        }

        return null;
    }

    private static async Task<int?> ReadOldLevelAsync(HidppChannel channel, byte slot)
    {
        if ((await channel.AskAsync(slot, 0x81, 0x0D)).Data is { } percent)
        {
            return percent[4];
        }

        var level = (await channel.AskAsync(slot, 0x81, 0x07)).Data;
        return level?[4] switch { >= 7 => 100, >= 5 => 60, >= 3 => 20, >= 1 => 5, _ => null };
    }

    private static int? FromFlags(byte flags) => (flags & 8) != 0 ? 100 : (flags & 4) != 0 ? 60 : (flags & 2) != 0 ? 20 : (flags & 1) != 0 ? 5 : null;

    private static async Task<byte?> FindFeatureAsync(HidppChannel channel, byte slot, int id)
    {
        var data = (await channel.AskAsync(slot, 0, 0x0A, (byte)(id >> 8), (byte)id)).Data;
        return data == null || data[4] == 0 ? null : data[4];
    }

    private static async Task<(string? Name, DeviceKind Kind)> ReadNameAsync(HidppChannel channel, byte slot)
    {
        if (await FindFeatureAsync(channel, slot, 0x0005) is not { } feature || (await channel.AskAsync(slot, feature, 0x0A)).Data is not { } count)
        {
            return (null, DeviceKind.Other);
        }

        var name = new StringBuilder();
        while (name.Length < count[4] && (await channel.AskAsync(slot, feature, 0x1A, (byte)name.Length)).Data is { } part)
        {
            var text = Encoding.ASCII.GetString(part, 4, Math.Min(part.Length - 4, count[4] - name.Length)).TrimEnd('\0');
            if (text.Length == 0)
            {
                break;
            }

            name.Append(text);
        }

        var type = (await channel.AskAsync(slot, feature, 0x2A)).Data;
        return (name.Length > 0 ? name.ToString() : null, type?[4] switch { 0 => DeviceKind.Keyboard, 3 or 5 => DeviceKind.Mouse, _ => DeviceKind.Other });
    }

    /// <summary>Серийный номер устройства из памяти приёмника: отдаётся, даже когда устройство спит.</summary>
    /// <returns>null — слот пуст или приёмник номер не отдаёт.</returns>
    private static async Task<string?> ReadSerialAsync(HidppChannel channel, byte slot)
    {
        var info = (await channel.AskAsync(Receiver, 0x83, 0xB5, (byte)(0x30 + slot - 1))).Data;
        return info is { Length: > 8 } && info.AsSpan(5, 4).ContainsAnyExcept((byte)0) ? Convert.ToHexString(info, 5, 4) : null;
    }

    private async Task<Device?> ReadSlotAsync(HidppChannel channel, byte slot, string id)
    {
        var paired = (await channel.AskAsync(Receiver, 0x83, 0xB5, (byte)(0x40 + slot - 1))).Data;
        var pairedName = paired is { Length: > 6 } && paired[5] is > 0 and <= 14 ? Encoding.ASCII.GetString(paired, 6, paired[5]) : null;
        var ping = await channel.AskAsync(slot, 0, 0x1A, 0, 0, 0x5A);
        if (ping.Data != null)
        {
            var (name, kind) = await ReadNameAsync(channel, slot);
            return this.Remember(new(id, name ?? pairedName ?? "Logitech", kind, true, await ReadLevelAsync(channel, slot)));
        }

        // Ответ «не понимаю» от самого устройства значит, что оно на связи, но со старым протоколом.
        if (ping.Error == OldProtocol)
        {
            return this.Remember(new(id, pairedName ?? "Logitech", DeviceKind.Other, true, await ReadOldLevelAsync(channel, slot)));
        }

        // Спящие мышь и клавиатура не отвечают — какое-то время показываем последний заряд.
        if (this.seen.TryGetValue(id, out var last))
        {
            return last.Device with { IsConnected = DateTime.UtcNow - last.SeenAt < SleepTime };
        }

        return pairedName == null ? null : new Device(id, pairedName, DeviceKind.Other, false, null);
    }

    private Device Remember(Device device)
    {
        this.seen[device.Id] = (device, DateTime.UtcNow);
        return device;
    }

    [GeneratedRegex(@"^(.*?#[^#]*?)(?:&col[0-9a-f]+)?(#[^#]*)&[0-9a-f]+#\{.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Collection();
}
