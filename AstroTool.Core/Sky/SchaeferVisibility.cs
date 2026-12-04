namespace AstroTool.Core.Sky;

/// <summary>
/// What the user can set for the physical (Schaefer) visibility model. Defaults follow the defaults of the Swiss
/// Ephemeris heliacal module (swehel.c, D. Koch and V. Reijs), which implements the same model: 40 % relative humidity,
/// 15 °C at sea level (falling 6.5 °C per km), a 36-year-old binocular observer of Snellen ratio 1.
/// </summary>
public sealed record VisibilityConditions
{
    /// <summary>Total V-band extinction at the zenith (magnitudes per air mass). Null derives it from the atmosphere.</summary>
    public double? ExtinctionV { get; init; }
    /// <summary>Air temperature at the site (°C). Null: 15 °C − 6.5 °C/km × site height.</summary>
    public double? TemperatureC { get; init; }
    public double RelativeHumidityPct { get; init; } = 40;
    public double ObserverAgeYears { get; init; } = 36;
    /// <summary>Snellen ratio (1 = 20/20 vision, 2 = 20/10). The point-source threshold scales as 1/SN².</summary>
    public double Snellen { get; init; } = 1.0;
    public bool Binocular { get; init; } = true;
    /// <summary>Measured skyline; the object counts only once it stands above it. Null = flat horizon at 0°.</summary>
    public HorizonProfile? Horizon { get; init; }

    public double TemperatureAt(double heightM) => TemperatureC ?? 15 - 0.0065 * heightM;
}

/// <summary>V-band zenith extinction split by cause (magnitudes per air mass).</summary>
public readonly record struct ExtinctionParts(double Rayleigh, double Aerosol, double Ozone, double Water)
{
    public double Total => Rayleigh + Aerosol + Ozone + Water;
    public ExtinctionParts Scaled(double f) => new(Rayleigh * f, Aerosol * f, Ozone * f, Water * f);
}

/// <summary>Sky surface brightness toward the object, by source (nanolamberts).</summary>
public readonly record struct SkyBrightness(double Night, double Sun, double Moon, double Total, bool SunIsTwilight);

/// <summary>Outcome of the eye-threshold test for one object at one moment.</summary>
public readonly record struct ThresholdResult(double LimitingMagAtEye, double ObjectMagAtEye, bool Scotopic)
{
    /// <summary>Positive: seen (by this many magnitudes); negative: lost in the sky.</summary>
    public double Margin => LimitingMagAtEye - ObjectMagAtEye;
}

/// <summary>
/// Schaefer's physical model of naked-eye visibility: atmospheric extinction, sky brightness (night sky, twilight,
/// daylight, moonlight) and the eye's detection threshold against that sky. Sources:
/// <list type="bullet">
/// <item>B. E. Schaefer 1993, "Astronomy and the limits of vision", Vistas in Astronomy 36, 311 (threshold, corrections
///   for age/pupil, acuity, colour, binocular vision).</item>
/// <item>B. E. Schaefer 1990, "Telescopic limiting magnitudes", PASP 102, 212 (Hecht-type threshold, two branches).</item>
/// <item>K. Krisciunas and B. E. Schaefer 1991, "A model of the brightness of moonlight", PASP 103, 1033 (scattering
///   function, moon magnitude vs phase angle).</item>
/// <item>B. E. Schaefer 1998, "To the visual limits", Sky and Telescope 95(5), 57 (program VISLIMIT) and Schaefer 2000,
///   Archaeoastronomy XV, 128–129 (extinction from humidity/temperature/height/latitude/season; twilight and daylight sky).</item>
/// </list>
/// Constants were cross-checked against the open implementation in the Swiss Ephemeris (swehel.c, Koch and Reijs),
/// which follows the same papers; this is an independent implementation, V band only (as swehel.c), with the
/// scotopic/photopic choice made by the more sensitive of the two threshold branches (equivalent to switching at their
/// crossing, ≈1650 nL).
/// </summary>
public static class SchaeferVisibility
{
    // Schaefer's brightness unit (erg s⁻¹ cm⁻² µm⁻¹ per sr-like unit used in VISLIMIT) to nanolamberts (swehel.c nL2erg).
    private const double NlToErg = 1.02e-15;
    private const double ErgToNl = 1 / NlToErg;
    private const double SunMagV = -26.74;   // V magnitude of the Sun
    private const double M0V = -11.05;       // VISLIMIT zero point for the V band
    private const double NightSkyV = 1e-13;  // dark-sky zenith brightness, V (Schaefer units), solar-cycle mean
    private const double BackgroundColour = 0.7; // B−V of the sky background (swehel.c, after Sugerman)

    // Scale heights (m) as in swehel.c for Schaefer's model; ozone sits in a thin layer at 20 km.
    private const double ScaleRayleigh = 8515, ScaleAerosol = 3745, ScaleWater = 3000, OzoneLayer = 20000;
    private const double EarthRadiusM = 6378136.6;

