using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>A body in the heliocentric view: position in AU, J2000 ecliptic (x towards the March equinox, z north).</summary>
public sealed record SystemBody(string Id, string Name, string Kind, double[] P, double RadiusKm, string Color, string? Parent);

/// <summary>
/// An orbit polyline (flattened x,y,z in AU, J2000 ecliptic) for the heliocentric view. Planet orbits are
/// heliocentric; a satellite's orbit (<paramref name="Parent"/> set) is relative to its planet.
/// <paramref name="Peri"/>/<paramref name="Apo"/> are the points of least/greatest distance from the Sun on this
/// revolution and <paramref name="Node"/> the ascending crossing of the J2000 ecliptic plane (planets only).
/// </summary>
public sealed record SystemOrbit(string Id, double[] Pts, string? Parent = null,
    double[]? Peri = null, double[]? Apo = null, double[]? Node = null);

/// <summary>
/// One instant of the heliocentric view. <paramref name="Moons"/> are satellite orbits (they precess quickly, so
/// they come with every frame); <paramref name="EquinoxOfDate"/> is the unit vector towards the true March equinox
/// of date, expressed in the frame of the view (J2000 ecliptic), where the J2000 equinox is +x.
/// </summary>
public sealed record SystemFrame(long T, List<SystemBody> Bodies, List<SystemOrbit>? Orbits,
    List<SystemOrbit>? Moons = null, double[]? EquinoxOfDate = null);

/// <summary>Builds the planar solar-system view from the same (corrected) ephemeris as the sky view.</summary>
public static class SystemScene
{
    private static readonly RotationMatrix ToEcl = AE.Rotation_EQJ_ECL();

    /// <summary>Sidereal period of the Moon in days.</summary>
    public const double MoonSiderealDays = 27.321662;
    /// <summary>Sidereal periods of Io, Europa, Ganymede and Callisto in days.</summary>
    private static readonly double[] GalileanPeriodDays = { 1.769138, 3.551181, 7.154553, 16.689018 };

    private static double[] Round(AstroVector e) => new[] { Math.Round(e.x, 7), Math.Round(e.y, 7), Math.Round(e.z, 7) };
    private static AstroVector EclVec(AstroVector v) => AE.RotateVector(ToEcl, v);
    private static double[] Ecl(AstroVector v) => Round(EclVec(v));

    private static AstroVector Helio(Body body, AstroTime t) => AE.HelioVector(body, t);

    public static List<SystemBody> Bodies(SkyTime when)
    {
        var t = when.Astro;
        var list = new List<SystemBody> { new("sun", "Sun", "sun", new double[] { 0, 0, 0 }, 695_700, SkyScene.Colors["sun"], null) };
        bool plutoReady = SkyEngine.PlutoReady(when);
        foreach (var b in SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet or SkyObjectKind.DwarfPlanet))
            if (b.Body != Body.Pluto || plutoReady) list.Add(new SystemBody(b.Id, b.Name, b.Kind == SkyObjectKind.DwarfPlanet ? "dwarf" : "planet", Ecl(Helio(b.Body, t)),
                b.RadiusKm, SkyScene.Colors.GetValueOrDefault(b.Id, "#fff"), null));

        var earth = AE.HelioVector(Body.Earth, t);
        list.Add(new SystemBody("earth", "Earth", "planet", Ecl(earth), 6_371.0, "#6fa8ff", null));
        var moon = AE.GeoMoon(t);
        list.Add(new SystemBody("moon", "Moon", "moon",
            Ecl(new AstroVector(earth.x + moon.x, earth.y + moon.y, earth.z + moon.z, t)), 1_737.4, SkyScene.Colors["moon"], "earth"));

