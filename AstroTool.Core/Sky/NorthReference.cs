using System.Globalization;
using System.Text.Json.Serialization;

namespace AstroTool.Core.Sky;

/// <summary>
/// The north a typed azimuth was read against and how it was turned into a true azimuth, kept with the sightline
/// (feature-gaps 2026-12 item 8). Romain 2025 ("True North and Direction-Finding for Archaeoastronomy", J. Astronomy in
/// Culture) traces published misorientations to exactly this step: Woolley's Ur plans 2.5–3° off, a Cahokia atlas
/// turned by a wrong declination, grid convergence misapplied to UTM bearings. The British Archaeological Jobs Resource
/// guide (2024) asks every plan to say true, magnetic or grid north, with the date for magnetic.
/// </summary>
public sealed record NorthReference
{
    /// <summary>One of <see cref="NorthTypes"/>' ids.</summary>
    public string Type { get; init; } = NorthTypes.True;
    /// <summary>The azimuth as read or typed, against that north, degrees.</summary>
    public double OriginalAzimuthDeg { get; init; }
    /// <summary>Degrees added to the original to get the true azimuth: the magnetic declination (east positive) or the
    /// grid convergence (bearing of grid north east of true north).</summary>
    public double CorrectionDeg { get; init; }
    /// <summary>The correction's own ±, degrees (combined with the reading's ± in quadrature).</summary>
    public double CorrectionErrDeg { get; init; }
    /// <summary>Where the correction came from: "IGRF-14 at the site for 1923-05-01", "declination as stated for the survey, typed in",
    /// "Transverse Mercator convergence, UTM zone 30N (WGS84)".</summary>
    public string Model { get; init; } = "";
    /// <summary>The date of a magnetic reading (ISO yyyy-mm-dd, Gregorian).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? ReadingDate { get; init; }
}

/// <summary>A conversion to true north, or why it was refused.</summary>
public sealed record NorthConversion(NorthReference? Reference, double TrueAzimuthDeg, string? Warning, string? Error)
{
    public bool Ok => Error == null;
}

/// <summary>North types, labels and the conversion to true azimuth.</summary>
public static class NorthTypes
{
    public const string True = "true", Magnetic = "magnetic", Utm = "utm", Osgb = "osgb", IrishGrid = "irish-grid", Itm = "itm";

    /// <summary>In the order a picker shows them.</summary>
    public static readonly IReadOnlyList<string> All = new[] { True, Magnetic, Utm, Osgb, IrishGrid, Itm };

    public static string Label(string? type) => type switch
    {
        True or null or "" => "True north",
        Magnetic => "Magnetic north",
        Utm => "UTM grid north",
        Osgb => "British National Grid north",
        IrishGrid => "Irish Grid north",
        Itm => "Irish Transverse Mercator north",
        _ => "Other north (" + type + ")",
    };

    public static bool IsGrid(string? type) => type is Utm or Osgb or IrishGrid or Itm;

    /// <summary>
    /// ± of an IGRF declination, degrees. From 1945 the IGRF is definitive (DGRF) and its declination is "generally
    /// within 30 minutes" of what a compass shows (NOAA's magnetic field calculators help page, as surveyed in
    /// docs/research/app-survey-2026-12/archaeo-tools.md): the model leaves out the crust's own field and daily
    /// variation, which is where most of that comes from. Before 1945 the models are the IGRF's non-definitive early ones,
    /// built on sparse data: 1.0° is a working figure, not a published one (DECISIONS 2026-12-18).
    /// </summary>
    public static double IgrfErrDeg(double year) => year >= IgrfModel.FirstDefinitiveYear ? 0.5 : 1.0;

    /// <summary>NOAA's blackout and caution zones for a compass: horizontal intensity below 2000 nT (unreliable) and
    /// 2000–6000 nT (degraded) (NOAA WMM, as in archaeo-tools.md).</summary>
    public const double BlackoutNt = 2000, CautionNt = 6000;