    /// <summary>
    /// V-band zenith extinction from site and weather (Schaefer 1998/2000): Rayleigh scattering falls with height;
    /// aerosols grow with humidity and vary with season (sign of latitude × sin of the Sun's RA); ozone with latitude and
    /// season; water vapour with humidity and temperature.
    /// </summary>
    public static ExtinctionParts Extinction(double heightM, double latitudeDeg, double sunRaDeg, double temperatureC,
        double relativeHumidityPct)
    {
        double rh = Math.Clamp(relativeHumidityPct, 1, 99) / 100.0;
        double sinRa = Math.Sin(sunRaDeg * Math.PI / 180);
        double lt = latitudeDeg * Math.PI / 180;
        double sl = Math.Sign(latitudeDeg);
        double kR = 0.1066 * Math.Exp(-heightM / ScaleRayleigh);
        double kA = 0.1 * Math.Exp(-heightM / ScaleAerosol) * Math.Pow(1 - 0.32 / Math.Log(rh), 1.33) * (1 + 0.33 * sl * sinRa);
        double kO = 0.031 * (3.0 + 0.4 * (lt * Math.Cos(sunRaDeg * Math.PI / 180) - Math.Cos(3 * lt))) / 3.0;
        double kW = 0.031 * 0.94 * rh * Math.Exp(temperatureC / 15) * Math.Exp(-heightM / ScaleWater);
        return new ExtinctionParts(kR, kA, kO, kW);
    }

    /// <summary>
    /// Air mass through an exponential layer of scale height <paramref name="scaleM"/> (Schaefer's form: 1/(cos z + c·e^(−d·cos z))
    /// with c = 0.01·√(H/km), d = 30/√(H/km); finite at the horizon).
    /// </summary>
    public static double AirMassExponential(double zenithDeg, double scaleM)
    {
        double cz = Math.Cos(Math.Min(zenithDeg, 90) * Math.PI / 180);
        double s = Math.Sqrt(scaleM / 1000);
        return 1 / (cz + 0.01 * s * Math.Exp(-30 / s * cz));
    }

    /// <summary>Air mass through a thin layer at height <paramref name="layerM"/> (ozone).</summary>
    public static double AirMassLayer(double zenithDeg, double layerM)
    {
        double a = Math.Sin(Math.Min(zenithDeg, 90) * Math.PI / 180) / (1 + layerM / EarthRadiusM);
        return 1 / Math.Sqrt(1 - a * a);
    }

    /// <summary>Total extinction (magnitudes, V) toward apparent altitude <paramref name="apparentAltDeg"/>.</summary>
    public static double ExtinctionMag(ExtinctionParts k, double apparentAltDeg)
    {
        double z = 90 - Math.Max(apparentAltDeg, 0);
        return k.Rayleigh * AirMassExponential(z, ScaleRayleigh) + k.Aerosol * AirMassExponential(z, ScaleAerosol)
             + k.Ozone * AirMassLayer(z, OzoneLayer) + k.Water * AirMassExponential(z, ScaleWater);
    }

    /// <summary>
    /// Krisciunas and Schaefer (1991) scattering function f(ρ) for a source ρ degrees away: Rayleigh (1.06 + cos²ρ),
    /// Mie aureole 10^(6.15 − ρ/40) and the near-source term 6.2×10⁷/ρ².
    /// </summary>
    private static double Scatter(double rhoDeg)
    {
        rhoDeg = Math.Max(rhoDeg, 0.5);
        double c = Math.Cos(rhoDeg * Math.PI / 180);
        return 6.2e7 / (rhoDeg * rhoDeg) + Math.Pow(10, 6.15 - rhoDeg / 40) + Math.Pow(10, 5.36) * (1.06 + c * c);
    }

