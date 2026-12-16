using System;
using System.Windows.Media;
using Snip.Models;

namespace Snip.Theme;

public sealed record M3ColorScheme(
    Color Primary,
    Color OnPrimary,
    Color PrimaryContainer,
    Color OnPrimaryContainer,
    Color Secondary,
    Color OnSecondary,
    Color SecondaryContainer,
    Color OnSecondaryContainer,
    Color Tertiary,
    Color OnTertiary,
    Color TertiaryContainer,
    Color OnTertiaryContainer,
    Color Error,
    Color OnError,
    Color ErrorContainer,
    Color OnErrorContainer,
    Color Surface,
    Color OnSurface,
    Color OnSurfaceVariant,
    Color SurfaceContainerLowest,
    Color SurfaceContainerLow,
    Color SurfaceContainer,
    Color SurfaceContainerHigh,
    Color SurfaceContainerHighest,
    Color Outline,
    Color OutlineVariant,
    Color InverseSurface,
    Color InverseOnSurface,
    Color InversePrimary,
    Color Scrim
)
{
    private static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static Color GetSeedSwatchColor(ColorSeedPreset preset, Color? systemAccent = null) => preset switch
    {
        ColorSeedPreset.Antigravity => Hex("#2560A3"),
        ColorSeedPreset.OceanBlue => Hex("#0B57D0"),
        ColorSeedPreset.MaterialViolet => Hex("#6750A4"),
        ColorSeedPreset.SageGreen => Hex("#2E6B4E"),
        ColorSeedPreset.TerracottaRose => Hex("#A53D47"),
        ColorSeedPreset.WarmAmber => Hex("#8F5700"),
        ColorSeedPreset.SystemAccent => systemAccent ?? Hex("#2560A3"),
        _ => Hex("#2560A3")
    };

    public static string GetSeedDisplayName(ColorSeedPreset preset) => preset switch
    {
        ColorSeedPreset.Antigravity => "Antigravity 极简灰",
        ColorSeedPreset.OceanBlue => "晴空蓝",
        ColorSeedPreset.MaterialViolet => "曜石紫",
        ColorSeedPreset.SageGreen => "青苔绿",
        ColorSeedPreset.TerracottaRose => "绯红陶",
        ColorSeedPreset.WarmAmber => "琥珀金",
        ColorSeedPreset.SystemAccent => "跟随系统",
        _ => "Antigravity 极简灰"
    };

    public static M3ColorScheme Create(ColorSeedPreset preset, bool isDark, Color? systemAccent = null)
    {
        return preset switch
        {
            ColorSeedPreset.Antigravity => isDark ? AntigravityDark : AntigravityLight,
            ColorSeedPreset.OceanBlue => isDark ? OceanBlueDark : OceanBlueLight,
            ColorSeedPreset.MaterialViolet => isDark ? MaterialVioletDark : MaterialVioletLight,
            ColorSeedPreset.SageGreen => isDark ? SageGreenDark : SageGreenLight,
            ColorSeedPreset.TerracottaRose => isDark ? TerracottaRoseDark : TerracottaRoseLight,
            ColorSeedPreset.WarmAmber => isDark ? WarmAmberDark : WarmAmberLight,
            ColorSeedPreset.SystemAccent => FromSeedColor(systemAccent ?? Hex("#1967D2"), isDark),
            _ => isDark ? AntigravityDark : AntigravityLight
        };
    }

    // Neutral grayscale surfaces with a calm steel-cobalt blue (#2560A3) accent. Surfaces stay R=G=B.

    private static readonly M3ColorScheme AntigravityLight = new(
        Primary: Hex("#2560A3"),
        OnPrimary: Hex("#FFFFFF"),
        PrimaryContainer: Hex("#E9EFF5"),
        OnPrimaryContainer: Hex("#163A63"),
        Secondary: Hex("#525252"),
        OnSecondary: Hex("#FFFFFF"),
        SecondaryContainer: Hex("#DCDCDC"),
        OnSecondaryContainer: Hex("#1D1D1D"),
        Tertiary: Hex("#2560A3"),
        OnTertiary: Hex("#FFFFFF"),
        TertiaryContainer: Hex("#E6EEF7"),
        OnTertiaryContainer: Hex("#163A63"),
        Error: Hex("#DC2626"),
        OnError: Hex("#FFFFFF"),
        ErrorContainer: Hex("#FEE2E2"),
        OnErrorContainer: Hex("#7F1D1D"),
        Surface: Hex("#F8F8F8"),
        OnSurface: Hex("#1D1D1D"),
        OnSurfaceVariant: Hex("#676767"),
        SurfaceContainerLowest: Hex("#FFFFFF"),
        SurfaceContainerLow: Hex("#F3F3F3"),
        SurfaceContainer: Hex("#F4F4F4"),
        SurfaceContainerHigh: Hex("#ECECEC"),
        SurfaceContainerHighest: Hex("#DCDCDC"),
        Outline: Hex("#717171"),
        OutlineVariant: Hex("#E7E7E7"),
        InverseSurface: Hex("#1F1F1F"),
        InverseOnSurface: Hex("#F4F4F4"),
        InversePrimary: Hex("#6BA3E3"),
        Scrim: Hex("#80000000")
    );

    private static readonly M3ColorScheme AntigravityDark = new(
        Primary: Hex("#6B9BD2"),
        OnPrimary: Hex("#08192C"),
        PrimaryContainer: Hex("#14253B"),
        OnPrimaryContainer: Hex("#C8DDF5"),
        Secondary: Hex("#8E8E8E"),
        OnSecondary: Hex("#121212"),
        SecondaryContainer: Hex("#222222"),
        OnSecondaryContainer: Hex("#E4E4E4"),
        Tertiary: Hex("#6B9BD2"),
        OnTertiary: Hex("#08192C"),
        TertiaryContainer: Hex("#14253B"),
        OnTertiaryContainer: Hex("#C8DDF5"),
        Error: Hex("#F87171"),
        OnError: Hex("#450A0A"),
        ErrorContainer: Hex("#7F1D1D"),
        OnErrorContainer: Hex("#FEE2E2"),
        Surface: Hex("#050505"),
        OnSurface: Hex("#E4E4E4"),
        OnSurfaceVariant: Hex("#8E8E8E"),
        SurfaceContainerLowest: Hex("#161616"),
        SurfaceContainerLow: Hex("#121212"),
        SurfaceContainer: Hex("#131313"),
        SurfaceContainerHigh: Hex("#202020"),
        SurfaceContainerHighest: Hex("#2E2E2E"),
        Outline: Hex("#7A7A7A"),
        OutlineVariant: Hex("#232323"),
        InverseSurface: Hex("#E4E4E4"),
        InverseOnSurface: Hex("#121212"),
        InversePrimary: Hex("#2560A3"),
        Scrim: Hex("#99000000")
    );

    // Curated official Material Design 3 tonal schemes

    private static readonly M3ColorScheme OceanBlueLight = new(
        Primary: Hex("#0B57D0"),
        OnPrimary: Hex("#FFFFFF"),
        PrimaryContainer: Hex("#D3E3FD"),
        OnPrimaryContainer: Hex("#041E49"),
        Secondary: Hex("#444746"),
        OnSecondary: Hex("#FFFFFF"),
        SecondaryContainer: Hex("#E8EDF5"),
        OnSecondaryContainer: Hex("#1F1F1F"),
        Tertiary: Hex("#5B6692"),
        OnTertiary: Hex("#FFFFFF"),
        TertiaryContainer: Hex("#E4E9FF"),
        OnTertiaryContainer: Hex("#182046"),
        Error: Hex("#B3261E"),
        OnError: Hex("#FFFFFF"),
        ErrorContainer: Hex("#F9DEDC"),
        OnErrorContainer: Hex("#410E0B"),
        Surface: Hex("#F6F9FE"),
        OnSurface: Hex("#1F1F1F"),
        OnSurfaceVariant: Hex("#444746"),
        SurfaceContainerLowest: Hex("#FFFFFF"),
        SurfaceContainerLow: Hex("#FFFFFF"),
        SurfaceContainer: Hex("#F0F4F9"),
        SurfaceContainerHigh: Hex("#E8EEF6"),
        SurfaceContainerHighest: Hex("#DCE3EC"),
        Outline: Hex("#747775"),
        OutlineVariant: Hex("#E2E7F0"),
        InverseSurface: Hex("#1E1F20"),
        InverseOnSurface: Hex("#E3E3E3"),
        InversePrimary: Hex("#A8C7FA"),
        Scrim: Hex("#80000000")
    );

    private static readonly M3ColorScheme OceanBlueDark = new(
        Primary: Hex("#A8C7FA"),
        OnPrimary: Hex("#062E6F"),
        PrimaryContainer: Hex("#1B3B6F"),
        OnPrimaryContainer: Hex("#D3E3FD"),
        Secondary: Hex("#C4C7C5"),
        OnSecondary: Hex("#282A2D"),
        SecondaryContainer: Hex("#282A2F"),
        OnSecondaryContainer: Hex("#E3E3E3"),
        Tertiary: Hex("#B8C4FF"),
        OnTertiary: Hex("#1F2B56"),
        TertiaryContainer: Hex("#333F6B"),
        OnTertiaryContainer: Hex("#DCE2FF"),
        Error: Hex("#F2B8B5"),
        OnError: Hex("#601410"),
        ErrorContainer: Hex("#8C1D18"),
        OnErrorContainer: Hex("#F9DEDC"),
        Surface: Hex("#131314"),
        OnSurface: Hex("#E3E3E3"),
        OnSurfaceVariant: Hex("#A8ABB3"),
        SurfaceContainerLowest: Hex("#1E1F20"),
        SurfaceContainerLow: Hex("#191A1C"),
        SurfaceContainer: Hex("#26282C"),
        SurfaceContainerHigh: Hex("#2E3137"),
        SurfaceContainerHighest: Hex("#383C43"),
        Outline: Hex("#8E918F"),
        OutlineVariant: Hex("#2E323B"),
        InverseSurface: Hex("#E3E3E3"),
        InverseOnSurface: Hex("#1F1F1F"),
        InversePrimary: Hex("#0B57D0"),
        Scrim: Hex("#99000000")
    );

    private static readonly M3ColorScheme MaterialVioletLight = new(
        Primary: Hex("#6750A4"),
        OnPrimary: Hex("#FFFFFF"),
        PrimaryContainer: Hex("#EADDFF"),
        OnPrimaryContainer: Hex("#21005D"),
        Secondary: Hex("#625B71"),
        OnSecondary: Hex("#FFFFFF"),
        SecondaryContainer: Hex("#E8DEF8"),
        OnSecondaryContainer: Hex("#1D192B"),
        Tertiary: Hex("#7D5260"),
        OnTertiary: Hex("#FFFFFF"),
        TertiaryContainer: Hex("#FFD8E4"),
        OnTertiaryContainer: Hex("#31111D"),
        Error: Hex("#B3261E"),
        OnError: Hex("#FFFFFF"),
        ErrorContainer: Hex("#F9DEDC"),
        OnErrorContainer: Hex("#410E0B"),
        Surface: Hex("#FEF7FF"),
        OnSurface: Hex("#1D1B20"),
        OnSurfaceVariant: Hex("#49454F"),
        SurfaceContainerLowest: Hex("#FFFFFF"),
        SurfaceContainerLow: Hex("#F7F2FA"),
        SurfaceContainer: Hex("#F3EDF7"),
        SurfaceContainerHigh: Hex("#ECE6F0"),
        SurfaceContainerHighest: Hex("#E6E0E9"),
        Outline: Hex("#79747E"),
        OutlineVariant: Hex("#CAC4D0"),
        InverseSurface: Hex("#322F35"),
        InverseOnSurface: Hex("#F5EFF7"),
        InversePrimary: Hex("#D0BCFF"),
        Scrim: Hex("#80000000")
    );

    private static readonly M3ColorScheme MaterialVioletDark = new(
        Primary: Hex("#D0BCFF"),
        OnPrimary: Hex("#381E72"),
        PrimaryContainer: Hex("#4F378B"),
        OnPrimaryContainer: Hex("#EADDFF"),
        Secondary: Hex("#CCC2DC"),
        OnSecondary: Hex("#332D41"),
        SecondaryContainer: Hex("#4A4458"),
        OnSecondaryContainer: Hex("#E8DEF8"),
        Tertiary: Hex("#EFB8C8"),
        OnTertiary: Hex("#492532"),
        TertiaryContainer: Hex("#633B48"),
        OnTertiaryContainer: Hex("#FFD8E4"),
        Error: Hex("#F2B8B5"),
        OnError: Hex("#601410"),
        ErrorContainer: Hex("#8C1D18"),
        OnErrorContainer: Hex("#F9DEDC"),
        Surface: Hex("#141218"),
        OnSurface: Hex("#E6E0E9"),
        OnSurfaceVariant: Hex("#CAC4D0"),
        SurfaceContainerLowest: Hex("#0F0D13"),
        SurfaceContainerLow: Hex("#1D1B20"),
        SurfaceContainer: Hex("#211F26"),
        SurfaceContainerHigh: Hex("#2B2930"),
        SurfaceContainerHighest: Hex("#36343B"),
        Outline: Hex("#938F99"),
        OutlineVariant: Hex("#49454F"),
        InverseSurface: Hex("#E6E0E9"),
        InverseOnSurface: Hex("#322F35"),
        InversePrimary: Hex("#6750A4"),
        Scrim: Hex("#99000000")
    );

    private static readonly M3ColorScheme SageGreenLight = new(
        Primary: Hex("#296A47"),
        OnPrimary: Hex("#FFFFFF"),
        PrimaryContainer: Hex("#AEF2C5"),
        OnPrimaryContainer: Hex("#002111"),
        Secondary: Hex("#4E6354"),
        OnSecondary: Hex("#FFFFFF"),
        SecondaryContainer: Hex("#D0E8D6"),
        OnSecondaryContainer: Hex("#0B1F14"),
        Tertiary: Hex("#3C6472"),
        OnTertiary: Hex("#FFFFFF"),
        TertiaryContainer: Hex("#C0E9FA"),
        OnTertiaryContainer: Hex("#001F28"),
        Error: Hex("#BA1A1A"),
        OnError: Hex("#FFFFFF"),
        ErrorContainer: Hex("#FFDAD6"),
        OnErrorContainer: Hex("#410002"),
        Surface: Hex("#F6FBF4"),
        OnSurface: Hex("#171D19"),
        OnSurfaceVariant: Hex("#404942"),
        SurfaceContainerLowest: Hex("#FFFFFF"),
        SurfaceContainerLow: Hex("#F0F5EE"),
        SurfaceContainer: Hex("#EAEFE9"),
        SurfaceContainerHigh: Hex("#E4EAE3"),
        SurfaceContainerHighest: Hex("#DFE4DD"),
        Outline: Hex("#707972"),
        OutlineVariant: Hex("#C0C9C0"),
        InverseSurface: Hex("#2C322D"),
        InverseOnSurface: Hex("#EDF2EC"),
        InversePrimary: Hex("#92D5AA"),
        Scrim: Hex("#80000000")
    );

    private static readonly M3ColorScheme SageGreenDark = new(
        Primary: Hex("#92D5AA"),
        OnPrimary: Hex("#00391F"),
        PrimaryContainer: Hex("#095231"),
        OnPrimaryContainer: Hex("#AEF2C5"),
        Secondary: Hex("#B5CCBA"),
        OnSecondary: Hex("#203528"),
        SecondaryContainer: Hex("#374B3D"),
        OnSecondaryContainer: Hex("#D0E8D6"),
        Tertiary: Hex("#A4CDDD"),
        OnTertiary: Hex("#063542"),
        TertiaryContainer: Hex("#234C5A"),
        OnTertiaryContainer: Hex("#C0E9FA"),
        Error: Hex("#FFB4AB"),
        OnError: Hex("#690005"),
        ErrorContainer: Hex("#93000A"),
        OnErrorContainer: Hex("#FFDAD6"),
        Surface: Hex("#0F1511"),
        OnSurface: Hex("#DFE4DD"),
        OnSurfaceVariant: Hex("#C0C9C0"),
        SurfaceContainerLowest: Hex("#0A0F0C"),
        SurfaceContainerLow: Hex("#171D19"),
        SurfaceContainer: Hex("#1B211D"),
        SurfaceContainerHigh: Hex("#262B27"),
        SurfaceContainerHighest: Hex("#313632"),
        Outline: Hex("#8A938B"),
        OutlineVariant: Hex("#404942"),
        InverseSurface: Hex("#DFE4DD"),
        InverseOnSurface: Hex("#2C322D"),
        InversePrimary: Hex("#296A47"),
        Scrim: Hex("#99000000")
    );

    private static readonly M3ColorScheme TerracottaRoseLight = new(
        Primary: Hex("#9C404A"),
        OnPrimary: Hex("#FFFFFF"),
        PrimaryContainer: Hex("#FFDADC"),
        OnPrimaryContainer: Hex("#40000C"),
        Secondary: Hex("#765659"),
        OnSecondary: Hex("#FFFFFF"),
        SecondaryContainer: Hex("#FFDADC"),
        OnSecondaryContainer: Hex("#2C1517"),
        Tertiary: Hex("#785930"),
        OnTertiary: Hex("#FFFFFF"),
        TertiaryContainer: Hex("#FFDDB6"),
        OnTertiaryContainer: Hex("#2A1800"),
        Error: Hex("#BA1A1A"),
        OnError: Hex("#FFFFFF"),
        ErrorContainer: Hex("#FFDAD6"),
        OnErrorContainer: Hex("#410002"),
        Surface: Hex("#FFF8F7"),
        OnSurface: Hex("#22191A"),
        OnSurfaceVariant: Hex("#524344"),
        SurfaceContainerLowest: Hex("#FFFFFF"),
        SurfaceContainerLow: Hex("#FFF0F0"),
        SurfaceContainer: Hex("#FCEAE9"),
        SurfaceContainerHigh: Hex("#F6E4E4"),
        SurfaceContainerHighest: Hex("#F0DEDE"),
        Outline: Hex("#847374"),
        OutlineVariant: Hex("#D7C1C2"),
        InverseSurface: Hex("#382E2E"),
        InverseOnSurface: Hex("#FEEDEC"),
        InversePrimary: Hex("#FFB2B8"),
        Scrim: Hex("#80000000")
    );

    private static readonly M3ColorScheme TerracottaRoseDark = new(
        Primary: Hex("#FFB2B8"),
        OnPrimary: Hex("#5F121F"),
        PrimaryContainer: Hex("#7D2934"),
        OnPrimaryContainer: Hex("#FFDADC"),
        Secondary: Hex("#E6BDBF"),
        OnSecondary: Hex("#44292C"),
        SecondaryContainer: Hex("#5C3F42"),
        OnSecondaryContainer: Hex("#FFDADC"),
        Tertiary: Hex("#E9C08F"),
        OnTertiary: Hex("#442B07"),
        TertiaryContainer: Hex("#5D411B"),
        OnTertiaryContainer: Hex("#FFDDB6"),
        Error: Hex("#FFB4AB"),
        OnError: Hex("#690005"),
        ErrorContainer: Hex("#93000A"),
        OnErrorContainer: Hex("#FFDAD6"),
        Surface: Hex("#1A1112"),
        OnSurface: Hex("#F0DEDE"),
        OnSurfaceVariant: Hex("#D7C1C2"),
        SurfaceContainerLowest: Hex("#140C0D"),
        SurfaceContainerLow: Hex("#22191A"),
        SurfaceContainer: Hex("#261D1E"),
        SurfaceContainerHigh: Hex("#312828"),
        SurfaceContainerHighest: Hex("#3D3233"),
        Outline: Hex("#9F8C8D"),
        OutlineVariant: Hex("#524344"),
        InverseSurface: Hex("#F0DEDE"),
        InverseOnSurface: Hex("#382E2E"),
        InversePrimary: Hex("#9C404A"),
        Scrim: Hex("#99000000")
    );

    private static readonly M3ColorScheme WarmAmberLight = new(
        Primary: Hex("#855400"),
        OnPrimary: Hex("#FFFFFF"),
        PrimaryContainer: Hex("#FFDDB6"),
        OnPrimaryContainer: Hex("#2A1700"),
        Secondary: Hex("#705B41"),
        OnSecondary: Hex("#FFFFFF"),
        SecondaryContainer: Hex("#FCDDBD"),
        OnSecondaryContainer: Hex("#271905"),
        Tertiary: Hex("#53643E"),
        OnTertiary: Hex("#FFFFFF"),
        TertiaryContainer: Hex("#D6E9B9"),
        OnTertiaryContainer: Hex("#121F03"),
        Error: Hex("#BA1A1A"),
        OnError: Hex("#FFFFFF"),
        ErrorContainer: Hex("#FFDAD6"),
        OnErrorContainer: Hex("#410002"),
        Surface: Hex("#FFF8F3"),
        OnSurface: Hex("#211B13"),
        OnSurfaceVariant: Hex("#504539"),
        SurfaceContainerLowest: Hex("#FFFFFF"),
        SurfaceContainerLow: Hex("#FDF2E8"),
        SurfaceContainer: Hex("#F7ECE2"),
        SurfaceContainerHigh: Hex("#F1E6DC"),
        SurfaceContainerHighest: Hex("#EBE0D6"),
        Outline: Hex("#827567"),
        OutlineVariant: Hex("#D4C4B4"),
        InverseSurface: Hex("#372F27"),
        InverseOnSurface: Hex("#FDEEE2"),
        InversePrimary: Hex("#FFB95D"),
        Scrim: Hex("#80000000")
    );

    private static readonly M3ColorScheme WarmAmberDark = new(
        Primary: Hex("#FFB95D"),
        OnPrimary: Hex("#462A00"),
        PrimaryContainer: Hex("#653E00"),
        OnPrimaryContainer: Hex("#FFDDB6"),
        Secondary: Hex("#DFC2A3"),
        OnSecondary: Hex("#3F2D17"),
        SecondaryContainer: Hex("#57432B"),
        OnSecondaryContainer: Hex("#FCDDBD"),
        Tertiary: Hex("#BACD9E"),
        OnTertiary: Hex("#263514"),
        TertiaryContainer: Hex("#3C4C28"),
        OnTertiaryContainer: Hex("#D6E9B9"),
        Error: Hex("#FFB4AB"),
        OnError: Hex("#690005"),
        ErrorContainer: Hex("#93000A"),
        OnErrorContainer: Hex("#FFDAD6"),
        Surface: Hex("#19120B"),
        OnSurface: Hex("#EBE0D6"),
        OnSurfaceVariant: Hex("#D4C4B4"),
        SurfaceContainerLowest: Hex("#130D07"),
        SurfaceContainerLow: Hex("#211B13"),
        SurfaceContainer: Hex("#251F17"),
        SurfaceContainerHigh: Hex("#302921"),
        SurfaceContainerHighest: Hex("#3C342B"),
        Outline: Hex("#9D8E80"),
        OutlineVariant: Hex("#504539"),
        InverseSurface: Hex("#EBE0D6"),
        InverseOnSurface: Hex("#372F27"),
        InversePrimary: Hex("#855400"),
        Scrim: Hex("#99000000")
    );

    /// <summary>
    /// Generates a perceptual Material Design 3 tonal color scheme dynamically from any Windows accent color,
    /// matching CIE L* tone targets so contrast stays accessible across all hues (including green and yellow).
    /// </summary>
    public static M3ColorScheme FromSeedColor(Color seed, bool isDark)
    {
        RgbToHsl(seed, out double h, out double s, out _);
        double primarySat = Math.Clamp(Math.Max(s, 0.48), 0.48, 0.80);
        double secondarySat = Math.Clamp(primarySat * 0.28, 0.10, 0.24);
        double neutralSat = Math.Clamp(primarySat * 0.14, 0.04, 0.12);
        double tertiaryHue = (h + 60.0) % 360.0;

        if (!isDark)
        {
            return new M3ColorScheme(
                Primary: ColorAtTone(h, primarySat, 40),
                OnPrimary: Colors.White,
                PrimaryContainer: ColorAtTone(h, Math.Min(primarySat + 0.10, 0.88), 90),
                OnPrimaryContainer: ColorAtTone(h, primarySat, 10),
                Secondary: ColorAtTone(h, secondarySat, 40),
                OnSecondary: Colors.White,
                SecondaryContainer: ColorAtTone(h, secondarySat + 0.10, 90),
                OnSecondaryContainer: ColorAtTone(h, secondarySat, 10),
                Tertiary: ColorAtTone(tertiaryHue, secondarySat + 0.14, 40),
                OnTertiary: Colors.White,
                TertiaryContainer: ColorAtTone(tertiaryHue, secondarySat + 0.20, 90),
                OnTertiaryContainer: ColorAtTone(tertiaryHue, secondarySat + 0.14, 10),
                Error: Hex("#BA1A1A"),
                OnError: Colors.White,
                ErrorContainer: Hex("#FFDAD6"),
                OnErrorContainer: Hex("#410002"),
                Surface: ColorAtTone(h, neutralSat, 98),
                OnSurface: ColorAtTone(h, neutralSat, 10),
                OnSurfaceVariant: ColorAtTone(h, neutralSat + 0.03, 30),
                SurfaceContainerLowest: Colors.White,
                SurfaceContainerLow: ColorAtTone(h, neutralSat, 96),
                SurfaceContainer: ColorAtTone(h, neutralSat, 94),
                SurfaceContainerHigh: ColorAtTone(h, neutralSat, 92),
                SurfaceContainerHighest: ColorAtTone(h, neutralSat, 90),
                Outline: ColorAtTone(h, neutralSat + 0.02, 50),
                OutlineVariant: ColorAtTone(h, neutralSat + 0.03, 80),
                InverseSurface: ColorAtTone(h, neutralSat, 20),
                InverseOnSurface: ColorAtTone(h, neutralSat, 95),
                InversePrimary: ColorAtTone(h, primarySat, 80),
                Scrim: Hex("#80000000")
            );
        }

        return new M3ColorScheme(
            Primary: ColorAtTone(h, Math.Min(primarySat + 0.08, 0.86), 80),
            OnPrimary: ColorAtTone(h, primarySat, 20),
            PrimaryContainer: ColorAtTone(h, primarySat, 30),
            OnPrimaryContainer: ColorAtTone(h, Math.Min(primarySat + 0.08, 0.88), 90),
            Secondary: ColorAtTone(h, secondarySat + 0.06, 80),
            OnSecondary: ColorAtTone(h, secondarySat, 20),
            SecondaryContainer: ColorAtTone(h, secondarySat, 30),
            OnSecondaryContainer: ColorAtTone(h, secondarySat + 0.08, 90),
            Tertiary: ColorAtTone(tertiaryHue, secondarySat + 0.14, 80),
            OnTertiary: ColorAtTone(tertiaryHue, secondarySat + 0.10, 20),
            TertiaryContainer: ColorAtTone(tertiaryHue, secondarySat + 0.10, 30),
            OnTertiaryContainer: ColorAtTone(tertiaryHue, secondarySat + 0.18, 90),
            Error: Hex("#FFB4AB"),
            OnError: Hex("#690005"),
            ErrorContainer: Hex("#93000A"),
            OnErrorContainer: Hex("#FFDAD6"),
            Surface: ColorAtTone(h, neutralSat, 6),
            OnSurface: ColorAtTone(h, neutralSat, 90),
            OnSurfaceVariant: ColorAtTone(h, neutralSat + 0.03, 80),
            SurfaceContainerLowest: ColorAtTone(h, neutralSat, 4),
            SurfaceContainerLow: ColorAtTone(h, neutralSat, 10),
            SurfaceContainer: ColorAtTone(h, neutralSat, 12),
            SurfaceContainerHigh: ColorAtTone(h, neutralSat, 17),
            SurfaceContainerHighest: ColorAtTone(h, neutralSat, 22),
            Outline: ColorAtTone(h, neutralSat + 0.02, 60),
            OutlineVariant: ColorAtTone(h, neutralSat + 0.03, 30),
            InverseSurface: ColorAtTone(h, neutralSat, 90),
            InverseOnSurface: ColorAtTone(h, neutralSat, 20),
            InversePrimary: ColorAtTone(h, primarySat, 40),
            Scrim: Hex("#99000000")
        );
    }

    private static Color ColorAtTone(double hue, double saturation, double tone)
    {
        tone = Math.Clamp(tone, 0.0, 100.0);
        double targetY = tone <= 8.0
            ? (tone / 903.2962962962963)
            : Math.Pow((tone + 16.0) / 116.0, 3.0);

        double lo = 0.0;
        double hi = 1.0;
        for (int i = 0; i < 16; i++)
        {
            double mid = (lo + hi) * 0.5;
            double lum = ComputeRelativeLuminance(HslToRgb(hue, saturation, mid));
            if (lum < targetY)
                lo = mid;
            else
                hi = mid;
        }

        return HslToRgb(hue, saturation, (lo + hi) * 0.5);
    }

    private static double ComputeRelativeLuminance(Color c)
    {
        static double ToLinear(byte ch)
        {
            double s = ch / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * ToLinear(c.R) + 0.7152 * ToLinear(c.G) + 0.0722 * ToLinear(c.B);
    }

    private static void RgbToHsl(Color color, out double h, out double s, out double l)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        l = (max + min) / 2.0;

        if (delta < 1e-6)
        {
            h = 215.0; // Default neutral blue hue
            s = 0.0;
            return;
        }

        s = l > 0.5 ? delta / (2.0 - max - min) : delta / (max + min);

        if (Math.Abs(max - r) < 1e-6)
            h = ((g - b) / delta) + (g < b ? 6.0 : 0.0);
        else if (Math.Abs(max - g) < 1e-6)
            h = ((b - r) / delta) + 2.0;
        else
            h = ((r - g) / delta) + 4.0;

        h *= 60.0;
    }

    private static Color HslToRgb(double h, double s, double l)
    {
        h = ((h % 360.0) + 360.0) % 360.0;
        s = Math.Clamp(s, 0.0, 1.0);
        l = Math.Clamp(l, 0.0, 1.0);

        double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
        double x = c * (1.0 - Math.Abs(((h / 60.0) % 2.0) - 1.0));
        double m = l - c / 2.0;

        (double r1, double g1, double b1) = h switch
        {
            < 60 => (c, x, 0.0),
            < 120 => (x, c, 0.0),
            < 180 => (0.0, c, x),
            < 240 => (0.0, x, c),
            < 300 => (x, 0.0, c),
            _ => (c, 0.0, x)
        };

        byte r = (byte)Math.Round(Math.Clamp((r1 + m) * 255.0, 0, 255));
        byte g = (byte)Math.Round(Math.Clamp((g1 + m) * 255.0, 0, 255));
        byte b = (byte)Math.Round(Math.Clamp((b1 + m) * 255.0, 0, 255));
        return Color.FromRgb(r, g, b);
    }
}
