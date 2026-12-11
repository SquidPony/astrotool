namespace AstroTool.Core.Sky;

/// <summary>Halves of a Chinese double hour: the whole shí, its first half (chū 初) or its second (zhèng 正).</summary>
public enum ShiHalf { Whole, Chu, Zheng }

/// <summary>
/// Chinese time units as found in eclipse records, converted to what <see cref="HistoricalEclipses.Constrain"/> works
/// with. Only conversions: which clock the result is on (sundial or mean time) is the user's choice.
/// <para>
/// Definitions used (DECISIONS.md, "Eclipse record statements"; written from memory, not checked against a source):
/// the day of 100 kè 刻 (14.4 min) from the Han to the end of the Ming, with short-lived systems of 120 kè (5 BCE,
/// and again under Wang Mang), 96 and 108 kè (Liang, 507 and 544 CE) and 96 kè (15 min) under the Qing from 1645.
/// Twelve double hours shí 時 of two hours of apparent solar time, zǐ 子 from 23:00 to 01:00; from the Tang onward each
/// is split into a first half chū 初 and a second zhèng 正, and kè are counted from the start of the half (in the
/// 100-kè day a half holds 4 kè and a sixth). The night from dusk to dawn in five equal watches gēng 更, each of five
/// points diǎn 點, dusk and dawn 2.5 kè after sunset and before sunrise.
/// </para>
/// </summary>
public static class ChineseTime
{
    /// <summary>Dusk after sunset and dawn before sunrise, in kè.</summary>
    public const double DuskKe = 2.5;

    /// <summary>Day divisions offered, with the periods they belong to (from memory, see the class remarks).</summary>
    public static readonly (double KePerDay, string Label)[] Systems =
    [
        (100, "100 kè (Han to Ming)"),
        (96, "96 kè (Liang 507–544; Qing from 1645)"),
        (108, "108 kè (Liang from 544)"),
        (120, "120 kè (5 BCE; Wang Mang)"),
    ];

    /// <summary>Hours in <paramref name="ke"/> kè of a day of <paramref name="kePerDay"/>.</summary>
    public static double KeHours(double ke, double kePerDay = 100) => ke * 24 / kePerDay;

    /// <summary>Sundial hour at which a double hour (0 = zǐ … 11 = hài) or its zhèng half begins.</summary>
    public static double ShiStart(int branch, bool zheng = false) => TimeSystems.Wrap24(2 * branch - 1 + (zheng ? 1 : 0));

    /// <summary>
    /// A reading "branch [chū | zhèng] [n kè]" as a time of day (0–24 h) and the half-width of what it covers: the
    /// whole double hour ± 1 h, a half ± 0.5 h; with kè, the start of the double hour or half plus n kè, exact.
    /// </summary>
    public static (double Hours, double HalfWidth) Shi(int branch, ShiHalf half, double? ke = null, double kePerDay = 100)
    {
        double start = ShiStart(branch, half == ShiHalf.Zheng);
        if (ke is { } n) return (TimeSystems.Wrap24(start + KeHours(n, kePerDay)), 0);
        return half == ShiHalf.Whole ? (TimeSystems.Wrap24(start + 1), 1) : (TimeSystems.Wrap24(start + 0.5), 0.5);
    }

    /// <summary>A reading "gēng g [point p]" (both from 1) as watches elapsed since dusk and the half-width it covers.</summary>
    public static (double Watches, double HalfWidth) Watch(int geng, int? point = null) =>
        point is { } p ? (geng - 1 + (p - 0.5) / 5, 0.1) : (geng - 0.5, 0.5);

    /// <summary>"shēn zhèng 2 kè", "zǐ", "3 gēng 2 diǎn".</summary>
    public static string ShiText(int branch, ShiHalf half, double? ke) =>
        $"{TimeSystems.Shichen[branch].Pinyin.ToLowerInvariant()}{half switch { ShiHalf.Chu => " chū", ShiHalf.Zheng => " zhèng", _ => "" }}"
        + (ke is { } n ? $" {n.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} kè" : "");

    public static string WatchText(int geng, int? point) => point is { } p ? $"{geng} gēng {p} diǎn" : $"{geng} gēng";
}

/// <summary>
/// Units of ancient eclipse records other than time (DECISIONS.md, "Eclipse record statements"; from memory, not
/// checked against a source): magnitudes in twelfths of the diameter (Babylonian fingers and Greek digits) or in fēn
/// 分 (tenths, or fifteenths in some Chinese systems); altitudes in Babylonian cubits of 2° and fingers of 5′
/// (24 to the cubit; some authors take the cubit as 2.5°).
/// </summary>
public static class RecordUnits
{
    public const double CubitDeg = 2.0;
    public const double FingerDeg = CubitDeg / 24;
}

public static partial class HistoricalEclipses
{
    /// <summary>
    /// Dip of a flat (sea or plain) horizon seen from <paramref name="eyeHeightM"/> metres above it, degrees, with
    /// standard terrestrial refraction: 1.76′ √h (the navigators' formula). 10–15 m on the walls of Babylon: 0.09–0.11°.
    /// </summary>
    public static double HorizonDipDeg(double eyeHeightM) => 1.76 / 60 * Math.Sqrt(Math.Max(0, eyeHeightM));
}
