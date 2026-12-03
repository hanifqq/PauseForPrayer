using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WaktuSholat.Core.Calculation;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Providers;
using WaktuSholat.Core.Storage;

namespace WaktuSholat.Core.Services;

public sealed class ScheduleRefreshResult
{
    public ScheduleRefreshResult(bool refreshedOnline, DailyPrayerSchedule schedule)
    {
        RefreshedOnline = refreshedOnline;
        Schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
    }

    public bool RefreshedOnline { get; }
    public DailyPrayerSchedule Schedule { get; }
}

public sealed class PrayerScheduleService
{
    private readonly MonthlyScheduleCache _cache;
    private readonly MyQuranClient _myQuran;
    private readonly AladhanClient _aladhan;
    private readonly ConcurrentDictionary<string, byte> _activePrefetches = new(StringComparer.Ordinal);

    public PrayerScheduleService(
        MonthlyScheduleCache cache,
        MyQuranClient myQuran,
        AladhanClient aladhan)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _myQuran = myQuran ?? throw new ArgumentNullException(nameof(myQuran));
        _aladhan = aladhan ?? throw new ArgumentNullException(nameof(aladhan));
    }

    public async Task<DailyPrayerSchedule> GetDayScheduleAsync(
        DateTime date,
        LocationInfo location,
        CalculationMethod method,
        int manualOffsetMinutes,
        CancellationToken ct = default)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        DateTime targetDate = date.Date;
        IReadOnlyList<DailyPrayerSchedule> monthSchedules =
            await GetMonthScheduleAsync(targetDate.Year, targetDate.Month, location, method, ct).ConfigureAwait(false);

        if (targetDate.AddDays(2).Month != targetDate.Month)
        {
            TriggerNextMonthPrefetch(targetDate, location, method);
        }

        DailyPrayerSchedule? match = null;
        foreach (DailyPrayerSchedule candidate in monthSchedules)
        {
            if (candidate.Date.Date == targetDate)
            {
                match = candidate;
                break;
            }
        }

        int normalizedOffset = AppSettings.ClampManualOffset(manualOffsetMinutes);
        if (match is null)
        {
            return AstronomicalPrayerCalculator.CalculateDay(targetDate, location, method, normalizedOffset);
        }

        return CloneWithManualOffset(match, normalizedOffset);
    }

    public async Task<ScheduleRefreshResult> ForceRefreshDayScheduleAsync(
        DateTime date,
        LocationInfo location,
        CalculationMethod method,
        int manualOffsetMinutes,
        CancellationToken ct = default)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        DateTime targetDate = date.Date;
        string locationKey = location.CacheKey();
        IReadOnlyList<DailyPrayerSchedule>? online =
            await TryFetchOnlineMonthAsync(targetDate.Year, targetDate.Month, location, method, ct).ConfigureAwait(false);

        int normalizedOffset = AppSettings.ClampManualOffset(manualOffsetMinutes);
        if (online is not null && online.Count > 0)
        {
            TrySaveCache(locationKey, method, targetDate.Year, targetDate.Month, online);
            if (targetDate.AddDays(2).Month != targetDate.Month)
            {
                TriggerNextMonthPrefetch(targetDate, location, method);
            }

            foreach (DailyPrayerSchedule candidate in online)
            {
                if (candidate.Date.Date == targetDate)
                {
                    return new ScheduleRefreshResult(true, CloneWithManualOffset(candidate, normalizedOffset));
                }
            }
        }

        DailyPrayerSchedule fallback = await GetDayScheduleAsync(targetDate, location, method, normalizedOffset, ct).ConfigureAwait(false);
        return new ScheduleRefreshResult(false, fallback);
    }

    public bool TryGetCachedDaySchedule(
        DateTime date,
        LocationInfo location,
        CalculationMethod method,
        int manualOffsetMinutes,
        out DailyPrayerSchedule? schedule)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        schedule = null;
        DateTime targetDate = date.Date;
        if (!_cache.TryLoad(location.CacheKey(), method, targetDate.Year, targetDate.Month, out IReadOnlyList<DailyPrayerSchedule> monthSchedules))
        {
            return false;
        }

        int normalizedOffset = AppSettings.ClampManualOffset(manualOffsetMinutes);
        foreach (DailyPrayerSchedule candidate in monthSchedules)
        {
            if (candidate.Date.Date == targetDate)
            {
                schedule = CloneWithManualOffset(candidate, normalizedOffset);
                return true;
            }
        }

        return false;
    }

    public async Task<IReadOnlyList<DailyPrayerSchedule>> GetMonthScheduleAsync(
        int year,
        int month,
        LocationInfo location,
        CalculationMethod method,
        CancellationToken ct = default)
    {
        if (location is null)
        {
            throw new ArgumentNullException(nameof(location));
        }

        if (year < 1 || year > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(year));
        }

        if (month < 1 || month > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(month));
        }

        string locationKey = location.CacheKey();
        if (_cache.TryLoad(locationKey, method, year, month, out IReadOnlyList<DailyPrayerSchedule> cached))
        {
            return cached;
        }

        IReadOnlyList<DailyPrayerSchedule>? online =
            await TryFetchOnlineMonthAsync(year, month, location, method, ct).ConfigureAwait(false);

        if (online is not null && online.Count > 0)
        {
            TrySaveCache(locationKey, method, year, month, online);
            return online;
        }

        return AstronomicalPrayerCalculator.CalculateMonth(year, month, location, method);
    }

    private async Task<IReadOnlyList<DailyPrayerSchedule>?> TryFetchOnlineMonthAsync(
        int year,
        int month,
        LocationInfo location,
        CalculationMethod method,
        CancellationToken ct)
    {
        bool useMyQuran = method == CalculationMethod.KemenagRI
            && location.IsIndonesia
            && !string.IsNullOrWhiteSpace(location.CityId);

        if (useMyQuran)
        {
            try
            {
                return await _myQuran
                    .GetMonthlyScheduleAsync(location.CityId!, year, month, ct)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Fall through to Aladhan method=20 before resorting to offline hisab.
            }
        }

        try
        {
            return await _aladhan
                .GetMonthlyScheduleAsync(location, method, year, month, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private void TriggerNextMonthPrefetch(DateTime currentDate, LocationInfo location, CalculationMethod method)
    {
        DateTime nextMonth = new DateTime(currentDate.Year, currentDate.Month, 1).AddMonths(1);
        string locationKey = location.CacheKey();

        if (_cache.TryLoad(locationKey, method, nextMonth.Year, nextMonth.Month, out _))
        {
            return;
        }

        string prefetchKey = string.Format(
            CultureInfo.InvariantCulture,
            "{0}|{1}|{2:D4}-{3:D2}",
            locationKey,
            method,
            nextMonth.Year,
            nextMonth.Month);

        if (!_activePrefetches.TryAdd(prefetchKey, 0))
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                IReadOnlyList<DailyPrayerSchedule>? online = await TryFetchOnlineMonthAsync(
                    nextMonth.Year,
                    nextMonth.Month,
                    location,
                    method,
                    CancellationToken.None).ConfigureAwait(false);

                if (online is not null && online.Count > 0)
                {
                    TrySaveCache(locationKey, method, nextMonth.Year, nextMonth.Month, online);
                }
            }
            catch
            {
                // Background prefetch failures are non-fatal; next day or month can retry.
            }
            finally
            {
                _activePrefetches.TryRemove(prefetchKey, out _);
            }
        });
    }

    private void TrySaveCache(
        string locationKey,
        CalculationMethod method,
        int year,
        int month,
        IReadOnlyList<DailyPrayerSchedule> schedules)
    {
        try
        {
            _cache.Save(locationKey, method, year, month, schedules);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static DailyPrayerSchedule CloneWithManualOffset(DailyPrayerSchedule source, int offsetMinutes)
    {
        return new DailyPrayerSchedule
        {
            Date = source.Date,
            Imsak = ShiftAndNormalizeMinutes(source.Imsak, offsetMinutes),
            Subuh = ShiftAndNormalizeMinutes(source.Subuh, offsetMinutes),
            Syuruq = source.Syuruq,
            Dhuha = source.Dhuha,
            Dzuhur = ShiftAndNormalizeMinutes(source.Dzuhur, offsetMinutes),
            Ashar = ShiftAndNormalizeMinutes(source.Ashar, offsetMinutes),
            Maghrib = ShiftAndNormalizeMinutes(source.Maghrib, offsetMinutes),
            Isya = ShiftAndNormalizeMinutes(source.Isya, offsetMinutes),
            HijriDate = source.HijriDate is null
                ? null
                : new HijriDateInfo
                {
                    Day = source.HijriDate.Day,
                    Month = source.HijriDate.Month,
                    Year = source.HijriDate.Year,
                    MonthNameEn = source.HijriDate.MonthNameEn,
                    MonthNameId = source.HijriDate.MonthNameId
                },
            Source = source.Source,
            FromCache = source.FromCache
        };
    }

    private static TimeSpan ShiftAndNormalizeMinutes(TimeSpan time, int offsetMinutes)
    {
        int totalMinutes = (int)Math.Round(time.TotalMinutes, MidpointRounding.AwayFromZero) + offsetMinutes;
        int normalized = ((totalMinutes % 1440) + 1440) % 1440;
        return TimeSpan.FromMinutes(normalized);
    }
}
