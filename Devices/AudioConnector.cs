using System.IO;
using System.Runtime.InteropServices;

namespace TaskbarClockWidget.Devices;

/// <summary>Подключает сопряжённые наушники и колонки командой драйвера Bluetooth-звука KSPROPERTY_ONESHOT_RECONNECT.</summary>
public sealed class AudioConnector : IAudioConnector
{
    private const int AllFlows = 2;
    private const int AllStates = 0xF;
    private const int AllContexts = 23;

    public bool TryConnect(Device device)
    {
        var isSent = false;
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        enumerator.EnumAudioEndpoints(AllFlows, AllStates, out var endpoints);
        endpoints.GetCount(out var count);
        for (uint i = 0; i < count; i++)
        {
            try
            {
                endpoints.Item(i, out var endpoint);
                isSent |= TryConnect(enumerator, endpoint, device);
            }
            catch (Exception e) when (e is COMException or InvalidCastException or ArgumentException or NotImplementedException or FileNotFoundException)
            {
                // Это звуковое устройство не Bluetooth или сейчас недоступно.
            }
        }

        return isSent;
    }

    private static bool TryConnect(IMMDeviceEnumerator enumerator, IMMDevice endpoint, Device device)
    {
        var topologyId = typeof(IDeviceTopology).GUID;
        endpoint.Activate(ref topologyId, AllContexts, IntPtr.Zero, out var topology);
        ((IDeviceTopology)topology).GetConnector(0, out var connector);
        connector.GetDeviceIdConnectedTo(out var id);
        if (!id.Contains("bth", StringComparison.OrdinalIgnoreCase)
            || !(id.Contains(device.Id, StringComparison.OrdinalIgnoreCase) || GetName(endpoint).Contains(device.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        enumerator.GetDevice(id, out var adapter);
        var controlId = typeof(IKsControl).GUID;
        adapter.Activate(ref controlId, AllContexts, IntPtr.Zero, out var control);
        var reconnect = new KsProperty { Set = new("7fa06c40-b8f6-4c7e-8556-e8c33a12e54d"), Id = 0, Flags = 1 };
        return ((IKsControl)control).KsProperty(ref reconnect, Marshal.SizeOf<KsProperty>(), IntPtr.Zero, 0, out _) >= 0;
    }

    private static string GetName(IMMDevice endpoint)
    {
        endpoint.OpenPropertyStore(0, out var store);
        var key = new PropertyKey { Format = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
        store.GetValue(ref key, out var value);
        var name = Marshal.PtrToStringUni(value.Pointer) ?? "";
        _ = PropVariantClear(ref value);
        return name;
    }

    [DllImport("ole32.dll")]
    private static extern int PropVariantClear(ref PropVariant value);

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public long Type;
        public IntPtr Pointer;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KsProperty
    {
        public Guid Set;
        public uint Id;
        public uint Flags;
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, int states, out IMMDeviceCollection devices);

        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);

        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        void GetCount(out uint count);

        void Item(uint index, out IMMDevice device);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        void Activate(ref Guid id, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);

        void OpenPropertyStore(int access, out IPropertyStore store);
    }

    [ComImport]
    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        void GetCount(out uint count);

        void GetAt(uint index, out PropertyKey key);

        void GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport]
    [Guid("2A07407E-6497-4A18-9787-32F79BD0D98F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDeviceTopology
    {
        void GetConnectorCount(out uint count);

        void GetConnector(uint index, out IConnector connector);
    }

    [ComImport]
    [Guid("9c2c4058-23f5-41de-877a-df3af236a09e")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IConnector
    {
        void GetConnectorType(out int type);

        void GetDataFlow(out int flow);

        void ConnectTo(IConnector connector);

        void Disconnect();

        void IsConnected(out int isConnected);

        void GetConnectedTo(out IConnector connector);

        void GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);

        void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport]
    [Guid("28F54685-06FD-11D2-B27A-00A0C9223196")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IKsControl
    {
        [PreserveSig]
        int KsProperty(ref KsProperty property, int propertyLength, IntPtr data, int dataLength, out int returned);
    }
}