    /// <summary>The reading's ± grown by the conversion's (independent errors, added in quadrature).</summary>
    public static double CombinedErr(double readingErrDeg, NorthReference? n) =>
        n is null ? Math.Abs(readingErrDeg) : Math.Sqrt(readingErrDeg * readingErrDeg + n.CorrectionErrDeg * n.CorrectionErrDeg);

    /// <summary>Decimal year of a Gregorian date at noon.</summary>
    public static double DecimalYear(DateTime date)
    {
        int days = DateTime.IsLeapYear(date.Year) ? 366 : 365;
        return date.Year + (date.DayOfYear - 0.5) / days;
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Turn an azimuth read against <paramref name="type"/> north into a true azimuth at the site.
    /// Magnetic: with <paramref name="statedDeclinationDeg"/> (east positive, e.g. from the plan) when given, otherwise
    /// IGRF at the site for <paramref name="readingDate"/>; refused outside the model's years (1900–2030 for IGRF-14),
    /// in NOAA's blackout zone, or when the build carries no IGRF coefficients. Grid: the Transverse Mercator
    /// convergence at the site (UTM zone from the position unless <paramref name="utmZone"/> is given).
    /// </summary>
    public static NorthConversion Convert(string type, double azimuthDeg, GeoLocation where, DateTime? readingDate = null,
        double? statedDeclinationDeg = null, double statedDeclinationErrDeg = 0.5, int? utmZone = null, IgrfModel? igrf = null)
    {
        if (!double.IsFinite(azimuthDeg)) return Fail("the azimuth is not a number");
        string? date = readingDate?.ToString("yyyy-MM-dd", Inv);
        switch (type)
        {
            case True or null or "":
                return new NorthConversion(null, Norm(azimuthDeg), null, null);

            case Magnetic when statedDeclinationDeg is { } d:
                if (!double.IsFinite(d) || Math.Abs(d) > 180) return Fail("the declination is out of range");
                return Done(new NorthReference
                {
                    Type = Magnetic, OriginalAzimuthDeg = azimuthDeg, CorrectionDeg = d, CorrectionErrDeg = Math.Abs(statedDeclinationErrDeg),
                    Model = "declination as stated for the survey, typed in", ReadingDate = date,
                }, null);

            case Magnetic:
            {
                if (readingDate is not { } rd) return Fail("give the date of the magnetic reading");
                var model = igrf ?? IgrfModel.Bundled;
                if (model == null)
                    return Fail("this build has no IGRF coefficients (see scripts/fetch-igrf14.ps1); type the declination instead");
                double year = DecimalYear(rd);
                if (!model.Covers(year))
                    return Fail($"{model.Name} covers {model.FirstYear:0} to {model.LastYear:0}; {rd.Year} is outside it. Type the declination stated for the survey instead");
                var f = model.Field(where.LatitudeDeg, where.LongitudeDeg, where.HeightM, year);
                if (f is not { } field) return Fail("no magnetic field for this place");
                if (field.HorizontalNt < BlackoutNt)
                    return Fail($"the horizontal field here is only {field.HorizontalNt:0} nT (under NOAA's {BlackoutNt:0} nT blackout limit): a compass is not usable");
                string? warn = field.HorizontalNt < CautionNt
                    ? $"Weak horizontal field ({field.HorizontalNt:0} nT, NOAA's caution zone under {CautionNt:0} nT): compass readings are degraded here."
                    : null;
                if (year < IgrfModel.FirstDefinitiveYear)
                    warn = (warn == null ? "" : warn + " ") + $"Before {IgrfModel.FirstDefinitiveYear:0} the IGRF is not definitive: ±{IgrfErrDeg(year):0.0}° is a working figure.";
                return Done(new NorthReference
                {
                    Type = Magnetic, OriginalAzimuthDeg = azimuthDeg, CorrectionDeg = field.DeclinationDeg, CorrectionErrDeg = IgrfErrDeg(year),
                    Model = $"{model.Name} at the site for {date}", ReadingDate = date,
                }, warn);
            }

            case Utm or Osgb or IrishGrid or Itm:
            {
                TmGrid grid;
                if (type == Utm)
                {
                    int zone = utmZone ?? TransverseMercator.UtmZone(where.LatitudeDeg, where.LongitudeDeg);
                    if (zone < 1 || zone > 60) return Fail("UTM zones run from 1 to 60");
                    grid = TransverseMercator.Utm(zone, where.LatitudeDeg < 0);
                }
                else grid = type == Osgb ? TransverseMercator.NationalGrid : type == IrishGrid ? TransverseMercator.IrishGrid : TransverseMercator.IrishTm;
                var p = TransverseMercator.Forward(grid, where.LatitudeDeg, where.LongitudeDeg);
                if (p is not { } pt) return Fail($"the site is too far from {grid.Name}'s central meridian");
                double dLon = Math.Abs(((where.LongitudeDeg - grid.Lon0Deg) % 360 + 540) % 360 - 180);
                string? warn = type == Utm
                    ? (dLon > 4 ? $"The site is {dLon:0.0}° from the zone's central meridian: is this the zone the plan uses?" : null)
                    : OutsideNationalGrid(type, where);
                return Done(new NorthReference
                {
                    Type = type, OriginalAzimuthDeg = azimuthDeg, CorrectionDeg = pt.ConvergenceDeg, CorrectionErrDeg = 0,
                    Model = $"Transverse Mercator grid convergence, {grid.Name}",
                }, warn);
            }

            default:
                return Fail($"unknown north type \"{type}\"");
        }

        static NorthConversion Fail(string why) => new(null, double.NaN, null, why);
        static NorthConversion Done(NorthReference n, string? warn) => new(n, Norm(n.OriginalAzimuthDeg + n.CorrectionDeg), warn, null);
    }

    // Roughly where the grids are used (Great Britain with its islands; the island of Ireland), with a margin: a
    // warning, not a refusal.
    private static string? OutsideNationalGrid(string type, GeoLocation w)
    {
        // The OS grid's box takes in most of Ireland, where it is not used: carve the island out (west of 5.85° W
        // below 55.45° N keeps the Mull of Kintyre, Galloway and Islay in Great Britain; QA 2026-12-18).
        bool ireland = w.LatitudeDeg is >= 51.2 and <= 55.45 && w.LongitudeDeg is >= -10.7 and <= -5.85;
        bool inside = type == Osgb
            ? w.LatitudeDeg is >= 49.5 and <= 61.5 && w.LongitudeDeg is >= -9.5 and <= 2.5 && !ireland
            : w.LatitudeDeg is >= 51 and <= 56 && w.LongitudeDeg is >= -11 and <= -5;
        return inside ? null : $"The site is outside the area {Label(type)} is used for: check the plan's grid.";
    }

    private static double Norm(double x) => ((x % 360) + 360) % 360;

    /// <summary>"magnetic, 1923-05-01: 245.0° + declination −13.2° (IGRF-14 …, ±1.0°)".</summary>
    public static string Describe(NorthReference n)
    {
        string what = n.Type == Magnetic ? "declination" : IsGrid(n.Type) ? "grid convergence" : "correction";
        return $"{Label(n.Type).ToLowerInvariant()}{(n.ReadingDate is { } d ? ", read " + d : "")}: {n.OriginalAzimuthDeg.ToString("F2", Inv)}° "
               + $"{(n.CorrectionDeg < 0 ? "−" : "+")} {what} {Math.Abs(n.CorrectionDeg).ToString("F3", Inv)}° ({n.Model}"
               + (n.CorrectionErrDeg > 0 ? $", ±{n.CorrectionErrDeg.ToString("0.0##", Inv)}°" : "") + ")";
    }
}
