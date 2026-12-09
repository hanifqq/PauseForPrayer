using System.Windows;
using System.Windows.Media;
using WaktuSholat.Core.Services;

namespace WaktuSholat.App.Services;

public static class ThemeResourceBuilder
{
    public static ResourceDictionary BuildDictionary(ThemePalette palette)
    {
        var dict = new ResourceDictionary();
        AddBrush(dict, "SurfaceBrush", palette.Surface);
        AddBrush(dict, "CardBrush", palette.Card);
        AddBrush(dict, "BorderBrush", palette.Border);
        AddBrush(dict, "TextPrimaryBrush", palette.TextPrimary);
        AddBrush(dict, "TextSecondaryBrush", palette.TextSecondary);
        AddBrush(dict, "AccentBrush", palette.Accent);
        AddBrush(dict, "AccentHoverBrush", palette.AccentHover);
        AddBrush(dict, "AccentPressedBrush", palette.AccentPressed);
        AddBrush(dict, "AccentForegroundBrush", palette.AccentForeground);
        AddBrush(dict, "HighlightRowBrush", palette.HighlightRow);
        AddBrush(dict, "HighlightTextBrush", palette.HighlightText);
        AddBrush(dict, "WarningBgBrush", palette.WarningBg);
        AddBrush(dict, "WarningTextBrush", palette.WarningText);
        AddBrush(dict, "WarningBorderBrush", palette.WarningBorder);
        AddBrush(dict, "DangerBrush", palette.Danger);
        AddBrush(dict, "DangerBgBrush", palette.DangerBg);
        AddBrush(dict, "DangerHoverBgBrush", palette.DangerHoverBg);
        AddBrush(dict, "DangerBorderBrush", palette.DangerBorder);
        AddBrush(dict, "ControlHoverBrush", palette.ControlHover);
        AddBrush(dict, "ControlPressedBrush", palette.ControlPressed);
        AddBrush(dict, "InputBgBrush", palette.InputBg);
        AddBrush(dict, "InputBorderBrush", palette.InputBorder);
        AddBrush(dict, "DisabledBgBrush", palette.DisabledBg);
        AddBrush(dict, "DisabledFgBrush", palette.DisabledFg);
        AddBrush(dict, "FocusRingBrush", palette.FocusRing);
        dict["ShadowColor"] = (Color)ColorConverter.ConvertFromString(palette.ShadowColor)!;
        return dict;
    }

    private static void AddBrush(ResourceDictionary dict, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex)!;
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        dict[key] = brush;
    }
}
