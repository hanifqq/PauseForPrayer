using WaktuSholat.Core.Models;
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
        Assert.Equal(15, s.NotificationDurationSeconds);
        Assert.Equal(CalculationMethod.KemenagRI, s.Method);
        Assert.Equal(0, s.ManualOffsetMinutes);
        Assert.Equal("id", s.Language);
        Assert.True(s.AutoStart);
        Assert.True(s.AutoUpdateEnabled);
        Assert.Null(s.UpdateFeedUrl);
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
}
