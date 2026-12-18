using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>A solar-system body for the renderer. <see cref="V"/> is its topocentric apparent J2000 unit vector.</summary>
public sealed record SceneBody(string Id, string Name, string Kind, double[] V, double Mag, double DiamDeg,
    double Illum, string Color, string? Parent);

/// <summary>A polyline. Horizon paths are flattened (azimuth, airless altitude) pairs in degrees;
/// sky tracks are flattened (RA, Dec) J2000 pairs in degrees. Ticks label individual points.</summary>
public sealed record ScenePath(string Id, string Frame, double[] Pts, List<SceneTick> Ticks);

public sealed record SceneTick(int I, string Label);

/// <summary>
/// Everything that changes with time, for one render update. The renderer turns J2000 directions into the
/// horizon frame with <see cref="M0"/> (3x3 row-major, J2000 equatorial to north/east/zenith, airless) and
/// interpolates towards <see cref="M1"/> (the same at T + Dt1 simulated seconds) so the sky turns smoothly
/// between updates. Refraction is applied by the renderer (same formula as Astronomy Engine).
/// <see cref="EclipticPole"/> is the pole of the mean ecliptic of date as a J2000 unit vector (Vondrák et al. 2011
/// precession), so the renderer draws the ecliptic of date, not J2000's (about 0.5° apart in 2500 BCE).
/// </summary>
public sealed record SceneFrame(long T, double Rate, double[] M0, double[] M1, double Dt1,
    double Lat, double Lon, double SunAlt, List<SceneBody> Bodies, List<ScenePath> Paths, ScenePath? Track,
    List<ScenePath>? Archaeo = null, double[]? Horizon = null, double[]? EclipticPole = null, double[]? Extinction = null,
    string[]? Same = null, double[]? Precession = null, double EpochYear = 2000, bool TrueOfDate = false,
    List<SceneUserLine>? MyLines = null, double[]? HorizonErr = null, List<SceneSmear>? Smear = null);
// Smear: Layers › ΔT uncertainty, before 1000 CE: each body's places for ΔT − σ … + σ (DeltaTSpread), null when off or
// nothing moves visibly. Sent every update (a few dozen numbers).
// HorizonErr: the skyline's altitude ± at each whole degree of azimuth (HorizonProfile.SampledUncertainty, −1 = not
// stated), null when the profile states none; sent with the horizon, for the optional ± band.
// Precession: the matrix (row-major) from J2000 to the equator and equinox of date, for the RA/Dec grid of date;
// EpochYear: that date as a Julian epoch. TrueOfDate: the matrix includes nutation (true equator and equinox, the frame
// the stars are drawn in); false = mean equator and equinox (precession only), which is what older builds sent.
// MyLines: the user's own lines (Layers › My lines, SkyLines.Build), null when that layer is off.
// Same: names of the slow-changing parts (paths, track, archaeo, horizon, extinction, myLines) left out of this update because
// the renderer already has them from the previous one; it keeps its copies. Sending only what changed matters: on the
// owner's phone the interop call cost 30-40 ms per update when everything was sent every time.

/// <summary>
/// A body's ΔT-uncertainty arc for the renderer: <see cref="Pts"/> are J2000 unit vectors (x, y, z one after another)
/// from ΔT − σ to + σ, passing through the drawn disc (the middle one is its place); <see cref="DiamDeg"/> its disc.
/// </summary>
public sealed record SceneSmear(string Id, double[] Pts, double SigmaSeconds, double SpreadArcmin, double DiamDeg);

/// <summary>Static catalogue payload (sent once). Arrays are parallel; stars are brightest first.</summary>
public sealed record SceneCatalog(double Epoch, float[] Ra, float[] Dec, float[] Mag, float[] Bv, int[] Hip,
    List<object[]> Names, List<object[]> Deep);

