using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>A body in the heliocentric view: position in AU, J2000 ecliptic (x towards the March equinox, z north).</summary>
public sealed record SystemBody(string Id, string Name, string Kind, double[] P, double RadiusKm, string Color, string? Parent);

/// <summary>An orbit polyline (flattened x,y,z in AU) for the heliocentric view.</summary>
public sealed record SystemOrbit(string Id, double[] Pts);

public sealed record SystemFrame(long T, List<SystemBody> Bodies, List<SystemOrbit>? Orbits);

/// <summary>Builds the planar solar-system view from the same (corrected) ephemeris as the sky view.</summary>
public static class SystemScene
{
    private static readonly RotationMatrix ToEcl = AE.Rotation_EQJ_ECL();

    private static double[] Ecl(AstroVector v)
    {
        var e = AE.RotateVector(ToEcl, v);
        return new[] { Math.Round(e.x, 7), Math.Round(e.y, 7), Math.Round(e.z, 7) };
    }

    public static List<SystemBody> Bodies(SkyTime when)
    {
        var t = when.Astro;
        var list = new List<SystemBody> { new("sun", "Sun", "sun", new double[] { 0, 0, 0 }, 695_700, SkyScene.Colors["sun"], null) };
        foreach (var b in SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet or SkyObjectKind.DwarfPlanet))
            list.Add(new SystemBody(b.Id, b.Name, b.Kind == SkyObjectKind.DwarfPlanet ? "dwarf" : "planet", Ecl(AE.HelioVector(b.Body, t)),
                b.RadiusKm, SkyScene.Colors.GetValueOrDefault(b.Id, "#fff"), null));

        var earth = AE.HelioVector(Body.Earth, t);
        list.Add(new SystemBody("earth", "Earth", "planet", Ecl(earth), 6_371.0, "#6fa8ff", null));
        var moon = AE.GeoMoon(t);
        list.Add(new SystemBody("moon", "Moon", "moon",
            Ecl(new AstroVector(earth.x + moon.x, earth.y + moon.y, earth.z + moon.z, t)), 1_737.4, SkyScene.Colors["moon"], "earth"));

        var jupiter = AE.HelioVector(Body.Jupiter, t);
        var jm = AE.JupiterMoons(t);
        var states = new[] { jm.io, jm.europa, jm.ganymede, jm.callisto };
        for (int i = 0; i < 4; i++)
        {
            var (id, name, radius, _) = SkyEngine.GalileanMoons[i];
            list.Add(new SystemBody(id, name, "satellite",
                Ecl(new AstroVector(jupiter.x + states[i].x, jupiter.y + states[i].y, jupiter.z + states[i].z, t)), radius,
                SkyScene.Colors.GetValueOrDefault(id, "#fff"), "jupiter"));
        }
        return list;
    }

    /// <summary>One full orbit per planet (and the Moon around the Earth), sampled from the ephemeris.</summary>
    public static List<SystemOrbit> Orbits(SkyTime when)
    {
        var t0 = when.Astro;
        var result = new List<SystemOrbit>();
        var bodies = SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet or SkyObjectKind.DwarfPlanet)
            .Select(b => (b.Id, b.Body)).Append(("earth", Body.Earth));
        foreach (var (id, body) in bodies)
        {
            double period = AE.PlanetOrbitalPeriod(body);
            int n = body is Body.Pluto or Body.Neptune or Body.Uranus ? 240 : 180;
            var pts = new double[(n + 1) * 3];
            for (int i = 0; i <= n; i++)
            {
                var p = Ecl(AE.HelioVector(body, t0.AddDays(period * (i - n / 2.0) / n)));
                pts[i * 3] = p[0]; pts[i * 3 + 1] = p[1]; pts[i * 3 + 2] = p[2];
            }
            result.Add(new SystemOrbit(id, pts));
        }
        return result;
    }
}
