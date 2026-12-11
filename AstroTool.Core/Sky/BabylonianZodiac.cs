using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>Which determination of the Babylonian zodiac's origin to use.</summary>
public enum ZodiacNorm
{
    /// <summary>Britton 2010: λ(Babylonian) − λ(tropical) = 3.20° − 1.3828° Y, Y in centuries from year 0 (± 0.1°).</summary>
    Britton2010,
    /// <summary>Huber 1958: 4°28′ (± 20′) at −100, i.e. 3.08° at year 0; the equation Gray and Steele (2008) recommend.</summary>
    Huber1958,
}

/// <summary>A place in the Babylonian zodiac: sign (0 = ḪUN, the Hired Man … 11 = zib.ME, the Tails) and degree within it.</summary>
public readonly record struct ZodiacPlace(int Sign, double Degree)
{
    /// <summary>Babylonian logogram of the sign, as the Diaries abbreviate it (Gray 2009, table 1.5).</summary>
    public string Logogram => BabylonianZodiac.Logograms[Sign];
    /// <summary>Meaning of the Babylonian name.</summary>
    public string Meaning => BabylonianZodiac.Meanings[Sign];
    /// <summary>The Greek–Latin sign that corresponds (Aries … Pisces).</summary>
    public string Latin => BabylonianZodiac.LatinNames[Sign];
    /// <summary>"12.4° ABSIN".</summary>
    public string Short => Degree.ToString("F1", CultureInfo.InvariantCulture) + "° " + Logogram;
    /// <summary>"12.4° ABSIN (Virgo)".</summary>
    public string Text => Short + " (" + Latin + ")";
    /// <summary>Within 2° of either end of the sign: the texts' "beginning" or "end" of a sign is uncertain there.</summary>
    public bool NearBoundary => Degree < 2 || Degree > 28;
}

/// <summary>
/// The Babylonian sidereal zodiac: twelve signs of 30° fixed to the stars (introduced about the end of the fifth century
/// BCE; Britton 2010, Steele 2007). A tropical longitude of date is moved into it by adding
/// Δλ = λ(Babylonian) − λ(tropical) = C − 1.3828° × Y, Y = astronomical year / 100 (the rate is general precession
/// in the last millennium BCE).
/// <list type="bullet">
/// <item>Britton, "Studies in Babylonian lunar theory III: the introduction of the uniform zodiac", Arch. Hist. Exact
///   Sci. 64 (2010) 617–663, p. 630: C = 3.20° ± 0.1° (from the abstract and the Swiss Ephemeris documentation, which
///   puts Spica at 29°15′ of the Furrow at −100 with it; the paper itself was not read).</item>
/// <item>Huber, "Über den Nullpunkt der babylonischen Ekliptik", Centaurus 5 (1958) 192–208: 4°28′ ± 20′ at −100
///   (Swiss Ephemeris documentation; standard deviation of one star 1°08′), C = 3.08°, the value Gray (2009, §3.5) uses
///   and Gray &amp; Steele (2008) recommend.</item>
/// </list>
/// Systems A and B of the mathematical texts use this one zodiac; where they differ is the place of the equinoxes in
/// it (System B puts them at 8° of their signs, Geminos I.9 as quoted by Steele; System A at 10°, from secondary
/// sources), which is a property of their solar schemes, not a second origin.
/// </summary>
public static class BabylonianZodiac
{
    public static readonly IReadOnlyList<string> Logograms = new[]
    {
        "ḪUN", "MÚL", "MAŠ", "KUŠÚ", "A", "ABSIN", "RÍN", "GÍR.TAB", "PA", "MÁŠ", "GU", "zib.ME",
    };

    public static readonly IReadOnlyList<string> Meanings = new[]
    {
        "Hired Man", "Stars", "Twins", "Crab", "Lion", "Furrow", "Balance", "Scorpion", "Pabilsag", "Goat-Fish", "Great One", "Tails",
    };

    public static readonly IReadOnlyList<string> LatinNames = new[]
    {
        "Aries", "Taurus", "Gemini", "Cancer", "Leo", "Virgo", "Libra", "Scorpius", "Sagittarius", "Capricornus", "Aquarius", "Pisces",
    };

    /// <summary>Rate of the offset, degrees per century (Britton's 1.3828°; general precession near 100 BCE).</summary>
    public const double RatePerCentury = 1.3828;

    /// <summary>The constant C (degrees at year 0) of a norm.</summary>
    public static double Constant(ZodiacNorm norm) => norm switch
    {
        ZodiacNorm.Huber1958 => 4 + 28.0 / 60 - RatePerCentury, // 4°28′ at −100 → 3.084° at year 0
        _ => 3.20,
    };

    /// <summary>Quoted uncertainty of the constant (degrees).</summary>
    public static double ConstantSigma(ZodiacNorm norm) => norm == ZodiacNorm.Huber1958 ? 20.0 / 60 : 0.1;

    public static string NormName(ZodiacNorm norm) => norm == ZodiacNorm.Huber1958
        ? "Huber 1958 (4°28′ at −100; Gray & Steele)"
        : "Britton 2010 (3.20° − 1.3828° per century from year 0)";

    /// <summary>λ(Babylonian) − λ(tropical) in degrees at <paramref name="ut"/> (days from J2000).</summary>
    public static double OffsetDeg(double ut, ZodiacNorm norm = ZodiacNorm.Britton2010)
    {
        double year = 2000 + ut / 365.25; // astronomical year; a day of ΔT is nothing here
        return Constant(norm) - RatePerCentury * year / 100;
    }

    /// <summary>The Babylonian zodiac place of a tropical longitude of date (degrees) at <paramref name="ut"/>.</summary>
    public static ZodiacPlace Place(double tropicalLonDeg, double ut, ZodiacNorm norm = ZodiacNorm.Britton2010)
    {
        double l = tropicalLonDeg + OffsetDeg(ut, norm);
        l -= 360 * Math.Floor(l / 360);
        int sign = Math.Min(11, (int)Math.Floor(l / 30));
        return new ZodiacPlace(sign, l - 30 * sign);
    }
}
