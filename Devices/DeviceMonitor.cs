using System.Diagnostics;

namespace TaskbarClockWidget.Devices;

/// <inheritdoc/>
public sealed class DeviceMonitor(IDeviceSource bluetooth, IDeviceSource receiver, IAudioConnector connector, Settings settings) : IDeviceMonitor
{
    /// <summary>Заряд меняется медленно, а чтение Bluetooth заметно нагружает процессор. Клик по плашке читает сразу.</summary>
    private static readonly TimeSpan BluetoothPeriod = TimeSpan.FromSeconds(30);

    /// <summary>Чтение приёмника самое дорогое из опросов, а спящее устройство и так показывается с последним зарядом.</summary>
    private static readonly TimeSpan ReceiverPeriod = TimeSpan.FromMinutes(3);

    private const string SearchMessage = "Поиск беспроводных устройств…";

    /// <summary>Чтение занимает доли секунды, за это время надпись не успеть прочитать.</summary>
    private static readonly TimeSpan MessageTime = TimeSpan.FromSeconds(3);

    private readonly SemaphoreSlim gate = new(1);
    private List<Device> bluetoothDevices = [];
    private List<Device> receiverDevices = [];
    private DateTime receiverReadAt;
    private bool isRefreshing;
    private Func<List<Device>>? queuedConnect;

    /// <inheritdoc/>
    public event Action? Changed;

    /// <inheritdoc/>
    public IEnumerable<Device> Devices => this.bluetoothDevices.Concat(this.receiverDevices).OrderBy(device => device.Kind).ThenBy(device => device.Name);

    /// <inheritdoc/>
    public IEnumerable<Device> Shown => settings.ShowDevices
        ? this.Devices.Where(device => settings.GetMode(device.Id) switch
        {
            DeviceMode.Always => true,
            DeviceMode.Never => false,
            _ => device.IsConnected && device.Level != null,
        }) : [];

    /// <inheritdoc/>
    public string? Message { get; private set; }

    /// <inheritdoc/>
    public bool HasRead { get; private set; }

    /// <inheritdoc/>
    public async Task RunAsync()
    {
        using var timer = new PeriodicTimer(BluetoothPeriod);
        do
        {
            try
            {
                if (settings.ShowDevices)
                {
                    // Первое чтение занимает секунды: без надписи казалось бы, что плашка пропала.
                    if (!this.HasRead && !this.isRefreshing)
                    {
                        this.SetMessage(SearchMessage);
                    }

                    await this.ReadAsync(DateTime.UtcNow - this.receiverReadAt >= ReceiverPeriod);

                    // Надпись идущего обновления по клику не трогаем: оно уберёт её само.
                    if (this.Message != null && !this.isRefreshing)
                    {
                        this.SetMessage(null);
                    }
                }
            }
            catch (Exception e)
            {
                // Один сбой не должен останавливать опрос навсегда.
                Log.Write("device polling", e);
            }
        }
        while (await timer.WaitForNextTickAsync());
    }

    /// <inheritdoc/>
    public Task RefreshAsync() => this.RefreshAsync(() => this.bluetoothDevices.Exists(device => device.IsAudio && device.IsConnected)
        ? [] : this.bluetoothDevices.FindAll(device => device.IsAudio && settings.GetMode(device.Id) == DeviceMode.Always));

    /// <inheritdoc/>
    public Task ConnectAsync(Device target)
    {
        List<Device> GetTarget() => this.bluetoothDevices.FindAll(device => device.Id == target.Id && device.IsAudio && !device.IsConnected);
        if (this.isRefreshing)
        {
            // Просьбу подключить не теряем: выполним её, когда закончится идущее обновление.
            this.queuedConnect = GetTarget;
            return Task.CompletedTask;
        }

        return this.RefreshAsync(GetTarget);
    }

    private async Task RefreshAsync(Func<List<Device>> getTargets)
    {
        if (this.isRefreshing || !settings.ShowDevices)
        {
            return;
        }

        this.isRefreshing = true;
        try
        {
            for (var next = getTargets; next != null; next = this.TakeQueuedConnect())
            {
                var messageTime = Task.Delay(MessageTime);
                this.SetMessage(this.Shown.Any() ? "Обновляю…" : SearchMessage);
                await this.ReadAsync(true);
                var targets = next();
                if (targets.Count == 0)
                {
                    await messageTime;
                }

                var error = await this.ConnectAsync(targets);
                if (error != null)
                {
                    this.SetMessage(error);
                    await Task.Delay(TimeSpan.FromSeconds(5));
                }
            }
        }
        finally
        {
            this.isRefreshing = false;
            this.queuedConnect = null;
            this.SetMessage(null);
        }
    }

    private Func<List<Device>>? TakeQueuedConnect()
    {
        var queued = this.queuedConnect;
        this.queuedConnect = null;
        return queued;
    }

    private static async Task<List<Device>> ReadSafelyAsync(IDeviceSource source, List<Device> previous)
    {
        try
        {
            return await Task.Run(source.ReadAsync);
        }
        catch (Exception e)
        {
            // Bluetooth выключен или приёмник вынули во время чтения — следующий опрос прочитает заново.
            Log.Write($"device source {source.GetType().Name}", e);
            return [.. previous.Select(device => device with { IsConnected = false })];
        }
    }

    private async Task<string?> ConnectAsync(List<Device> targets)
    {
        if (targets.Count == 0)
        {
            return null;
        }

        this.SetMessage("Подключаю…");
        var sent = await Task.Run(() => targets.FindAll(this.TryConnect));
        if (sent.Count == 0)
        {
            await Task.Run(() => Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true })?.Dispose());
            return "Подключите в окне Windows";
        }

        for (var i = 0; i < 12; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(1));
            await this.ReadAsync(false);
            if (this.bluetoothDevices.Exists(device => device.IsConnected && sent.Exists(target => target.Id == device.Id)))
            {
                return null;
            }
        }

        return sent.Count == 1 ? $"Не удалось подключить {sent[0].Name}" : "Наушники не подключились";
    }

    private bool TryConnect(Device device)
    {
        try
        {
            return connector.TryConnect(device);
        }
        catch (Exception e)
        {
            Log.Write($"connect {device.Kind}", e);
            return false;
        }
    }

    private async Task ReadAsync(bool withReceiver)
    {
        await this.gate.WaitAsync();
        try
        {
            this.bluetoothDevices = await ReadSafelyAsync(bluetooth, this.bluetoothDevices);
            if (withReceiver)
            {
                this.receiverDevices = await ReadSafelyAsync(receiver, this.receiverDevices);
                this.receiverReadAt = DateTime.UtcNow;
            }
        }
        finally
        {
            this.gate.Release();
        }

        this.MoveModes();
        this.HasRead = true;
        this.Changed?.Invoke();
    }

    /// <summary>У устройства сменился номер — режим показа, выбранный под старым номером, переносим на новый.</summary>
    private void MoveModes()
    {
        var isMoved = false;
        foreach (var device in this.Devices)
        {
            if (device.OldId != null && settings.DeviceModes.Remove(device.OldId, out var mode))
            {
                settings.DeviceModes.TryAdd(device.Id, mode);
                isMoved = true;
            }
        }

        if (isMoved)
        {
            settings.Save();
        }
    }

    private void SetMessage(string? message)
    {
        this.Message = message;
        this.Changed?.Invoke();
    }
}
