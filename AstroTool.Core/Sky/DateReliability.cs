using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>How far the app's positions can be trusted at a date.</summary>
public enum DateReliabilityLevel
{
    /// <summary>Inside the fitted span and ΔT well known: nothing to say.</summary>
    Ok,
    /// <summary>Inside the fitted span, but ΔT is uncertain enough to matter (see <see cref="DateReliability.CautionSigmaSeconds"/>).</summary>
    Caution,
    /// <summary>Outside the span the long-term corrections were fitted over: Moon and planets are visibly off.</summary>
    Outside,
}

/// <summary>What to tell the user about a date: a level, one short line, a sentence, and the detail behind it.</summary>
/// <param name="Level">Ok, Caution or Outside.</param>
/// <param name="Badge">A few words for a tight spot (the time bar): "ΔT ± 2.3 h", "outside checked range". Empty when Ok.</param>
/// <param name="Message">One plain sentence. Empty when Ok.</param>
/// <param name="Details">The explanation, one paragraph per entry (also filled when Ok).</param>
/// <param name="DeltaTSigmaSeconds">1σ uncertainty of ΔT (<see cref="DeltaT.CautiousSigmaSeconds(double)"/>).</param>
/// <param name="RotationDeg">How far the Earth turns in that time (15.04° per hour).</param>
/// <param name="MoonDeg">How far the Moon moves among the stars in that time (0.549° per hour).</param>
public sealed record DateReliabilityInfo(
    DateReliabilityLevel Level, string Badge, string Message, IReadOnlyList<string> Details,
    double DeltaTSigmaSeconds, double RotationDeg, double MoonDeg);

/// <summary>
/// One place for "can this date be trusted?": the span the engine's corrections to JPL DE441 were fitted over
/// (Vendor/AstronomyEngine/README.md) and the uncertainty of ΔT at the date. Years are astronomical (0 = 1 BCE).
/// </summary>
public static class DateReliability
{
    /// <summary>
    /// First and last astronomical year of the fitted span: 9999 BCE to 9999 CE (<c>LongTermFit.MinT/MaxT</c>), which is
    /// all of DE441 that JPL Horizons serves (9999 BCE Mar 21 to 9999 CE Dec 30) and all the app's date fields accept.
    /// The fit itself starts on 7 April 9999 BCE and ends on 18 December 9999 CE; in the weeks beyond, the corrections
    /// are held at their edge values.
    /// </summary>
    public const int FirstYear = -9998, LastYear = 9999;

    /// <summary>
    /// ΔT uncertainty above which a date gets a caution: 15 minutes. In that time the Moon moves 0.14°, a quarter of
    /// its own width (enough to change an occultation or the look of a close conjunction), and the Earth turns 3.8°
    /// (enough to move an eclipse across the horizon). Below it the effect is smaller than what naked-eye records
    /// resolve. With SMH 2016/2020 and Huber's extrapolation the caution starts about 1130 BCE and 2650 CE.
    /// </summary>
    public const double CautionSigmaSeconds = 900;

    /// <summary>Sidereal rotation of the Earth, degrees per hour of time.</summary>
    public const double RotationDegPerHour = 15.041;

    /// <summary>Mean motion of the Moon among the stars, degrees per hour (13.176° a day).</summary>
    public const double MoonDegPerHour = 0.549;

    /// <summary>
    /// A caveat about Pluto for dates before 1 CE, or null for none. Null since 2026-12-10: Pluto is read from a
    /// Chebyshev fit to DE441 over 9999 BCE - 9999 CE (Vendor/AstronomyEngine/PlutoFit.cs), within 0.01'.
    /// </summary>
    public static readonly string? PlutoCaveat = null;

    // Worst cases on the check set, arcminutes (Vendor/AstronomyEngine/README.md, table of 2026-12-10):
    // { first astronomical year of the era, Moon, Jupiter and Saturn }.
    private static readonly double[,] Accuracy =
    {
        { -9998, 2.4, 4.8 }, { -9500, 2.6, 3.0 }, { -7000, 1.2, 2.1 }, { -5000, 0.6, 1.4 }, { -3000, 0.2, 1.3 }, { -1000, 0.1, 0.7 },
        { 1000, 0.06, 0.3 }, { 3000, 0.1, 0.6 }, { 5500, 0.2, 1.1 }, { 8000, 0.4, 1.5 },
    };

    public static bool InFittedSpan(int astronomicalYear) => astronomicalYear >= FirstYear && astronomicalYear <= LastYear;

    /// <summary>For an instant: the year is the calendar year shown to the user, ΔT's uncertainty that of the instant.</summary>
    public static DateReliabilityInfo Describe(SkyTime t) => Describe(t, DeltaT.Current);

    public static DateReliabilityInfo Describe(SkyTime t, DeltaTModel model)
    {
        if (double.IsNaN(t.Ut)) return Describe(2000, model);
        return Build(AstroCalendar.FromUtDays(t.Ut).Year, DeltaT.CautiousSigmaSeconds(model, t.Ut), model);
    }

    /// <summary>For an astronomical year (0 = 1 BCE), taken at mid-year.</summary>
    public static DateReliabilityInfo Describe(int astronomicalYear) => Describe(astronomicalYear, DeltaT.Current);

    public static DateReliabilityInfo Describe(int astronomicalYear, DeltaTModel model)
    {
        double ut = (astronomicalYear + 0.5 - 2000.0) * 365.25;
        return Build(astronomicalYear, DeltaT.CautiousSigmaSeconds(model, ut), model);
    }

