using System;
using System.Diagnostics;
using System.Reflection;
using Microsoft.Win32;

namespace WaktuSholat.App.Services;

public static class AutoStartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "WaktuSholat";

    public static bool IsEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            string? value = key?.GetValue(ValueName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch
        {
            return false;
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);

        if (key is null)
        {
            return;
        }

        if (enabled)
        {
            string executablePath = ResolveExecutablePath();
            if (!string.IsNullOrWhiteSpace(executablePath))
            {
                key.SetValue(ValueName, $"\"{executablePath}\"", RegistryValueKind.String);
            }
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    private static string ResolveExecutablePath()
    {
        string? entryLocation = Assembly.GetEntryAssembly()?.Location;
        if (!string.IsNullOrWhiteSpace(entryLocation) &&
            entryLocation!.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            return entryLocation;
        }

        try
        {
            using Process current = Process.GetCurrentProcess();
            string? mainModule = current.MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(mainModule))
            {
                return mainModule!;
            }
        }
        catch
        {
            // Fall back to executing assembly location when process module inspection is restricted.
        }

        return Assembly.GetExecutingAssembly().Location;
    }
}
