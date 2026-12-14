using System.Collections.Generic;
using WaktuSholat.Core.Models;

namespace WaktuSholat.Core.Services;

public sealed class ThemePalette
{
    public ThemePalette(
        ThemePack pack,
        bool isLight,
        string surface,
        string card,
        string border,
        string textPrimary,
        string textSecondary,
        string accent,
        string accentHover,
        string accentPressed,
        string accentForeground,
        string highlightRow,
        string highlightText,
        string warningBg,
        string warningText,
        string warningBorder,
        string danger,
        string dangerBg,
        string dangerHoverBg,
        string dangerBorder,
        string controlHover,
        string controlPressed,
        string inputBg,
        string inputBorder,
        string disabledBg,
        string disabledFg,
        string focusRing,
        string shadowColor)
    {
        Pack = pack;
        IsLight = isLight;
        Surface = surface;
        Card = card;
        Border = border;
        TextPrimary = textPrimary;
        TextSecondary = textSecondary;
        Accent = accent;
        AccentHover = accentHover;
        AccentPressed = accentPressed;
        AccentForeground = accentForeground;
        HighlightRow = highlightRow;
        HighlightText = highlightText;
        WarningBg = warningBg;
        WarningText = warningText;
        WarningBorder = warningBorder;
        Danger = danger;
        DangerBg = dangerBg;
        DangerHoverBg = dangerHoverBg;
        DangerBorder = dangerBorder;
        ControlHover = controlHover;
        ControlPressed = controlPressed;
        InputBg = inputBg;
        InputBorder = inputBorder;
        DisabledBg = disabledBg;
        DisabledFg = disabledFg;
        FocusRing = focusRing;
        ShadowColor = shadowColor;
    }

    public ThemePack Pack { get; }
    public bool IsLight { get; }
    public string Surface { get; }
    public string Card { get; }
    public string Border { get; }
    public string TextPrimary { get; }
    public string TextSecondary { get; }
    public string Accent { get; }
    public string AccentHover { get; }
    public string AccentPressed { get; }
    public string AccentForeground { get; }
    public string HighlightRow { get; }
    public string HighlightText { get; }
    public string WarningBg { get; }
    public string WarningText { get; }
    public string WarningBorder { get; }
    public string Danger { get; }
    public string DangerBg { get; }
    public string DangerHoverBg { get; }
    public string DangerBorder { get; }
    public string ControlHover { get; }
    public string ControlPressed { get; }
    public string InputBg { get; }
    public string InputBorder { get; }
    public string DisabledBg { get; }
    public string DisabledFg { get; }
    public string FocusRing { get; }
    public string ShadowColor { get; }
}

public static class ThemeCatalog
{
    public static IReadOnlyList<ThemePack> AllPacks { get; } = new[]
    {
        ThemePack.MadinahEmerald,
        ThemePack.QubaSandGold,
        ThemePack.AndalusCobalt,
        ThemePack.FajrMist,
        ThemePack.SaffronClay
    };

    private static readonly ThemePalette MadinahLight = new(
        ThemePack.MadinahEmerald, true,
        "#F7F6F2", "#FFFFFF", "#E2DFD7",
        "#181A18", "#525754",
        "#0F6B56", "#0C5947", "#094739", "#FFFFFF",
        "#E6F2EE", "#0B5242",
        "#FEF6E6", "#7A4F01", "#E5C47E",
        "#B42318", "#FDF3F2", "#F9E4E2", "#E5B8B3",
        "#EFECE5", "#E4E0D6",
        "#FFFFFF", "#767B78",
        "#EDEBE4", "#757A77",
        "#0F6B56", "#000000");

    private static readonly ThemePalette MadinahDark = new(
        ThemePack.MadinahEmerald, false,
        "#141716", "#1C211F", "#2D3532",
        "#F2F4F2", "#A6B0AC",
        "#4CC3A1", "#5ED0AF", "#3BB08F", "#0E1A16",
        "#16322B", "#86E0C6",
        "#2E2412", "#F4C76B", "#614B22",
        "#F07067", "#2B1C1B", "#3A2423", "#6B3B37",
        "#262D2A", "#313A36",
        "#141716", "#6D7773",
        "#191D1B", "#77827D",
        "#4CC3A1", "#000000");

    private static readonly ThemePalette QubaLight = new(
        ThemePack.QubaSandGold, true,
        "#F9F5EC", "#FFFDF8", "#E5DCCB",
        "#1F1B14", "#5C5343",
        "#8C580B", "#754908", "#5E3A06", "#FFFFFF",
        "#F5EAD6", "#6B4207",
        "#FEF4DC", "#7A4F01", "#E2BE74",
        "#B42318", "#FDF3F2", "#F9E4E2", "#E5B8B3",
        "#EFE7D8", "#E4D9C4",
        "#FFFDF8", "#7E7462",
        "#EFE9DC", "#7D7362",
        "#8C580B", "#000000");

