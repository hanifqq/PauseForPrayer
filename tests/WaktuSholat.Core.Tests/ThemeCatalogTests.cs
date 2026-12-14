using System;
using System.Globalization;
using System.IO;
using WaktuSholat.Core.Localization;
using WaktuSholat.Core.Models;
using WaktuSholat.Core.Services;
using WaktuSholat.Core.Storage;
using Xunit;

namespace WaktuSholat.Core.Tests;

public class ThemeCatalogTests
{
    [Fact]
    public void AllFivePacks_MeetWcagAaContrastInBothLightAndDarkModes()
    {
        Assert.Equal(5, ThemeCatalog.AllPacks.Count);

        foreach (ThemePack pack in ThemeCatalog.AllPacks)
        {
            foreach (bool isLight in new[] { true, false })
            {
                ThemePalette p = ThemeCatalog.GetPalette(pack, isLight);
                Assert.Equal(pack, p.Pack);
                Assert.Equal(isLight, p.IsLight);

                Assert.True(ContrastRatio(p.TextPrimary, p.Card) >= 4.5, $"{pack} ({isLight}) TextPrimary/Card");
                Assert.True(ContrastRatio(p.TextPrimary, p.Surface) >= 4.5, $"{pack} ({isLight}) TextPrimary/Surface");
                Assert.True(ContrastRatio(p.TextSecondary, p.Card) >= 4.5, $"{pack} ({isLight}) TextSecondary/Card");
                Assert.True(ContrastRatio(p.TextSecondary, p.Surface) >= 4.5, $"{pack} ({isLight}) TextSecondary/Surface");
                Assert.True(ContrastRatio(p.Accent, p.Card) >= 4.5, $"{pack} ({isLight}) Accent/Card");
                Assert.True(ContrastRatio(p.AccentForeground, p.Accent) >= 4.5, $"{pack} ({isLight}) AccentForeground/Accent");
                Assert.True(ContrastRatio(p.HighlightText, p.HighlightRow) >= 4.5, $"{pack} ({isLight}) HighlightText/HighlightRow");
                Assert.True(ContrastRatio(p.InputBorder, p.Card) >= 3.0, $"{pack} ({isLight}) InputBorder/Card");
            }
        }
    }

    [Fact]
    public void ResolveIsLight_RespectsManualOverrideAndSystemFallback()
    {
        Assert.True(ThemeCatalog.ResolveIsLight(ThemeAppearanceMode.System, windowsIsLight: true));
        Assert.False(ThemeCatalog.ResolveIsLight(ThemeAppearanceMode.System, windowsIsLight: false));
        Assert.True(ThemeCatalog.ResolveIsLight(ThemeAppearanceMode.Light, windowsIsLight: false));
        Assert.False(ThemeCatalog.ResolveIsLight(ThemeAppearanceMode.Dark, windowsIsLight: true));
    }

    [Fact]
    public void SettingsStore_PersistsThemePackAndModeAndNormalizesInvalidEnumValues()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "ws_theme_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SettingsStore(tempDir);
            var settings = AppSettings.CreateDefault();
            settings.ThemePack = ThemePack.AndalusCobalt;
            settings.ThemeMode = ThemeAppearanceMode.Dark;
            store.Save(settings);

            AppSettings loaded = store.Load();
            Assert.Equal(ThemePack.AndalusCobalt, loaded.ThemePack);
            Assert.Equal(ThemeAppearanceMode.Dark, loaded.ThemeMode);

            settings.ThemePack = (ThemePack)999;
            settings.ThemeMode = (ThemeAppearanceMode)999;
            store.Save(settings);

            AppSettings normalized = store.Load();
            Assert.Equal(ThemePack.MadinahEmerald, normalized.ThemePack);
            Assert.Equal(ThemeAppearanceMode.System, normalized.ThemeMode);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void Strings_ContainAllThemeKeysInBothLanguagesWithoutEmDashes()
    {
        string[] keys =
        {
            "SettingsThemeSection",
            "SettingsThemeModeLabel",
            "SettingsThemeModeSystem",
            "SettingsThemeModeLight",
            "SettingsThemeModeDark",
            "SettingsThemePackLabel",
            "ThemePackMadinahEmerald",
            "ThemePackQubaSandGold",
            "ThemePackAndalusCobalt",
            "ThemePackFajrMist",
            "ThemePackSaffronClay"
        };

        foreach (string key in keys)
        {
            string id = Strings.Get(key, "id");
            string en = Strings.Get(key, "en");
            Assert.NotEqual(key, id);
            Assert.NotEqual(key, en);
            Assert.DoesNotContain("\u2014", id);
            Assert.DoesNotContain("\u2014", en);
        }

        foreach (ThemePack pack in ThemeCatalog.AllPacks)
        {
            Assert.False(string.IsNullOrWhiteSpace(Strings.ThemePackLabel(pack, "id")));
            Assert.False(string.IsNullOrWhiteSpace(Strings.ThemePackLabel(pack, "en")));
        }
    }

    private static double ContrastRatio(string hex1, string hex2)
    {
        double l1 = RelativeLuminance(hex1);
        double l2 = RelativeLuminance(hex2);
        if (l2 > l1)
        {
            (l1, l2) = (l2, l1);
        }

        return (l1 + 0.05) / (l2 + 0.05);
    }

    private static double RelativeLuminance(string hex)
    {
        string clean = hex.TrimStart('#');
        double r = Linearize(int.Parse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        double g = Linearize(int.Parse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        double b = Linearize(int.Parse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0);
        return (0.2126 * r) + (0.7152 * g) + (0.0722 * b);
    }

    private static double Linearize(double c) =>
        c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
}
