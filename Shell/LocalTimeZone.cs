using System.Runtime.InteropServices;

namespace TaskbarClockWidget.Shell;

/// <summary>Часовой пояс Windows. .NET запоминает его при запуске и смену сам не замечает.</summary>
public static class LocalTimeZone
{
    private static string? seen;

    /// <summary>
    /// Если пояс в Windows сменился, сбрасывает запомненный: после этого <see cref="TimeZoneInfo.Local"/> и <see cref="DateTime.Now"/> снова верны.
    /// Вызов дешёвый, его можно делать часто.
    /// </summary>
    /// <returns>true — пояс сменился.</returns>
    public static bool Refresh()
    {
        var current = Read();
        var isChanged = seen != null && seen != current;
        seen = current;
        if (isChanged)
        {
            TimeZoneInfo.ClearCachedData();
        }

        return isChanged;
    }

    /// <summary>Пояс прямо из Windows: название, сдвиг и учёт летнего времени.</summary>
    public static string Read()
    {
        _ = GetDynamicTimeZoneInformation(out var zone);
        return $"{zone.KeyName}|{zone.Bias}|{zone.IsDaylightTimeOff}";
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetDynamicTimeZoneInformation(out ZoneInformation zone);

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime
    {
        public ushort Year;
        public ushort Month;
        public ushort DayOfWeek;
        public ushort Day;
        public ushort Hour;
        public ushort Minute;
        public ushort Second;
        public ushort Milliseconds;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ZoneInformation
    {
        public int Bias;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string StandardName;

        public SystemTime StandardDate;
        public int StandardBias;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DaylightName;

        public SystemTime DaylightDate;
        public int DaylightBias;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string KeyName;

        [MarshalAs(UnmanagedType.U1)]
        public bool IsDaylightTimeOff;
    }
}
