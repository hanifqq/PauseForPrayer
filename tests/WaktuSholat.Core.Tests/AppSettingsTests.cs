using System;
using System.IO;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Storage;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class AppSettingsTests
{
    [Fact]
    public void CreateDefault_SetsSafeOfficeDefaults()
    {
        var s = AppSettings.CreateDefault();
        Assert.True(s.SilentMode);
        Assert.Equal(10, s.PrePrayerMinutes);
        Assert.Equal(15, s.EndingSoonMinutes);
        Assert.True(s.FridayModeEnabled);
        Assert.Equal(30, s.FridayPrePrayerMinutes);
        Assert.Null(s.FridayAudioPath);
        Assert.Equal(0, s.HijriOffsetDays);
        Assert.Equal(80, s.PrePrayerAudio.VolumePercent);
        Assert.Equal(100, s.ExactTimeAudio.VolumePercent);
        Assert.Equal(80, s.EndingSoonAudio.VolumePercent);
        Assert.Equal(15, s.NotificationDurationSeconds);
        Assert.Equal(CalculationMethod.KemenagRI, s.Method);
        Assert.Equal(0, s.ManualOffsetMinutes);
        Assert.Equal("id", s.Language);
        Assert.True(s.AutoStart);
        Assert.True(s.AutoUpdateEnabled);
        Assert.Equal(AppSettings.DefaultUpdateFeedUrl, s.UpdateFeedUrl);
        Assert.Equal("1301", s.Location.CityId);
        Assert.False(s.Location.IsLocationConfirmed);
    }

    [Theory]
    [InlineData(-25, -10)]
    [InlineData(25, 10)]
    [InlineData(3, 3)]
    public void ClampManualOffset_ClampsToRange(int input, int expected)
        => Assert.Equal(expected, AppSettings.ClampManualOffset(input));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    [InlineData(30, 30)]
    [InlineData(12, 10)]
    public void NormalizePrePrayerMinutes_FallsBackToValidPreset(int input, int expected)
        => Assert.Equal(expected, AppSettings.NormalizePrePrayerMinutes(input));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    [InlineData(20, 20)]
    [InlineData(30, 30)]
    [InlineData(-1, 15)]
    [InlineData(7, 15)]
    [InlineData(45, 15)]
    public void NormalizeEndingSoonMinutes_FallsBackToDefaultPreset(int input, int expected)
        => Assert.Equal(expected, AppSettings.NormalizeEndingSoonMinutes(input));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    [InlineData(30, 30)]
    [InlineData(60, 60)]
    [InlineData(-5, 15)]
    [InlineData(8, 15)]
    [InlineData(45, 15)]
    [InlineData(999, 15)]
    public void NormalizeNotificationDurationSeconds_FallsBackToDefaultPreset(int input, int expected)
        => Assert.Equal(expected, AppSettings.NormalizeNotificationDurationSeconds(input));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 10)]
    [InlineData(15, 15)]
    [InlineData(20, 20)]
    [InlineData(30, 30)]
    [InlineData(45, 45)]
    [InlineData(60, 60)]
    [InlineData(25, 30)]
    public void NormalizeFridayPrePrayerMinutes_HandlesPresets(int input, int expected)
        => Assert.Equal(expected, AppSettings.NormalizeFridayPrePrayerMinutes(input));

    [Theory]
    [InlineData(-5, -2)]
    [InlineData(-2, -2)]
    [InlineData(1, 1)]
    [InlineData(5, 2)]
    public void ClampHijriOffset_ClampsToTwoDays(int input, int expected)
        => Assert.Equal(expected, AppSettings.ClampHijriOffset(input));

    [Theory]
    [InlineData(-10, 0)]
    [InlineData(0, 0)]
    [InlineData(55, 55)]
    [InlineData(150, 100)]
    public void AudioSlotClampVolume_ClampsZeroToHundred(int input, int expected)
        => Assert.Equal(expected, AudioSlotSettings.ClampVolume(input));

    [Fact]
    public void SettingsStore_MigratesLegacyCustomAudioPathToExactTimeSlot()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_migrate_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "settings.json"),
                """
                {
                  "CustomAudioPath": "C:\\audio\\azan-masjid.mp3",
                  "SilentMode": false,
                  "PrePrayerMinutes": 10
                }
                """);

            var store = new SettingsStore(dir);
            var loaded = store.Load();

            Assert.Equal(@"C:\audio\azan-masjid.mp3", loaded.ExactTimeAudio.FilePath);
            Assert.Equal(@"C:\audio\azan-masjid.mp3", loaded.CustomAudioPath);
            Assert.Equal(100, loaded.ExactTimeAudio.VolumePercent);
            Assert.Equal(80, loaded.PrePrayerAudio.VolumePercent);
            Assert.Equal(80, loaded.EndingSoonAudio.VolumePercent);
            Assert.True(loaded.FridayModeEnabled);
            Assert.Equal(30, loaded.FridayPrePrayerMinutes);
            Assert.Equal(15, loaded.NotificationDurationSeconds);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void SettingsStore_UpgradesEmptyUpdateFeedUrlToDefault()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_feed_default_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "settings.json"),
                """
                {
                  "UpdateFeedUrl": null,
                  "AutoUpdateEnabled": true
                }
                """);

            var store = new SettingsStore(dir);
            var loaded = store.Load();

            Assert.Equal(AppSettings.DefaultUpdateFeedUrl, loaded.UpdateFeedUrl);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }

    [Fact]
    public void SettingsStore_PreservesCustomUpdateFeedUrl()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_feed_custom_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "settings.json"),
                """
                {
                  "UpdateFeedUrl": "  https://updates.example.com/latest.json  "
                }
                """);

            var store = new SettingsStore(dir);
            var loaded = store.Load();

            Assert.Equal("https://updates.example.com/latest.json", loaded.UpdateFeedUrl);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