        var jupiter = AE.HelioVector(Body.Jupiter, t);
        var states = Galilean(t);
        for (int i = 0; i < 4; i++)
        {
            var (id, name, radius, _) = SkyEngine.GalileanMoons[i];
            list.Add(new SystemBody(id, name, "satellite",
                Ecl(new AstroVector(jupiter.x + states[i].x, jupiter.y + states[i].y, jupiter.z + states[i].z, t)), radius,
                SkyScene.Colors.GetValueOrDefault(id, "#fff"), "jupiter"));
        }
        return list;
    }

    private static StateVector[] Galilean(AstroTime t)
    {
        var jm = AE.JupiterMoons(t);
        return new[] { jm.io, jm.europa, jm.ganymede, jm.callisto };
    }

    /// <summary>
    /// One full revolution per planet, sampled from the ephemeris and centred on <paramref name="when"/> (so the
    /// curve is the real path, not a fitted ellipse, and need not close exactly), with its perihelion, aphelion and
    /// ascending node on the J2000 ecliptic. The Earth has no node: its orbit defines the ecliptic.
    /// </summary>
    public static List<SystemOrbit> Orbits(SkyTime when)
    {
        var t0 = when.Astro;
        var result = new List<SystemOrbit>();
        var bodies = SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet or SkyObjectKind.DwarfPlanet)
            .Select(b => (b.Id, b.Body)).Append(("earth", Body.Earth));
        foreach (var (id, body) in bodies)
        {
            double period = AE.PlanetOrbitalPeriod(body);
            if (body == Body.Pluto && !SkyEngine.PlutoReady(new SkyTime(when.Ut - period / 2), new SkyTime(when.Ut + period / 2)))
                continue;
            int n = body is Body.Pluto or Body.Neptune or Body.Uranus ? 240 : 180;
            double step = period / n;
            AstroVector At(double days) => EclVec(Helio(body, t0.AddDays(days)));
            double Day(int i) => step * (i - n / 2.0);

            var pts = new double[(n + 1) * 3];
            var r = new double[n + 1];
            var z = new double[n + 1];
            for (int i = 0; i <= n; i++)
            {
                var v = At(Day(i));
                r[i] = v.Length(); z[i] = v.z;
                Round(v).CopyTo(pts, i * 3);
            }

            int iMin = Array.IndexOf(r, r.Min()), iMax = Array.IndexOf(r, r.Max());
            double Bracketed(int i, double sign) =>
                GoldenMin(d => sign * At(d).Length(), Day(Math.Max(0, i - 1)), Day(Math.Min(n, i + 1)));
            var peri = Round(At(Bracketed(iMin, 1)));
            var apo = Round(At(Bracketed(iMax, -1)));

            double[]? node = null;
            if (body != Body.Earth)
            {
                for (int i = 0; i < n && node == null; i++)
                {
                    if (!(z[i] < 0 && z[i + 1] >= 0)) continue;
                    double lo = Day(i), hi = Day(i + 1);
                    for (int k = 0; k < 40; k++)
                    {
                        double mid = (lo + hi) / 2;
                        if (At(mid).z < 0) lo = mid; else hi = mid;
                    }
                    node = Round(At((lo + hi) / 2));
                }
            }
            result.Add(new SystemOrbit(id, pts, null, peri, apo, node));
        }
        return result;
    }

    /// <summary>
    /// One sidereal revolution of the Moon about the Earth and of each Galilean moon about Jupiter, centred on
    /// <paramref name="when"/>, as offsets from the planet (AU, J2000 ecliptic). The middle sample is the moon's
    /// position at <paramref name="when"/>.
    /// </summary>
    public static List<SystemOrbit> MoonOrbits(SkyTime when)
    {
        var t0 = when.Astro;
        var result = new List<SystemOrbit>();
        const int nMoon = 120;
        var pts = new double[(nMoon + 1) * 3];
        for (int i = 0; i <= nMoon; i++)
            Ecl(AE.GeoMoon(t0.AddDays(MoonSiderealDays * (i - nMoon / 2.0) / nMoon))).CopyTo(pts, i * 3);
        result.Add(new SystemOrbit("moon", pts, "earth"));

        const int nSat = 72;
        for (int m = 0; m < 4; m++)
        {
            var sat = new double[(nSat + 1) * 3];
            for (int i = 0; i <= nSat; i++)
            {
                var s = Galilean(t0.AddDays(GalileanPeriodDays[m] * (i - nSat / 2.0) / nSat))[m];
                Ecl(new AstroVector(s.x, s.y, s.z, t0)).CopyTo(sat, i * 3);
            }
            result.Add(new SystemOrbit(SkyEngine.GalileanMoons[m].Id, sat, "jupiter"));
        }
        return result;
    }

    /// <summary>
    /// Unit vector towards the true March equinox of date in the J2000 ecliptic frame of the view. Precession
    /// carries it away from +x (the J2000 equinox) by about 1.4 degrees per century.
    /// </summary>
    public static double[] EquinoxOfDate(SkyTime when)
    {
        var t = when.Astro;
        var e = EclVec(AE.RotateVector(AE.Rotation_EQD_EQJ(t), new AstroVector(1, 0, 0, t)));
        return new[] { Math.Round(e.x, 6), Math.Round(e.y, 6), Math.Round(e.z, 6) };
    }

    private static double GoldenMin(Func<double, double> f, double a, double b)
    {
        const double g = 0.6180339887498949;
        double c = b - g * (b - a), d = a + g * (b - a), fc = f(c), fd = f(d);
        for (int i = 0; i < 40; i++)
        {
            if (fc < fd) { b = d; d = c; fd = fc; c = b - g * (b - a); fc = f(c); }
            else { a = c; c = d; fc = fd; d = a + g * (b - a); fd = f(d); }
        }
        return (a + b) / 2;
    }
}
