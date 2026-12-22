using NUnit.Framework;
using TaskbarClockWidget.Devices;

namespace TaskbarClockWidget.Tests.Devices;

[TestFixture]
public class DeviceMonitorTests
{
    private static readonly Device Keyboard = new("kbd", "Keys", DeviceKind.Keyboard, true, 80);
    private static readonly Device SilentMouse = new("mouse", "Mouse", DeviceKind.Mouse, true, null);
    private static readonly Device Headphones = new("phones", "Phones", DeviceKind.Headphones, false, null);

    [Test]
    public async Task Shown_DefaultMode_OnlyConnectedDevicesWithKnownLevel()
    {
        var monitor = await ReadAsync(NewSettings(), [Keyboard, SilentMouse, Headphones], []);

        Assert.That(monitor.Shown, Is.EqualTo(new[] { Keyboard }));
    }

    [Test]
    public async Task Shown_ModeAlways_ShowsDeviceThatIsOff()
    {
        var settings = NewSettings();
        settings.DeviceModes[Headphones.Id] = DeviceMode.Always;

        var monitor = await ReadAsync(settings, [Keyboard, Headphones], []);

        Assert.That(monitor.Shown, Is.EquivalentTo(new[] { Keyboard, Headphones }));
    }

    [Test]
    public async Task Shown_ModeNever_HidesConnectedDevice()
    {
        var settings = NewSettings();
        settings.DeviceModes[Keyboard.Id] = DeviceMode.Never;

        var monitor = await ReadAsync(settings, [Keyboard], []);

        Assert.That(monitor.Shown, Is.Empty);
    }

    [Test]
    public async Task Devices_BothSources_SortedByKindThenName()
    {
        var receiverMouse = new Device("r1", "Anywhere", DeviceKind.Mouse, true, 50);

        var monitor = await ReadAsync(NewSettings(), [SilentMouse, Headphones], [receiverMouse, Keyboard]);

        Assert.That(monitor.Devices, Is.EqualTo(new[] { Keyboard, receiverMouse, SilentMouse, Headphones }));
    }

    [Test]
    public async Task Shown_DevicesTurnedOff_IsEmpty()
    {
        var settings = NewSettings();
        var monitor = await ReadAsync(settings, [Keyboard], []);

        settings.ShowDevices = false;

        Assert.That(monitor.Shown, Is.Empty);
    }

    [Test]
    public async Task Read_DeviceGotNewId_ModeChosenUnderOldIdIsKept()
    {
        var settings = NewSettings();
        settings.DeviceModes["usb-port-3/1"] = DeviceMode.Never;
        var mouse = new Device("logitech-1A2B3C4D", "Mouse", DeviceKind.Mouse, true, 50) { OldId = "usb-port-3/1" };

        var monitor = await ReadAsync(settings, [], [mouse]);

        Assert.Multiple(() =>
        {
            Assert.That(monitor.Shown, Is.Empty);
            Assert.That(settings.DeviceModes.Keys, Is.EqualTo(new[] { "logitech-1A2B3C4D" }));
        });
    }

    [Test]
    public async Task RunAsync_FirstRead_ShowsSearchMessageUntilDevicesAreRead()
    {
        var monitor = new DeviceMonitor(new FakeSource([Keyboard]), new FakeSource([]), new FakeConnector(), NewSettings());
        var messages = new List<string?>();
        var done = new TaskCompletionSource();
        monitor.Changed += () =>
        {
            messages.Add(monitor.Message);
            if (monitor.HasRead && monitor.Message == null)
            {
                done.TrySetResult();
            }
        };

        _ = monitor.RunAsync();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That((messages[0], messages[^1]), Is.EqualTo(("Поиск беспроводных устройств…", (string?)null)));
    }

    private static Settings NewSettings()
    {
        var settings = TaskbarClockWidget.Settings.Load(TestFolder.NewFile(".json"));
        settings.ShowDevices = true;
        return settings;
    }

    /// <summary>Монитор после первого чтения устройств.</summary>
    private static async Task<DeviceMonitor> ReadAsync(Settings settings, Device[] bluetooth, Device[] receiver)
    {
        var monitor = new DeviceMonitor(new FakeSource(bluetooth), new FakeSource(receiver), new FakeConnector(), settings);
        var read = new TaskCompletionSource();
        monitor.Changed += () =>
        {
            if (monitor.HasRead)
            {
                read.TrySetResult();
            }
        };
        _ = monitor.RunAsync();
        await read.Task;
        return monitor;
    }

    private sealed class FakeSource(Device[] devices) : IDeviceSource
    {
        public Task<List<Device>> ReadAsync() => Task.FromResult(devices.ToList());
    }

    private sealed class FakeConnector : IAudioConnector
    {
        public bool TryConnect(Device device) => true;
    }
}