    private static readonly ThemePalette QubaDark = new(
        ThemePack.QubaSandGold, false,
        "#181510", "#221E17", "#362F24",
        "#F5EFE4", "#B8AC97",
        "#E5B55A", "#EEBF6B", "#D4A247", "#1A1308",
        "#332917", "#F2CE84",
        "#352812", "#F5CB74", "#6B5122",
        "#F07067", "#2D1D1A", "#3D2622", "#6E3C35",
        "#2E281F", "#3B3428",
        "#181510", "#7E7462",
        "#1E1A14", "#827868",
        "#E5B55A", "#000000");

    private static readonly ThemePalette AndalusLight = new(
        ThemePack.AndalusCobalt, true,
        "#F4F6FA", "#FFFFFF", "#DCE2EE",
        "#151B26", "#4C5668",
        "#1D4F91", "#163F76", "#11325E", "#FFFFFF",
        "#E4EDF9", "#163D72",
        "#FEF6E6", "#7A4F01", "#E5C47E",
        "#B42318", "#FDF3F2", "#F9E4E2", "#E5B8B3",
        "#E9EEF7", "#DCE4F2",
        "#FFFFFF", "#707A8C",
        "#EAEEF5", "#707A8C",
        "#1D4F91", "#000000");

    private static readonly ThemePalette AndalusDark = new(
        ThemePack.AndalusCobalt, false,
        "#12161E", "#1A202B", "#2B3445",
        "#EEF2F8", "#A3AFC2",
        "#6CA8F2", "#82B7F6", "#5594E4", "#0D1829",
        "#1B2B44", "#A4CAFA",
        "#2F2513", "#F4C76B", "#634D23",
        "#F07067", "#2C1C1D", "#3B2426", "#6C3B3D",
        "#242C3B", "#2F394D",
        "#12161E", "#6B778C",
        "#171C26", "#737F94",
        "#6CA8F2", "#000000");

    private static readonly ThemePalette FajrLight = new(
        ThemePack.FajrMist, true,
        "#F3F7F8", "#FFFFFF", "#DAE4E7",
        "#162024", "#4A5B61",
        "#1E6270", "#17505C", "#113F49", "#FFFFFF",
        "#E2EFF2", "#154B57",
        "#FEF6E6", "#7A4F01", "#E5C47E",
        "#B42318", "#FDF3F2", "#F9E4E2", "#E5B8B3",
        "#E7EFF1", "#DAE5E8",
        "#FFFFFF", "#6D7F85",
        "#E8EFF1", "#6D7F85",
        "#1E6270", "#000000");

    private static readonly ThemePalette FajrDark = new(
        ThemePack.FajrMist, false,
        "#12181B", "#192226", "#2B383E",
        "#EDF3F5", "#A0B3B9",
        "#66BDD0", "#7CC9DA", "#51ABC0", "#0C1B1F",
        "#173038", "#9AD7E5",
        "#2E2412", "#F4C76B", "#614B22",
        "#F07067", "#2B1D1D", "#3A2525", "#6B3C3C",
        "#232F35", "#2E3D44",
        "#12181B", "#697D84",
        "#161E22", "#70848B",
        "#66BDD0", "#000000");

    private static readonly ThemePalette SaffronLight = new(
        ThemePack.SaffronClay, true,
        "#FAF5F1", "#FFFDFB", "#E6D9D1",
        "#221916", "#5E4E48",
        "#9C3F23", "#82331B", "#6A2915", "#FFFFFF",
        "#F7E7DF", "#7B3019",
        "#FEF5E2", "#7A4F01", "#E5C07B",
        "#B42318", "#FDF3F2", "#F9E4E2", "#E5B8B3",
        "#F1E6DF", "#E6D6CC",
        "#FFFDFB", "#827069",
        "#F1E9E3", "#806F68",
        "#9C3F23", "#000000");

    private static readonly ThemePalette SaffronDark = new(
        ThemePack.SaffronClay, false,
        "#1A1412", "#241C19", "#3A2D28",
        "#F6EFEA", "#BAABA4",
        "#E68C6B", "#EE9E80", "#D67856", "#1E0E09",
        "#38231C", "#F3B299",
        "#332614", "#F4C76B", "#684E24",
        "#F07067", "#301C1B", "#402423", "#733B37",
        "#312622", "#3F312C",
        "#1A1412", "#84726A",
        "#201815", "#87756D",
        "#E68C6B", "#000000");

    public static bool ResolveIsLight(ThemeAppearanceMode mode, bool windowsIsLight) => mode switch
    {
        ThemeAppearanceMode.Light => true,
        ThemeAppearanceMode.Dark => false,
        _ => windowsIsLight
    };

    public static ThemePalette GetPalette(ThemePack pack, bool isLight) => pack switch
    {
        ThemePack.QubaSandGold => isLight ? QubaLight : QubaDark,
        ThemePack.AndalusCobalt => isLight ? AndalusLight : AndalusDark,
        ThemePack.FajrMist => isLight ? FajrLight : FajrDark,
        ThemePack.SaffronClay => isLight ? SaffronLight : SaffronDark,
        _ => isLight ? MadinahLight : MadinahDark
    };
}
