using System;
using System.Runtime.InteropServices;

namespace WaktuSholat.App.Services;

public static class UserIdleDetector
{
    public const uint DefaultIdleThresholdMs = 60_000;

    public static uint GetLastInputTick()
    {
        var info = new LastInputInfo
        {
            CbSize = (uint)Marshal.SizeOf(typeof(LastInputInfo))
        };

        return GetLastInputInfo(ref info) ? info.DwTime : unchecked((uint)Environment.TickCount);
    }

    public static uint GetIdleMilliseconds()
    {
        uint lastTick = GetLastInputTick();
        uint currentTick = unchecked((uint)Environment.TickCount);
        return unchecked(currentTick - lastTick);
    }

    public static bool IsUserIdle(uint thresholdMs = DefaultIdleThresholdMs) =>
        GetIdleMilliseconds() >= thresholdMs;

    [StructLayout(LayoutKind.Sequential)]
    private struct LastInputInfo
    {
        public uint CbSize;
        public uint DwTime;
    }

    [DllImport("user32.dll")]
    private static extern bool GetLastInputInfo(ref LastInputInfo plii);
}
