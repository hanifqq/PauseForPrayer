using System;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class AudioPathResolverTests
{
    [Theory]
    [InlineData(true, false, AlertType.ExactTime, true, AudioPlaybackTarget.None)]
    [InlineData(false, true, AlertType.ExactTime, true, AudioPlaybackTarget.None)]
    [InlineData(true, true, AlertType.PrePrayer, true, AudioPlaybackTarget.None)]
    [InlineData(false, false, AlertType.PrePrayer, true, AudioPlaybackTarget.BuiltInChime)]
    [InlineData(true, false, AlertType.EndingSoon, true, AudioPlaybackTarget.None)]
    [InlineData(false, true, AlertType.EndingSoon, true, AudioPlaybackTarget.None)]
    [InlineData(false, false, AlertType.EndingSoon, true, AudioPlaybackTarget.BuiltInChime)]
    [InlineData(false, false, AlertType.ExactTime, false, AudioPlaybackTarget.BuiltInChime)] // Review Focus #3
    [InlineData(false, false, AlertType.ExactTime, true, AudioPlaybackTarget.CustomFile)]
    public void Resolve_EnforcesSilenceAndSafeFallback(
        bool silent,
        bool forceSilent,
        AlertType type,
        bool exists,
        AudioPlaybackTarget expected)
    {
        AudioPlaybackTarget actual = AudioPathResolver.Resolve(
            silent,
            forceSilent,
            type,
            @"C:\missing\adzan.mp3",
            _ => exists);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_WhenCustomPathIsBlankOnExactTime_FallsBackToBuiltInChime(string? customPath)
    {
        bool probeCalled = false;

        AudioPlaybackTarget actual = AudioPathResolver.Resolve(
            silentMode: false,
            forceSilent: false,
            AlertType.ExactTime,
            customPath,
            _ =>
            {
                probeCalled = true;
                return true;
            });

        Assert.Equal(AudioPlaybackTarget.BuiltInChime, actual);
        Assert.False(probeCalled);
    }

    [Fact]
    public void Resolve_ThrowsWhenFileExistsPredicateIsNull()
    {
        Assert.Throws<ArgumentNullException>(() =>
            AudioPathResolver.Resolve(
                silentMode: false,
                forceSilent: false,
                AlertType.ExactTime,
                @"C:\audio\adzan.mp3",
                null!));
    }
}