/// <summary>
/// A run of the star catalogue for the sky view: stars <see cref="Start"/> … <see cref="Start"/> + <see cref="Count"/> − 1
/// of the brightest-first list, at <see cref="Epoch"/> (Julian years since J2000). <see cref="Stars"/> holds five
/// columns one after another, each <see cref="Count"/> long: RA, Dec (degrees), V, B−V as 32-bit floats, then HIP as
/// 32-bit integers. As a byte array it crosses to the web view without being written out and parsed as JSON numbers,
/// which cost more than building the catalogue did. <see cref="Names"/> are [index in the whole list, proper name];
/// <see cref="Deep"/> (as in <see cref="SceneCatalog"/>) is null when the view should keep the list it has.
/// <see cref="Last"/> marks the part that completes the catalogue.
/// </summary>
public sealed record SceneCatalogPart(double Epoch, int Start, int Count, bool Last, byte[] Stars,
    List<object[]> Names, List<object[]>? Deep)
{
    public const int BytesPerStar = 20;
}

public static class SkyScene
{
    public static readonly IReadOnlyDictionary<string, string> Colors = new Dictionary<string, string>
    {
        ["sun"] = "#fff3b0", ["moon"] = "#e8e6dc", ["mercury"] = "#c9b8a6", ["venus"] = "#fbf0c8",
        ["mars"] = "#ff7a45", ["jupiter"] = "#f2d3a2", ["saturn"] = "#f0db96", ["uranus"] = "#a8eef2",
        ["neptune"] = "#7e9bff", ["pluto"] = "#d4c3b0",
        ["io"] = "#f6e58d", ["europa"] = "#efe4d4", ["ganymede"] = "#cfc2b0", ["callisto"] = "#a39380",
    };

    public static SceneCatalog BuildCatalog(SkyTime when)
    {
        double years = Math.Round(when.YearsSinceJ2000, 1);
        var stars = SkyCatalog.Stars;
        int n = stars.Count;
        var ra = new float[n]; var dec = new float[n]; var mag = new float[n]; var bv = new float[n]; var hip = new int[n];
        var names = new List<object[]>();
        for (int i = 0; i < n; i++)
        {
            var s = stars[i];
            var (r, d) = s.PositionAt(years);
            ra[i] = (float)r; dec[i] = (float)d; mag[i] = (float)s.VMag; bv[i] = (float)(s.BV ?? 0.6); hip[i] = s.Hip;
            if (s.ProperName.Length > 0) names.Add(new object[] { i, s.ProperName });
        }
        return new SceneCatalog(years, ra, dec, mag, bv, hip, names, DeepList());
    }

    // [id, common name, ra, dec, mag, type, major arcmin, minor arcmin, position angle]
    private static List<object[]> DeepList() => SkyCatalog.DeepSkyObjects
        .Select(m => new object[] { m.Id, m.CommonName, Math.Round(m.RaDeg, 4), Math.Round(m.DecDeg, 4), m.Magnitude ?? 99, m.Type,
            m.MajorArcmin > 0 ? m.MajorArcmin : ParseSize(m.SizeArcmin), m.MinorArcmin, m.PositionAngle ?? -1 })
        .ToList();

    /// <summary>The epoch a catalogue for <paramref name="when"/> is built at: Julian years since J2000, to 0.1 yr.</summary>
    public static double CatalogEpoch(SkyTime when) => Math.Round(when.YearsSinceJ2000, 1);

    /// <summary>
    /// What the sky view needs before its first frame: the stars brighter than <see cref="SkyCatalog.BrightLimit"/>
    /// (a quarter of the catalogue, and all that the default settings draw) at <paramref name="epochYears"/>.
    /// The deep-sky list (<see cref="BuildCatalogDeep"/>) and the fainter stars (<see cref="BuildCatalogRest"/>) follow.
    /// </summary>
    public static SceneCatalogPart BuildCatalogHead(double epochYears)
    {
        var stars = SkyCatalog.BrightStars;
        return PackStars(stars, 0, stars.Count, epochYears, last: false, null);
    }

    /// <summary>The deep-sky list on its own (no stars). It does not change with the epoch, so the view needs it once.
    /// Safe to call off the UI thread.</summary>
    public static SceneCatalogPart BuildCatalogDeep(double epochYears) =>
        new(epochYears, SkyCatalog.BrightStars.Count, 0, false, Array.Empty<byte>(), new List<object[]>(), DeepList());

