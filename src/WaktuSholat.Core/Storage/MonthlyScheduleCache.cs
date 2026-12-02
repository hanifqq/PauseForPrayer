using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Storage;

public sealed class MonthlyScheduleCache
{
    private readonly string _cacheDirectory;

    public MonthlyScheduleCache(string? cacheDirectory = null)
    {
        _cacheDirectory = string.IsNullOrWhiteSpace(cacheDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WaktuSholat",
                "cache")
            : cacheDirectory!;
    }

    public bool TryLoad(
        string locationKey,
        CalculationMethod method,
        int year,
        int month,
        out IReadOnlyList<DailyPrayerSchedule> days)
    {
        days = Array.Empty<DailyPrayerSchedule>();

        if (string.IsNullOrWhiteSpace(locationKey) || year < 1 || year > 9999 || month < 1 || month > 12)
        {
            return false;
        }

        string filePath = BuildCacheFilePath(locationKey, method, year, month);
        if (!AtomicJsonFile.TryRead<DailyPrayerSchedule[]>(filePath, out DailyPrayerSchedule[]? loaded)
            || loaded is null
            || loaded.Length == 0)
        {
            return false;
        }

        foreach (DailyPrayerSchedule? day in loaded)
        {
            if (day is null)
            {
                return false;
            }

            day.FromCache = true;
        }

        days = Array.AsReadOnly(loaded);
        return true;
    }

    public void Save(
        string locationKey,
        CalculationMethod method,
        int year,
        int month,
        IReadOnlyList<DailyPrayerSchedule> days)
    {
        if (string.IsNullOrWhiteSpace(locationKey))
        {
            throw new ArgumentException("Location key cannot be empty.", nameof(locationKey));
        }

        if (year < 1 || year > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year));
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month));
        }

        if (days is null)
        {
            throw new ArgumentNullException(nameof(days));
        }

        DailyPrayerSchedule[] payload = days as DailyPrayerSchedule[] ?? days.ToArray();
        string filePath = BuildCacheFilePath(locationKey, method, year, month);
        AtomicJsonFile.Write(filePath, payload);
    }

    private string BuildCacheFilePath(string locationKey, CalculationMethod method, int year, int month)
    {
        string safeKey = SanitizeFileNameSegment(locationKey);
        string fileName = string.Format(
            CultureInfo.InvariantCulture,
            "{0}_{1}_{2:D4}-{3:D2}.json",
            safeKey,
            method,
            year,
            month);

        return Path.Combine(_cacheDirectory, fileName);
    }

    private static string SanitizeFileNameSegment(string raw)
    {
        char[] invalidChars = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (char ch in raw.Trim())
        {
            if (Array.IndexOf(invalidChars, ch) >= 0 || ch == '.' || ch == '/' || ch == '\\')
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(ch);
            }
        }

        string sanitized = sb.ToString();
        return string.IsNullOrEmpty(sanitized) ? "default" : sanitized;
    }
}