    private static DateReliabilityInfo Build(int year, double sigma, DeltaTModel model)
    {
        double hours = sigma / 3600, rotation = hours * RotationDegPerHour, moon = hours * MoonDegPerHour;
        bool inside = InFittedSpan(year);
        var level = !inside ? DateReliabilityLevel.Outside
            : sigma > CautionSigmaSeconds ? DateReliabilityLevel.Caution : DateReliabilityLevel.Ok;
        string when = AstroCalendar.YearText(year), span = SpanText, dt = Span(sigma);

        string badge = level switch
        {
            DateReliabilityLevel.Outside => "outside checked range",
            DateReliabilityLevel.Caution => $"ΔT ± {dt}",
            _ => "",
        };
        string message = level switch
        {
            DateReliabilityLevel.Outside => year < FirstYear
                ? $"{when} is before {AstroCalendar.YearText(FirstYear)}: outside the checked range. Moon and planets drift from there back, by an amount not measured."
                : $"{when} CE is after {AstroCalendar.YearText(LastYear)} CE: outside the checked range. Moon and planets drift from here on, by an amount not measured.",
            DateReliabilityLevel.Caution =>
                $"The Earth's clock error (ΔT) is known only to ± {dt} in {when}. Eclipse and Moon-phase times, and the Moon's place at a given hour, are uncertain by that much.",
            _ => "",
        };

        var details = new List<string>();
        if (year < FirstYear)
        {
            details.Add($"Positions are corrected to JPL's DE441 ephemeris for {span}, which is as far back as JPL's Horizons service gives it. " +
                "Before that the corrections are held at their last values and the error has not been measured; expect it to grow with " +
                "the distance from 9999 BCE, the Moon and the giant planets first (held the same way before an earlier fit's start at " +
                "9501 BCE, the Moon was 1° off within 500 years, Jupiter 3.6°, Saturn 8°).");
            details.Add("Stars, precession and the obliquity (so solstice and standstill declinations) do not depend on this fit.");
        }
        else if (year > LastYear)
        {
            details.Add($"Positions are corrected to JPL's DE441 ephemeris for {span}. After that the corrections are held at their last " +
                "values and the error has not been measured; expect it to grow with the distance from 9999 CE, the Moon and the giant planets first.");
        }
        else
        {
            int i = 0;
            while (i < Accuracy.GetLength(0) - 1 && year >= Accuracy[i + 1, 0]) i++;
            details.Add($"Positions in {when}, worst case against JPL's DE441 ephemeris: Sun 0.15′, Moon {Num(Accuracy[i, 1])}′, " +
                $"Jupiter and Saturn {Num(Accuracy[i, 2])}′ (fitted for {span}). These are for a given instant of uniform time.");
        }

        if (sigma >= 1)
        {
            string source = year < DeltaT.ObservedFromYear || year > DeltaT.ObservedToYear
                ? $"{DeltaT.ShortName(model)}, or Huber's extrapolation error (as in Espenak & Meeus 2006) if larger; observations cover 720 BCE to 2019"
                : DeltaT.ShortName(model);
            details.Add($"ΔT, the difference between uniform time and the Earth's rotation, is uncertain by ± {dt} (1σ; {source}).");
            if (hours >= 12)
            {
                details.Add("That is half a day or more: the time of day of an eclipse, Moon phase or conjunction is not known, " +
                    $"and at a given clock time the Moon's place is uncertain by ± {Deg(moon)}.");
            }
            else
            {
                details.Add($"Events set by the Moon's and planets' motion (eclipses, Moon phases, conjunctions, occultations) fall at a clock time " +
                    $"uncertain by ± {dt}. The Earth turns 15° an hour, so at such an event the sky is turned by ± {Deg(rotation)}: " +
                    "whether it was above the horizon here, and where on Earth an eclipse was seen, shift by that much.");
                details.Add($"At a given clock time the Moon's place is uncertain by ± {Deg(moon)}" +
                    (moon >= 0.25 ? $" ({Num(moon / 0.52)} Moon widths)" : "") + $", the Sun's by ± {Deg(hours * 0.0411)}.");
            }
            details.Add("Not affected: sunrise, sunset and star risings on the local clock, rising and setting directions of the Sun " +
                "and stars, declinations (solstices, lunar extremes and standstills), and the stars' positions.");
        }
        if (PlutoCaveat != null && year < 1) details.Add(PlutoCaveat);

        return new DateReliabilityInfo(level, badge, message, details, sigma, rotation, moon);
    }

    /// <summary>"9999 BCE – 9999 CE".</summary>
    public static string SpanText => $"{AstroCalendar.YearText(FirstYear)} – {AstroCalendar.YearText(LastYear)} CE";

    /// <summary>"40 s", "25 min", "2.3 h", "1.2 days".</summary>
    public static string Span(double seconds)
    {
        if (double.IsNaN(seconds)) return "?";
        double a = Math.Abs(seconds);
        return a < 1 ? a.ToString("0.0#", Inv) + " s"
            : a < 90 ? a.ToString("F0", Inv) + " s"
            : a < 5400 ? (a / 60).ToString("F0", Inv) + " min"
            : a < 86400 ? (a / 3600).ToString("0.#", Inv) + " h"
            : (a / 86400).ToString("0.#", Inv) + " days";
    }

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string Num(double v) => v.ToString(v < 0.1 ? "0.##" : "0.#", Inv);

    /// <summary>"0.04°", "0.6°", "35°".</summary>
    private static string Deg(double v) => v.ToString(v < 0.1 ? "0.00" : v < 10 ? "0.0" : "F0", Inv) + "°";
}
