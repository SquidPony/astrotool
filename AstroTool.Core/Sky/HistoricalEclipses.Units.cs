namespace AstroTool.Core.Sky;

/// <summary>Halves of a Chinese double hour: the whole shí, its first half (chū 初) or its second (zhèng 正).</summary>
public enum ShiHalf { Whole, Chu, Zheng }

/// <summary>
/// Chinese time units as found in eclipse records, converted to what <see cref="HistoricalEclipses.Constrain"/> works
/// with. Only conversions: which clock the result is on (sundial or mean time) is the user's choice.
/// <para>
/// Definitions used (DECISIONS.md, "Source check 2 (Opus round 9)", where each is cited):
/// the day of 100 kè 刻 (14.4 min) until 1628 (Sôma, Kawabata &amp; Tanikawa 2004, PASJ 56, 887, §1), with short-lived
/// systems of 120 kè (Emperor Ai, 5 BCE, soon dropped; again under Wang Mang), 96 kè (Liang, Tianjian 6 = 507) and
/// 108 kè (Liang, Datong 10 = 544, until Chen went back to 100 in the Tianjia era, 560–566): Suishu ch. 19; 96 kè
/// (15 min) after 1628 (Sôma et al.), officially under the Qing from 1645.
/// Twelve double hours shí 時 of two hours of apparent solar time, zǐ 子 from 23:00 to 01:00 (Stephenson 2007, JAHH 10,
/// 211, table 1), but from 0:00 to 2:00 in Song-dynasty sources (Sôma et al. §3.6, from Songshi ch. 70 and 76:
/// "1 hour should be added" to Stephenson's and Steele's tables for the Song). Each double hour begins at 0 kè 0 fēn
/// (Sôma et al. §3.4–3.6), so "n kè" is the interval from n to n + 1 kè elapsed; Stephenson 2007 (p. 213, after
/// Needham et al. 1986) takes its midpoint. Halves chū 初 and zhèng 正 of 4⅙ kè each from the end of the Tang
/// (Sôma et al. §1, from Yuanshi). The night from dusk to dawn in five equal watches gēng 更, each of five points
/// diǎn 點 (taken at their midpoints), dusk and dawn 2.5 kè after sunset and before sunrise (Suishu ch. 19;
/// Stephenson 2007 p. 214; Sôma et al. §3.2).
/// </para>
/// </summary>
public static class ChineseTime
{
    /// <summary>Dusk after sunset and dawn before sunrise, in kè.</summary>
    public const double DuskKe = 2.5;

    /// <summary>Day divisions offered, with the periods they belong to (see the class remarks for the sources).</summary>
    public static readonly (double KePerDay, string Label)[] Systems =
    [
        (100, "100 kè (to 1628)"),
        (96, "96 kè (Liang 507–544; from 1628, Qing)"),
        (108, "108 kè (Liang 544 – Chen c. 560)"),
        (120, "120 kè (5 BCE; Wang Mang)"),
    ];

    /// <summary>First and last years of the Song dynasty, whose sources start zǐ at 0:00 (Sôma et al. 2004 §3.6).</summary>
    public const int SongFirstYear = 960, SongLastYear = 1279;

    /// <summary>Hours in <paramref name="ke"/> kè of a day of <paramref name="kePerDay"/>.</summary>
    public static double KeHours(double ke, double kePerDay = 100) => ke * 24 / kePerDay;

    /// <summary>
    /// Sundial hour at which a double hour (0 = zǐ … 11 = hài) or its zhèng half begins; <paramref name="song"/>: the
    /// Song count, zǐ from 0:00 (one hour later throughout).
    /// </summary>
    public static double ShiStart(int branch, bool zheng = false, bool song = false) =>
        TimeSystems.Wrap24(2 * branch - 1 + (zheng ? 1 : 0) + (song ? 1 : 0));

    /// <summary>
    /// A kè count "n kè" (after midnight, or within a double hour or half) as kè elapsed and the half-width covered:
    /// the n-th interval from n to n + 1, taken at its midpoint (Stephenson 2007, p. 213).
    /// </summary>
    public static (double Ke, double HalfWidth) KeInterval(double n) => (n + 0.5, 0.5);

    /// <summary>
    /// A reading "branch [chū | zhèng] [n kè]" as a time of day (0–24 h) and the half-width of what it covers: the
    /// whole double hour ± 1 h, a half ± 0.5 h; with kè, the n-th kè from the start of the double hour or half ± half
    /// a kè (see <see cref="KeInterval"/>).
    /// </summary>
    public static (double Hours, double HalfWidth) Shi(int branch, ShiHalf half, double? ke = null, double kePerDay = 100, bool song = false)
    {
        double start = ShiStart(branch, half == ShiHalf.Zheng, song);
        if (ke is { } n)
        {
            var (mid, hw) = KeInterval(n);
            return (TimeSystems.Wrap24(start + KeHours(mid, kePerDay)), KeHours(hw, kePerDay));
        }
        return half == ShiHalf.Whole ? (TimeSystems.Wrap24(start + 1), 1) : (TimeSystems.Wrap24(start + 0.5), 0.5);
    }

    /// <summary>A reading "gēng g [point p]" (both from 1) as watches elapsed since dusk and the half-width it covers.</summary>
    public static (double Watches, double HalfWidth) Watch(int geng, int? point = null) =>
        point is { } p ? (geng - 1 + (p - 0.5) / 5, 0.1) : (geng - 0.5, 0.5);

    /// <summary>"shēn zhèng 2 kè", "zǐ", "zǐ (Song count)", "3 gēng 2 diǎn".</summary>
    public static string ShiText(int branch, ShiHalf half, double? ke, bool song = false) =>
        $"{TimeSystems.Shichen[branch].Pinyin.ToLowerInvariant()}{half switch { ShiHalf.Chu => " chū", ShiHalf.Zheng => " zhèng", _ => "" }}"
        + (ke is { } n ? $" {n.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} kè" : "")
        + (song ? " (Song count)" : "");

    public static string WatchText(int geng, int? point) => point is { } p ? $"{geng} gēng {p} diǎn" : $"{geng} gēng";
}

public static partial class HistoricalEclipses
{
    /// <summary>
    /// Dip of a flat (sea or plain) horizon seen from <paramref name="eyeHeightM"/> metres above it, degrees, with
    /// standard terrestrial refraction: 1.76′ √h (the navigators' formula, Bowditch, NGA Pub. 9, 2019, vol. 1,
    /// appendix B). 10–15 m on the walls of Babylon: 0.09–0.11°.
    /// </summary>
    public static double HorizonDipDeg(double eyeHeightM) => 1.76 / 60 * Math.Sqrt(Math.Max(0, eyeHeightM));
}
