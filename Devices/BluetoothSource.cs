using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace TaskbarClockWidget.Devices;

/// <summary>Сопряжённые Bluetooth-устройства. Заряд берём готовый — его хранит сама Windows.</summary>
public sealed class BluetoothSource : IDeviceSource
{
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    private const int HidCategory = 15;
    private const uint KeyboardBit = 0x40;
    private const uint PointingBit = 0x80;

    public async Task<List<Device>> ReadAsync()
    {
        var records = await DeviceInformation.FindAllAsync("System.Devices.DeviceInstanceId:~<\"BTH\"", [BatteryKey], DeviceInformationKind.Device);
        var levels = new List<(string Id, int Level)>();
        foreach (var record in records)
        {
            if (record.Properties.TryGetValue(BatteryKey, out var value) && value is byte level)
            {
                levels.Add((record.Id, level));
            }
        }

        var devices = new Dictionary<string, Device>();
        void Add(ulong bluetoothAddress, string name, DeviceKind kind, BluetoothConnectionStatus status)
        {
            // Заряд записан у одной из служб устройства, адрес есть в имени каждой.
            var address = bluetoothAddress.ToString("X12");
            var found = levels.FindIndex(item => item.Id.Contains(address, StringComparison.OrdinalIgnoreCase));
            var device = new Device(address, name, kind, status == BluetoothConnectionStatus.Connected, found < 0 ? null : levels[found].Level);
            if (!devices.TryGetValue(address, out var known) || (device.IsConnected && !known.IsConnected))
            {
                devices[address] = device;
            }
        }

        foreach (var info in await DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(true)))
        {
            using var device = await BluetoothDevice.FromIdAsync(info.Id);
            if (device != null)
            {
                Add(device.BluetoothAddress, info.Name, GetKind(device.ClassOfDevice), device.ConnectionStatus);
            }
        }

        foreach (var info in await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)))
        {
            using var device = await BluetoothLEDevice.FromIdAsync(info.Id);
            if (device != null)
            {
                Add(device.BluetoothAddress, info.Name, GetKind(device.Appearance), device.ConnectionStatus);
            }
        }

        return [.. devices.Values];
    }

    private static DeviceKind GetKind(BluetoothClassOfDevice type) => (type.MajorClass, type.MinorClass) switch
    {
        (BluetoothMajorClass.AudioVideo, BluetoothMinorClass.AudioVideoLoudspeaker or BluetoothMinorClass.AudioVideoPortableAudio) => DeviceKind.Speaker,
        (BluetoothMajorClass.AudioVideo, _) => DeviceKind.Headphones,
        (BluetoothMajorClass.Peripheral, _) when (type.RawValue & KeyboardBit) != 0 => DeviceKind.Keyboard,
        (BluetoothMajorClass.Peripheral, _) when (type.RawValue & PointingBit) != 0 => DeviceKind.Mouse,
        _ => DeviceKind.Other,
    };

    private static DeviceKind GetKind(BluetoothLEAppearance type) => (type.Category, type.SubCategory) switch
    {
        (HidCategory, 1) => DeviceKind.Keyboard,
        (HidCategory, 2) => DeviceKind.Mouse,
        _ => DeviceKind.Other,
    };
}