    /// <summary>The stars after those of <see cref="BuildCatalogHead"/>, at the same epoch. Safe to call off the UI thread.</summary>
    public static SceneCatalogPart BuildCatalogRest(double epochYears)
    {
        int start = SkyCatalog.BrightStars.Count;
        var stars = SkyCatalog.Stars;
        return PackStars(stars, start, stars.Count - start, epochYears, last: true, null);
    }

    private static SceneCatalogPart PackStars(IReadOnlyList<CatalogStar> stars, int start, int count, double years, bool last,
        List<object[]>? deep)
    {
        // The view reads these bytes through Float32Array/Int32Array views, which use the machine's byte order, as
        // this does: little-endian on every platform the app runs on.
        if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("Catalogue packing assumes little-endian.");
        var bytes = new byte[count * SceneCatalogPart.BytesPerStar];
        var f = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(bytes.AsSpan(0, count * 16));
        var hip = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, int>(bytes.AsSpan(count * 16));
        var names = new List<object[]>();
        for (int i = 0; i < count; i++)
        {
            var s = stars[start + i];
            var (r, d) = s.PositionAt(years);
            f[i] = (float)r; f[count + i] = (float)d; f[2 * count + i] = (float)s.VMag; f[3 * count + i] = (float)(s.BV ?? 0.6);
            hip[i] = s.Hip;
            if (s.ProperName.Length > 0) names.Add(new object[] { start + i, s.ProperName });
        }
        return new SceneCatalogPart(years, start, count, last, bytes, names, deep);
    }

