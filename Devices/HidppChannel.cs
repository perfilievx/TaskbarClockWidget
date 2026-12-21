using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Microsoft.Win32.SafeHandles;

namespace TaskbarClockWidget.Devices;

/// <summary>Обмен сообщениями HID++: короткие по 7 байт, длинные по 20.</summary>
public sealed class HidppChannel : IDisposable
{
    private const byte ShortReport = 0x10;
    private const byte LongReport = 0x11;

    private readonly List<(FileStream Stream, byte Report, int Length)> pipes = [];
    private readonly Channel<byte[]> replies = Channel.CreateUnbounded<byte[]>();

    /// <summary>Открывает только служебные коллекции Logitech; null — у интерфейса их нет.</summary>
    public static HidppChannel? Open(IEnumerable<string> paths)
    {
        var channel = new HidppChannel();
        foreach (var path in paths)
        {
            channel.TryAdd(path);
        }

        if (channel.pipes.Count > 0)
        {
            return channel;
        }

        channel.Dispose();
        return null;
    }

    public async Task<HidppReply> AskAsync(byte device, byte feature, byte function, params byte[] arguments)
    {
        while (this.replies.Reader.TryRead(out _))
        {
        }

        var (stream, report, length) = this.pipes.MinBy(pipe => pipe.Report);
        var message = new byte[length];
        (message[0], message[1], message[2], message[3]) = (report, device, feature, function);
        arguments.CopyTo(message, 4);
        using var limit = new CancellationTokenSource(1500);
        try
        {
            await stream.WriteAsync(message, limit.Token);
            while (true)
            {
                var reply = await this.replies.Reader.ReadAsync(limit.Token);
                if (reply.Length < 7 || reply[1] != device)
                {
                    continue;
                }

                if (reply[2] == feature && reply[3] == function)
                {
                    return new(reply, null);
                }

                if (reply[2] is 0x8F or 0xFF && reply[3] == feature && reply[4] == function)
                {
                    return new(null, $"{reply[2]:X2}:{reply[5]:X2}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            return new(null, "нет ответа");
        }
        catch (IOException e)
        {
            return new(null, $"не отправилось: {e.Message}");
        }
    }

    public void Dispose() => this.pipes.ForEach(pipe => pipe.Stream.Dispose());

    private static Caps? GetCaps(SafeFileHandle handle)
    {
        if (!HidD_GetPreparsedData(handle, out var data))
        {
            return null;
        }

        var status = HidP_GetCaps(data, out var caps);
        HidD_FreePreparsedData(data);
        return status == 0x110000 ? caps : null;
    }

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr data);

    [DllImport("hid.dll")]
    [return: MarshalAs(UnmanagedType.U1)]
    private static extern bool HidD_FreePreparsedData(IntPtr data);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr data, out Caps caps);

    private void TryAdd(string path)
    {
        SafeFileHandle handle;
        try
        {
            handle = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, FileOptions.Asynchronous);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Обычные клавиатуру и мышь Windows открыть не даёт, они и не нужны.
            return;
        }

        // Служебные страницы Logitech: FF00 — приёмники и кабель, FF43 — современные устройства и Bluetooth.
        if (GetCaps(handle) is not { UsagePage: 0xFF00 or 0xFF43 } caps || caps.OutputLength is not (7 or 20))
        {
            handle.Dispose();
            return;
        }

        var stream = new FileStream(handle, FileAccess.ReadWrite, 0);
        this.pipes.Add((stream, caps.OutputLength == 7 ? ShortReport : LongReport, caps.OutputLength));
        _ = this.PumpAsync(stream, caps.InputLength);
    }

    private async Task PumpAsync(FileStream stream, int length)
    {
        var buffer = new byte[length];
        try
        {
            while (true)
            {
                var count = await stream.ReadAsync(buffer);
                await this.replies.Writer.WriteAsync(buffer[..count]);
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // Канал закрыт или устройство отключили.
        }
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct Caps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputLength;
        public ushort OutputLength;
    }
}
