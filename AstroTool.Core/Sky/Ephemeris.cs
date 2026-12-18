using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// Where one object is for an observer at an instant, as the altitude graph and the ephemeris table use it. Angles in
/// degrees. <see cref="AltitudeDeg"/> is the apparent altitude of the centre with the app's standard refraction
/// (Astronomy Engine's "normal" refraction: Sæmundsson 1986 for 1010 hPa and 10 °C, as the sky view draws it);
/// <see cref="GeometricAltitudeDeg"/> is the same without refraction. Azimuth from true north through east. RA/Dec are
/// topocentric apparent of date (true equator and equinox of date; for stars and deep-sky objects geocentric, the
/// parallax being under 1″).
/// </summary>
/// <param name="DistanceAu">Topocentric distance for solar-system bodies; null for stars and deep-sky objects.</param>
/// <param name="IlluminatedFraction">Lit fraction of the disc for the Moon, planets and Jupiter's moons; else null.</param>
/// <param name="PhaseAngleDeg">Sun–object–observer angle, with <see cref="IlluminatedFraction"/>.</param>
/// <param name="SemiDiameterDeg">Apparent radius (0 for stars and deep-sky objects, which are taken as points).</param>
public sealed record EphemerisPoint(
    SkyTime Time,
    double AltitudeDeg,
    double GeometricAltitudeDeg,
    double AzimuthDeg,
    double RaHours,
    double DecDeg,
    double? DistanceAu,
    double? IlluminatedFraction,
    double? PhaseAngleDeg,
    double SemiDiameterDeg)
{
    /// <summary>Apparent altitude of the chosen part of the disc: the geometric limb, then refracted at its own altitude (so
    /// the flattening of a low Sun or Moon is kept).</summary>
    public double ApparentAltitude(LimbChoice limb)
    {
        if (limb == LimbChoice.Centre || SemiDiameterDeg <= 0) return AltitudeDeg;
        double g = GeometricAltitudeDeg + (limb == LimbChoice.UpperLimb ? SemiDiameterDeg : -SemiDiameterDeg);
        return g + AE.RefractionAngle(Refraction.Normal, g);
    }

    /// <summary>Geometric altitude of the chosen part of the disc.</summary>
    public double GeometricAltitude(LimbChoice limb) => limb switch
    {
        LimbChoice.UpperLimb => GeometricAltitudeDeg + SemiDiameterDeg,
        LimbChoice.LowerLimb => GeometricAltitudeDeg - SemiDiameterDeg,
        _ => GeometricAltitudeDeg,
    };
}

/// <summary>Which part of a disc (Sun, Moon) counts against a horizon. Stars, planets and deep-sky objects are points.</summary>
public enum LimbChoice { UpperLimb, Centre, LowerLimb }

/// <summary>
/// An object the altitude graph and ephemeris table can follow: the Sun, Moon, planets and Pluto, Jupiter's four large
/// moons, catalogue and faint stars (with their space motion), deep-sky objects and the famous deep pictures' centres.
/// Each sample computes the place afresh with the sky view's own functions (<see cref="SkyEngine"/>), so any epoch works.
/// </summary>
public sealed class EphemerisTarget
{
    private readonly SkyEngine.SolarSystemBody? _body;
    private readonly bool _galilean;
    private readonly VisibilityTarget? _fixed;

    public string Id { get; }
    public string Name { get; }
    public SkyObjectKind Kind { get; }

    /// <summary>True for solar-system objects: they have a distance and (except the Sun) a phase.</summary>
    public bool IsSolarSystem => _fixed == null;

    /// <summary>True when the object shows a disc whose limbs matter at the horizon (Sun and Moon).</summary>
    public bool HasDisc => Kind is SkyObjectKind.Sun or SkyObjectKind.Moon;

    /// <summary>The solar-system body behind this target (Astronomy Engine), if any; Jupiter's moons have none.</summary>
    internal Body? EngineBody => _body?.Body;