    /// <summary>
    /// Sky brightness (nL, V band) toward an object. Angles in degrees; altitudes apparent except the Sun's, which is
    /// the true (geometric) altitude as in Schaefer's twilight formula. <paramref name="moonAltDeg"/> null = no Moon.
    /// </summary>
    public static SkyBrightness Sky(ExtinctionParts k, double objAltDeg, double sunAltDeg, double sunSepDeg,
        double? moonAltDeg = null, double moonSepDeg = 90, double moonPhaseAngleDeg = 180)
    {
        double dm = ExtinctionMag(k, objAltDeg);
        double through = 1 - Math.Pow(10, -0.4 * dm); // fraction of light scattered along the line of sight
        double zObj = 90 - Math.Max(objAltDeg, 0);

        // Dark night sky (airglow + zodiacal + starlight, Schaefer's solar-cycle mean), van Rhijn-type brightening
        // toward the horizon, dimmed by extinction. Object altitude floored at 10° as in swehel.c.
        double zN = Math.Min(zObj, 80) * Math.PI / 180;
        double night = NightSkyV * (0.4 + 0.6 / Math.Sqrt(1 - 0.96 * Math.Sin(zN) * Math.Sin(zN)))
                       * Math.Pow(10, -0.4 * dm) * ErgToNl;

        // Twilight (Schaefer 1993/1998): falls one magnitude per degree of solar depression, brighter near the Sun.
        double rs = Math.Max(sunSepDeg, 1);
        double twilight = Math.Pow(10, -0.4 * (SunMagV - M0V + 32.5 - sunAltDeg - zObj / (360 * k.Total)))
                          * (100 / rs) * through * ErgToNl;

        // Daylight: sunlight scattered into the line of sight (Krisciunas–Schaefer scattering function).
        double dmSun = ExtinctionMag(k, sunAltDeg);
        double c4 = Math.Pow(10, -0.4 * dmSun);
        double day = Math.Pow(10, -0.4 * (SunMagV - M0V + 43.27)) * through
                     * (Scatter(sunSepDeg) * c4 + 440000 * (1 - c4)) * ErgToNl;

        // Sun below −3°: twilight only; above +4°: daylight only; between, the smaller (swehel.c's rule).
        double sun = sunAltDeg < -3 ? twilight : sunAltDeg > 4 ? day : Math.Min(day, twilight);

        double moon = 0;
        if (moonAltDeg is { } ma && ma > 0)
        {
            double phase = Math.Abs(moonPhaseAngleDeg);
            double mm = -12.73 + 0.026 * phase + 4e-9 * Math.Pow(phase, 4); // K&S 1991 eq. 9
            double c3 = Math.Pow(10, -0.4 * ExtinctionMag(k, ma));
            moon = Math.Pow(10, -0.4 * (mm - M0V + 43.27)) * through
                   * (Scatter(moonSepDeg) * c3 + 440000 * (1 - c3)) * ErgToNl;
        }
        return new SkyBrightness(night, sun, moon, night + sun + moon, sun == twilight);
    }

    /// <summary>Surface brightness in V mag/arcsec² for a brightness in nanolamberts (Garstang 1989 conversion).</summary>
    public static double NlToMagPerArcsec2(double nl) => (20.7233 - Math.Log(Math.Max(nl, 1e-6) / 34.08)) / 0.92104;

    /// <summary>
    /// Eye pupil diameter (mm) against a background of <paramref name="backgroundNl"/>, shrinking with age (the form used
    /// in swehel.c for Schaefer 1993).
    /// </summary>
    public static double PupilDiameterMm(double ageYears, double backgroundNl) =>
        10 * (0.534 - 0.00211 * ageYears - (0.236 - 0.00127 * ageYears)
              * Math.Tanh(0.4 * Math.Log10(Math.Max(backgroundNl, 1e-6)) - 2.2));

    /// <summary>
    /// Naked-eye detection of a point source of V magnitude <paramref name="vMag"/> (outside the atmosphere) behind
    /// <paramref name="extinctionMag"/> of extinction, against a sky of <paramref name="skyNl"/>. Threshold
    /// I = C1·(1 + √(C2·B))² foot-candles (Hecht 1947 fitted by Schaefer 1990), with Schaefer's (1993) corrections:
    /// pupil/age Fp = (D₂₃/D_age)², acuity 1/SN², binocular 1 vs 1.41 monocular, scotopic colour 10^(−0.4(1 − (B−V)/2)) for
    /// object and background, and a scotopic extinction 1.2 × V. Magnitude of an illuminance I (ft-cd): −16.57 − 2.5 log I.
    /// </summary>
    public static ThresholdResult Threshold(double vMag, double bMinusV, double extinctionMag, double skyNl,
        VisibilityConditions eye)
    {
        double fb = eye.Binocular ? 1 : 1.41;
        double fp = Math.Max(1, Math.Pow(PupilDiameterMm(23, skyNl) / PupilDiameterMm(eye.ObserverAgeYears, skyNl), 2));
        double fr = 1 / Math.Pow(Math.Max(eye.Snellen, 0.05), 2);

        ThresholdResult Branch(bool scot)
        {
            double c1 = scot ? Math.Pow(10, -9.8) : Math.Pow(10, -8.35);
            double c2 = scot ? Math.Pow(10, -1.9) : Math.Pow(10, -5.9);
            double fcObj = scot ? Math.Pow(10, -0.4 * (1 - bMinusV / 2)) : 1;
            double fcBack = scot ? Math.Pow(10, -0.4 * (1 - BackgroundColour / 2)) : 1;
            double b = skyNl * fb * fp * fcBack;
            double th = c1 * Math.Pow(1 + Math.Sqrt(c2 * b), 2) * fb * fp * fr * fcObj;
            double limit = -16.57 - 2.5 * Math.Log10(th);
            return new ThresholdResult(limit, vMag + extinctionMag * (scot ? 1.2 : 1.0), scot);
        }
        var s = Branch(true);
        var p = Branch(false);
        return s.Margin >= p.Margin ? s : p;
    }
}
