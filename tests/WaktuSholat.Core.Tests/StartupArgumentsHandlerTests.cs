using System;
using System.IO;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class StartupArgumentsHandlerTests
{
    [Fact]
    public void TryHandle_SetCity_PersistsConfirmedCityAndPreservesExistingSettings()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cli_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            var existing = AppSettings.CreateDefault();
            existing.SilentMode = false;
            existing.Language = "en";
            existing.PrePrayerMinutes = 15;
            store.Save(existing);

            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { @"C:\Users\Test\AppData\Local\WaktuSholat\WaktuSholat.exe", "--set-city", "1219" },
                store);

            Assert.True(handled);
            var saved = store.Load();
            Assert.Equal("1219", saved.Location.CityId);
            Assert.Equal("Kota Bandung", saved.Location.Name);
            Assert.True(saved.Location.IsLocationConfirmed);
            Assert.False(saved.SilentMode);
            Assert.Equal("en", saved.Language);
            Assert.Equal(15, saved.PrePrayerMinutes);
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
    public void TryHandle_UnknownCity_ReturnsTrueWithoutThrowing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cli_unknown_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { "WaktuSholat.exe", "--set-city", "999999" },
                store);

            Assert.True(handled);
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
    public void TryHandle_NoFlags_ReturnsFalse()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cli_none_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { "WaktuSholat.exe" },
                store);

            Assert.False(handled);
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
    public void TryHandle_SetLangAlone_UpdatesLanguageAndPreservesExistingSettings()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cli_lang_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            var existing = AppSettings.CreateDefault();
            existing.SilentMode = false;
            existing.PrePrayerMinutes = 5;
            store.Save(existing);

            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { "WaktuSholat.exe", "--set-lang", "en" },
                store);

            Assert.True(handled);
            var saved = store.Load();
            Assert.Equal("en", saved.Language);
            Assert.False(saved.SilentMode);
            Assert.Equal(5, saved.PrePrayerMinutes);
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
    public void TryHandle_SetLangAndSetCityTogether_UpdatesBoth()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cli_both_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { "WaktuSholat.exe", "--set-lang", "en", "--set-city", "1219" },
                store);

            Assert.True(handled);
            var saved = store.Load();
            Assert.Equal("en", saved.Language);
            Assert.Equal("1219", saved.Location.CityId);
            Assert.Equal("Kota Bandung", saved.Location.Name);
            Assert.True(saved.Location.IsLocationConfirmed);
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
    public void TryHandle_SetLangAndAutoIp_SetsLanguageAndLeavesLocationUnconfirmed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "ws_cli_autoip_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(dir);
            var existing = AppSettings.CreateDefault();
            existing.Location.IsLocationConfirmed = true;
            existing.Language = "en";
            store.Save(existing);

            bool handled = StartupArgumentsHandler.TryHandle(
                new[] { "WaktuSholat.exe", "--set-lang", "id", "--set-auto-ip" },
                store);

            Assert.True(handled);
            var saved = store.Load();
            Assert.Equal("id", saved.Language);
            Assert.False(saved.Location.IsLocationConfirmed);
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