    private static double ParseSize(string s)
    {
        var first = s.Split('x', 'X', '×')[0];
        return double.TryParse(first, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 5;
    }

    /// <summary>Row-major matrix taking J2000 equatorial vectors to (north, east, zenith), without refraction.</summary>
    public static double[] HorizonMatrix(SkyTime when, GeoLocation where)
    {
        var r = AE.Rotation_EQJ_HOR(when.Astro, where.ToObserver()).rot;
        // Astronomy Engine: out[i] = sum_j rot[j][i] * in[j], horizon axes (north, west, zenith). Flip west to east.
        return new[]
        {
            r[0, 0], r[1, 0], r[2, 0],
            -r[0, 1], -r[1, 1], -r[2, 1],
            r[0, 2], r[1, 2], r[2, 2],
        };
    }

    /// <summary>Pole of the mean ecliptic of date, J2000 equatorial unit vector (rounded to ~0.02″).</summary>
    public static double[] EclipticPole(SkyTime when) =>
        Precession.EclipticPole(Precession.JulianEpoch(when.Astro.tt)).Select(x => Math.Round(x, 7)).ToArray();

    /// <summary>The Julian epoch of <paramref name="when"/> (TT), to 0.01 year: the equinox "of date".</summary>
    public static double EpochYear(SkyTime when) => Math.Round(Sky.Precession.JulianEpoch(when.Astro.tt), 2);

    /// <summary>
    /// Matrix (row-major) from J2000 to the true equator and equinox of <see cref="EpochYear"/>: Vondrák et al. 2011
    /// precession times the engine's nutation (IAU 2000B truncated to its five largest terms, Astronomy Engine's
    /// <c>iau2000b</c>), i.e. the engine's own <c>Rotation_EQJ_EQD</c>, the same rotation the stars and planets are
    /// drawn with. Rounded to 1e-9 (0.0002″). Used at every date: the nutation's phase is extrapolated far from J2000
    /// (0.8″ at 3000 BCE, 1.5″ at 5000 BCE, 3.5″ at 9500 BCE in the pole; DECISIONS.md 2026-12-10, Opus round 10),
    /// still well under the 17″ that leaving it out would cost.
    /// </summary>
    public static double[] TrueOfDate(SkyTime when)
    {
        double tt = (EpochYear(when) - 2000) * 365.25;
        // The engine applies rot[i, j] as out[j] = Σ rot[i, j] in[i]: element (j, i) of the row-major matrix.
        var rot = AE.Rotation_EQJ_EQD(AstroTime.FromTerrestrialTime(tt)).rot;
        var m = new double[9];
        for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
                m[j * 3 + i] = Math.Round(rot[i, j], 9);
        return m;
    }

    /// <summary>
    /// How much fainter the atmosphere makes a star at apparent altitude 0°, 1°, … 90° than at the zenith (V magnitudes,
    /// rounded to 0.01). Schaefer's extinction for the site's height, latitude and season, at the model's default
    /// weather (40 % humidity, 15 °C at sea level falling 6.5 °C/km): the same model the heliacal tools use.
    /// One more entry follows the 91: the extinction at the zenith itself (V magnitudes per air mass, to 0.001),
    /// which the sky view's moonlight needs (how much of the Moon's light the air scatters).
    /// </summary>
    public static double[] ExtinctionByAltitude(SkyTime when, GeoLocation where)
    {
        var sun = AE.Equator(Body.Sun, when.Astro, where.ToObserver(), EquatorEpoch.OfDate, Aberration.Corrected);
        var cond = new VisibilityConditions();
        double h = where.HeightM;
        var k = SchaeferVisibility.Extinction(h, where.LatitudeDeg, sun.ra * 15, cond.TemperatureAt(h), cond.RelativeHumidityPct);
        double zenith = SchaeferVisibility.ExtinctionMag(k, 90);
        var table = new double[92];
        for (int a = 0; a <= 90; a++) table[a] = Math.Round(SchaeferVisibility.ExtinctionMag(k, a) - zenith, 2);
        table[91] = Math.Round(zenith, 3);
        return table;
    }

    public static double[] UnitVector(double raDeg, double decDeg)
    {
        double ra = raDeg * Math.PI / 180, dec = decDeg * Math.PI / 180;
        return new[] { Math.Cos(dec) * Math.Cos(ra), Math.Cos(dec) * Math.Sin(ra), Math.Sin(dec) };
    }

    public static List<SceneBody> Bodies(SkyTime utc, GeoLocation where)
    {
        var list = new List<SceneBody>();
        bool plutoReady = SkyEngine.PlutoReady(utc);
        foreach (var b in SkyEngine.Bodies)
        {
            if (b.Body == Body.Pluto && !plutoReady) continue;
            var p = SkyEngine.Place(b, utc, where);
            list.Add(ToScene(p));
        }
        foreach (var p in SkyEngine.PlaceGalileanMoons(utc, where))
            list.Add(ToScene(p));
        return list;
    }

    private static SceneBody ToScene(SkyPlacement p) => new(
        p.Id, p.Name, p.Kind switch
        {
            SkyObjectKind.Sun => "sun", SkyObjectKind.Moon => "moon", SkyObjectKind.PlanetMoon => "satellite",
            SkyObjectKind.DwarfPlanet => "dwarf", _ => "planet",
        },
        UnitVector(p.RaJ2000Hours * 15, p.DecJ2000Deg),
        Math.Round(p.Magnitude ?? 0, 2), p.AngularDiameterArcsec / 3600.0, Math.Round(p.IlluminatedFraction ?? 1, 4),
        Colors.GetValueOrDefault(p.Id, "#ffffff"), p.Parent);

    /// <summary>
    /// The renderer's ΔT-uncertainty arcs: each spread moved onto the body's place in this frame (its offsets from the
    /// nominal place, which change slowly, added to the current one), so the arc passes through the drawn disc even
    /// when the spreads were computed a few minutes of sky time earlier. Bodies not in <paramref name="bodies"/> are skipped.
    /// </summary>
    public static List<SceneSmear> Smears(IReadOnlyList<BodySpread> spreads, IReadOnlyList<SceneBody> bodies)
    {
        var list = new List<SceneSmear>(spreads.Count);
        foreach (var s in spreads)
        {
            var b = bodies.FirstOrDefault(x => x.Id == s.Id);
            if (b == null) continue;
            var pts = new double[s.Arc.Length];
            for (int k = 0; k < s.Samples; k++)
            {
                double x = b.V[0] + s.Arc[3 * k] - s.Nominal[0], y = b.V[1] + s.Arc[3 * k + 1] - s.Nominal[1], z = b.V[2] + s.Arc[3 * k + 2] - s.Nominal[2];
                double n = Math.Sqrt(x * x + y * y + z * z);
                pts[3 * k] = Math.Round(x / n, 8); pts[3 * k + 1] = Math.Round(y / n, 8); pts[3 * k + 2] = Math.Round(z / n, 8);
            }
            list.Add(new SceneSmear(s.Id, pts, Math.Round(s.SigmaSeconds), Math.Round(s.SpreadArcmin, 2), b.DiamDeg));
        }
        return list;
    }

    /// <summary>
    /// The Sun's and Moon's paths across the local sky for 24 h starting 12 h before <paramref name="when"/>,
    /// sampled every 10 minutes, with a tick at each whole hour of the observer's clock.
    /// </summary>
    public static List<ScenePath> DailyPaths(SkyTime when, GeoLocation where, ObserverClock clock)
    {
        const int stepMin = 10;
        var local = clock.Local(when);
        var start = clock.FromLocal(local with { Minute = 0, Second = 0 }).AddHours(-12);
        var obs = where.ToObserver();
        var result = new List<ScenePath>();
        foreach (var (id, body) in new[] { ("sun", Body.Sun), ("moon", Body.Moon) })
        {
            var pts = new List<double>();
            var ticks = new List<SceneTick>();
            for (int i = 0; i < 24 * 60 / stepMin; i++)
            {
                var t = start.AddMinutes(i * stepMin);
                var at = t.Astro;
                var eq = AE.Equator(body, at, obs, EquatorEpoch.OfDate, Aberration.Corrected);
                var hor = AE.Horizon(at, obs, eq.ra, eq.dec, Refraction.None);
                var lt = clock.Local(t.AddSeconds(1));
                if (lt.Minute == 0) ticks.Add(new SceneTick(pts.Count / 2, TimeText.Clock(lt)));
                pts.Add(Math.Round(hor.azimuth, 3));
                pts.Add(Math.Round(hor.altitude, 3));
            }
            result.Add(new ScenePath(id, "hor", pts.ToArray(), ticks));
        }
        return result;
    }

    /// <summary>
    /// A planet's or the Moon's track against the stars (J2000 RA/Dec, topocentric) around <paramref name="utc"/>:
    /// shows retrograde loops. Ticks are dates on the observer's calendar.
    /// </summary>
    public static ScenePath? Track(string id, SkyTime utc, GeoLocation where, ObserverClock clock)
    {
        var b = SkyEngine.Bodies.FirstOrDefault(x => x.Id == id);
        if (b == null) return null;
        // Span and step tuned per body so the track shows the interesting motion without clutter.
        (double spanDays, double stepDays, int tickEvery) = b.Body switch
        {
            Body.Moon => (14.0, 0.25, 4),
            Body.Sun => (183.0, 3.0, 10),
            Body.Mercury or Body.Venus => (90.0, 1.0, 10),
            Body.Mars => (120.0, 2.0, 10),
            Body.Jupiter or Body.Saturn => (120.0, 3.0, 10),
            _ => (120.0, 4.0, 10),
        };
        var obs = where.ToObserver();
        var pts = new List<double>();
        var ticks = new List<SceneTick>();
        int i = 0;
        for (double d = -spanDays; d <= spanDays + 1e-9; d += stepDays, i++)
        {
            var at = utc.AddDays(d);
            var eq = AE.Equator(b.Body, at.Astro, obs, EquatorEpoch.J2000, Aberration.Corrected);
            if (i % tickEvery == 0)
            {
                var ld = clock.Local(at);
                ticks.Add(new SceneTick(pts.Count / 2, $"{ld.Day} {TimeText.MonthName(ld.Month)}"));
            }
            pts.Add(Math.Round(eq.ra * 15, 4));
            pts.Add(Math.Round(eq.dec, 4));
        }
        return new ScenePath(id, "eqj", pts.ToArray(), ticks);
    }
}