    private EphemerisTarget(string id, string name, SkyObjectKind kind, SkyEngine.SolarSystemBody? body, bool galilean, VisibilityTarget? fixedTarget)
    {
        Id = id; Name = name; Kind = kind; _body = body; _galilean = galilean; _fixed = fixedTarget;
    }

    /// <summary>The target for a sky id ("sun", "moon", "mars", "io", "hip:32349", "tyc:…", a deep-sky id, "look:…"), or null.</summary>
    public static EphemerisTarget? Resolve(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (SkyEngine.Bodies.FirstOrDefault(b => b.Id == id) is { } body)
            return new EphemerisTarget(body.Id, body.Name, body.Kind, body, false, null);
        foreach (var m in SkyEngine.GalileanMoons)
            if (m.Id == id) return new EphemerisTarget(m.Id, m.Name, SkyObjectKind.PlanetMoon, null, true, null);
        if (VisibilityTarget.Resolve(id) is { } t)
            return new EphemerisTarget(t.Id, t.Name, SkyCatalog.DeepSky(id) != null ? SkyObjectKind.DeepSky : SkyObjectKind.Star, null, false, t);
        if (FamousDeepLooks.Find(id) is { } look)
            return new EphemerisTarget(look.Id, look.Name, SkyObjectKind.DeepSky, null, false,
                new VisibilityTarget(look.Id, look.Name, look.RaDeg, look.DecDeg));
        return null;
    }

    /// <summary>A fixed target from a J2000 position and (optionally) a star's motion; for tests and typed coordinates.</summary>
    public static EphemerisTarget Fixed(VisibilityTarget t, SkyObjectKind kind = SkyObjectKind.Star) =>
        new(t.Id, t.Name, kind, null, false, t);

    /// <summary>The object's place at <paramref name="when"/> for an observer at <paramref name="where"/>.</summary>
    public EphemerisPoint At(SkyTime when, GeoLocation where)
    {
        if (_body is { } b)
        {
            var p = SkyEngine.Place(b, when, where);
            return new EphemerisPoint(when, p.AltitudeDeg, p.AltitudeAirlessDeg, p.AzimuthDeg, p.RightAscensionHours,
                p.DeclinationDeg, p.DistanceAu, p.IlluminatedFraction, p.PhaseAngleDeg, p.AngularDiameterArcsec / 7200.0);
        }
        if (_galilean)
        {
            var p = SkyEngine.PlaceGalileanMoons(when, where).First(m => m.Id == Id);
            return new EphemerisPoint(when, p.AltitudeDeg, p.AltitudeAirlessDeg, p.AzimuthDeg, p.RightAscensionHours,
                p.DeclinationDeg, p.DistanceAu, p.IlluminatedFraction, p.PhaseAngleDeg, 0);
        }
        var t = _fixed!;
        var proj = new SkyEngine.StarProjector(when, where);
        var s = proj.Project(t.RaDeg / 15, t.DecDeg, t.PmRaMas, t.PmDecMas, t.ParallaxMas, t.RadialVelocityKms);
        return new EphemerisPoint(when, s.AltDeg, s.AltAirlessDeg, s.AzDeg, s.RaHours, s.DecDeg, null, null, null, 0);
    }

    /// <summary>Hour angle (degrees, −180 to +180, west positive) of the object at an instant: local apparent sidereal
    /// time minus the topocentric apparent RA of date. 0 = upper transit (culmination), ±180 = lower transit.</summary>
    public static double HourAngleDeg(EphemerisPoint p, GeoLocation where)
    {
        double lst = AE.SiderealTime(p.Time.Astro) + where.LongitudeDeg / 15.0;
        return Wrap180((lst - p.RaHours) * 15.0);
    }

    internal static double Wrap180(double deg)
    {
        deg %= 360;
        if (deg > 180) deg -= 360;
        else if (deg <= -180) deg += 360;
        return deg;
    }
}
