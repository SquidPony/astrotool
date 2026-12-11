using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Where the observer stands. Height in metres above mean sea level.</summary>
public readonly record struct GeoLocation(double LatitudeDeg, double LongitudeDeg, double HeightM = 0)
{
    internal Observer ToObserver() => new(LatitudeDeg, LongitudeDeg, HeightM);
}

public enum SkyObjectKind { Sun, Moon, Planet, DwarfPlanet, PlanetMoon, Star, DeepSky }

/// <summary>
/// Where an object appears for an observer at an instant. All angles in degrees.
/// RA/Dec are topocentric apparent coordinates of date (RA in hours). Alt/Az include standard
/// atmospheric refraction; <see cref="AltitudeAirlessDeg"/> is the geometric altitude.
/// Azimuth is measured from true north through east.
/// </summary>
public sealed record SkyPlacement(
    string Id,
    string Name,
    SkyObjectKind Kind,
    string? Parent,
    double RightAscensionHours,
    double DeclinationDeg,
    double AltitudeDeg,
    double AzimuthDeg,
    double AltitudeAirlessDeg,
    double DistanceAu,
    double? Magnitude,
    double? PhaseAngleDeg,
    double? IlluminatedFraction,
    double AngularDiameterArcsec,
    string Constellation,
    double RaJ2000Hours = 0,
    double DecJ2000Deg = 0);

/// <summary>
/// Positions of solar-system bodies and catalog stars, built on Astronomy Engine (MIT,
/// validated against JPL/NOVAS to about 1 arcminute). Stateless and thread-safe.
/// </summary>
public static class SkyEngine
{
    private const double AuKm = 149_597_870.7;
    private const double SpeedOfLightAuPerDay = 173.1446326846693;
    private const double RadToArcsec = 180.0 / Math.PI * 3600.0;

    public sealed record SolarSystemBody(string Id, string Name, SkyObjectKind Kind, Body Body, double RadiusKm, string? Parent = null);

    public static readonly IReadOnlyList<SolarSystemBody> Bodies = new SolarSystemBody[]
    {
        new("sun", "Sun", SkyObjectKind.Sun, Body.Sun, 695_700),
        new("moon", "Moon", SkyObjectKind.Moon, Body.Moon, 1_737.4, "Earth"),
        new("mercury", "Mercury", SkyObjectKind.Planet, Body.Mercury, 2_439.7),
        new("venus", "Venus", SkyObjectKind.Planet, Body.Venus, 6_051.8),
        new("mars", "Mars", SkyObjectKind.Planet, Body.Mars, 3_389.5),
        new("jupiter", "Jupiter", SkyObjectKind.Planet, Body.Jupiter, 69_911),
        new("saturn", "Saturn", SkyObjectKind.Planet, Body.Saturn, 58_232),
        new("uranus", "Uranus", SkyObjectKind.Planet, Body.Uranus, 25_362),
        new("neptune", "Neptune", SkyObjectKind.Planet, Body.Neptune, 24_622),
        new("pluto", "Pluto", SkyObjectKind.DwarfPlanet, Body.Pluto, 1_188.3),
    };

    /// <summary>
    /// When true (the app sets it), scene builders skip Pluto at an epoch whose numerical integration hasn't been
    /// done yet and start it in the background, so the first frame before year 0 doesn't stall (about 1 s on a desktop
    /// at 5000 BCE, several on a phone). Pluto appears on a later frame. Off by default so library callers and tests
    /// always get every body.
    /// </summary>
    public static bool DeferSlowPluto { get; set; }

    private static int _plutoWarming;

    /// <summary>
    /// False only when <see cref="DeferSlowPluto"/> is on and Pluto at these times still needs its first-time
    /// integration; that integration is then started on a background thread.
    /// </summary>
    public static bool PlutoReady(params SkyTime[] times)
    {
        if (!DeferSlowPluto) return true;
        var pending = times.Select(t => t.Astro.tt).Where(tt => !AE.PlutoReadyAt(tt)).ToArray();
        if (pending.Length == 0) return true;
        if (Interlocked.CompareExchange(ref _plutoWarming, 1, 0) == 0)
            Task.Run(() =>
            {
                try { foreach (var tt in pending) AE.WarmPluto(tt); }
                catch { /* the next frame retries */ }
                finally { Volatile.Write(ref _plutoWarming, 0); }
            });
        return false;
    }

    /// <summary>
    /// Jupiter's Galilean moons (Astronomy Engine's L1.2 theory). Radii in km; H = absolute magnitude V(1,0)
    /// (Explanatory Supplement 3rd ed. / JPL satellite physical parameters).
    /// </summary>
    public static readonly IReadOnlyList<(string Id, string Name, double RadiusKm, double H)> GalileanMoons = new[]
    {
        ("io", "Io", 1_821.6, -1.68), ("europa", "Europa", 1_560.8, -1.41),
        ("ganymede", "Ganymede", 2_634.1, -2.09), ("callisto", "Callisto", 2_410.3, -1.05),
    };

    public static SkyPlacement Place(SolarSystemBody b, SkyTime when, GeoLocation where)
    {
        var time = when.Astro;
        var obs = where.ToObserver();
        var eqd = AE.Equator(b.Body, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var eqj = AE.Equator(b.Body, time, obs, EquatorEpoch.J2000, Aberration.Corrected);
        var hor = AE.Horizon(time, obs, eqd.ra, eqd.dec, Refraction.Normal);
        var airless = AE.Horizon(time, obs, eqd.ra, eqd.dec, Refraction.None);

        double? mag = null, phase = null, frac = null;
        if (b.Body != Body.Sun)
        {
            var ill = AE.Illumination(b.Body, time);
            mag = ill.mag; phase = ill.phase_angle; frac = ill.phase_fraction;
        }
        else
        {
            mag = -26.74;
        }

        return new SkyPlacement(
            b.Id, b.Name, b.Kind, b.Parent,
            eqd.ra, eqd.dec, hor.altitude, hor.azimuth, airless.altitude,
            eqd.dist, mag, phase, frac,
            AngularDiameterArcsec(b.RadiusKm, eqd.dist),
            AE.Constellation(eqj.ra, eqj.dec).Name,
            eqj.ra, eqj.dec);
    }

    /// <summary>
    /// Galilean moons as seen by the observer: Jupiter's apparent geocentric vector plus each moon's
    /// jovicentric offset evaluated at the light-emission time, minus the observer's offset from Earth's centre.
    /// </summary>
    public static IEnumerable<SkyPlacement> PlaceGalileanMoons(SkyTime when, GeoLocation where)
    {
        var time = when.Astro;
        var obs = where.ToObserver();
        var jupiterGeo = AE.GeoVector(Body.Jupiter, time, Aberration.Corrected);
        double lightDays = jupiterGeo.Length() / SpeedOfLightAuPerDay;
        var moons = AE.JupiterMoons(time.AddDays(-lightDays));
        var observerOffset = AE.ObserverVector(time, obs, EquatorEpoch.J2000);
        var toDate = AE.Rotation_EQJ_EQD(time);
        var toHor = AE.Rotation_EQJ_HOR(time, obs);
        var jupiterIll = AE.Illumination(Body.Jupiter, time);
        double sunDistance = jupiterIll.helio_dist;

        var states = new[] { moons.io, moons.europa, moons.ganymede, moons.callisto };
        for (int i = 0; i < states.Length; i++)
        {
            var s = states[i];
            var v = new AstroVector(
                jupiterGeo.x + s.x - observerOffset.x,
                jupiterGeo.y + s.y - observerOffset.y,
                jupiterGeo.z + s.z - observerOffset.z, time);
            var (ra, dec, alt, az, altAirless, dist) = Project(v, toDate, toHor);
            var eqj = AE.EquatorFromVector(v);
            var (id, name, radius, h) = GalileanMoons[i];
            // Phase-angle term is under 0.1 mag at Jupiter's distance; eclipses by Jupiter are not modelled yet.
            double mag = h + 5.0 * Math.Log10(sunDistance * dist);
            yield return new SkyPlacement(id, name, SkyObjectKind.PlanetMoon, "Jupiter",
                ra, dec, alt, az, altAirless, dist,
                Magnitude: mag, PhaseAngleDeg: jupiterIll.phase_angle, IlluminatedFraction: jupiterIll.phase_fraction,
                AngularDiameterArcsec(radius, dist), AE.Constellation(eqj.ra, eqj.dec).Name,
                eqj.ra, eqj.dec);
        }
    }

    /// <summary>
    /// Per-instant transform for catalog stars: J2000 direction (with proper motion) -> annual aberration
    /// -> precession + nutation -> horizon, with refraction. Build once per frame, apply to every star.
    /// Parallax (&lt;1") and diurnal aberration (&lt;0.3") are ignored.
    /// </summary>
    public sealed class StarProjector
    {
        private readonly RotationMatrix _toDate;
        private readonly RotationMatrix _toHor;
        private readonly double _vx, _vy, _vz;
        private readonly double _yearsSinceJ2000;
        private readonly AstroTime _time;

        public StarProjector(SkyTime when, GeoLocation where)
        {
            _time = when.Astro;
            var obs = where.ToObserver();
            _toDate = AE.Rotation_EQJ_EQD(_time);
            _toHor = AE.Rotation_EQJ_HOR(_time, obs);
            var earth = AE.BaryState(Body.Earth, _time);
            _vx = earth.vx / SpeedOfLightAuPerDay;
            _vy = earth.vy / SpeedOfLightAuPerDay;
            _vz = earth.vz / SpeedOfLightAuPerDay;
            _yearsSinceJ2000 = _time.tt / 365.25;
        }

        /// <param name="raHoursJ2000">ICRS/J2000 right ascension at epoch J2000, hours.</param>
        /// <param name="decDegJ2000">ICRS/J2000 declination at epoch J2000, degrees.</param>
        /// <param name="pmRaMasPerYear">Proper motion in RA as mu_alpha* = mu_alpha cos(dec), mas/yr.</param>
        /// <param name="pmDecMasPerYear">Proper motion in Dec, mas/yr.</param>
        /// <param name="parallaxMas">Parallax (0 if unknown); with <paramref name="radialVelocityKms"/> gives rigorous space motion.</param>
        /// <param name="radialVelocityKms">Radial velocity, km/s, positive = receding (0 if unknown).</param>
        public (double RaHours, double DecDeg, double AltDeg, double AzDeg, double AltAirlessDeg, string Constellation)
            Project(double raHoursJ2000, double decDegJ2000, double pmRaMasPerYear = 0, double pmDecMasPerYear = 0,
                double parallaxMas = 0, double radialVelocityKms = 0)
        {
            var (raDeg, decDeg) = StarMotion.Propagate(raHoursJ2000 * 15, decDegJ2000, pmRaMasPerYear, pmDecMasPerYear,
                parallaxMas, radialVelocityKms, _yearsSinceJ2000);
            double ra = raDeg * Math.PI / 180.0, dec = decDeg * Math.PI / 180.0;
            double x = Math.Cos(dec) * Math.Cos(ra), y = Math.Cos(dec) * Math.Sin(ra), z = Math.Sin(dec);
            // Constellation boundaries are defined for B1875 and converted by the engine from J2000 coordinates.
            string constellation = AE.Constellation(raDeg / 15, decDeg).Name;

            // Annual aberration: apparent direction = normalize(u + v/c) (first order, < 1 mas error).
            x += _vx; y += _vy; z += _vz;
            double n = Math.Sqrt(x * x + y * y + z * z);
            var v = new AstroVector(x / n, y / n, z / n, _time);
            var (r, d, alt, az, airless, _) = SkyEngine.Project(v, _toDate, _toHor);
            return (r, d, alt, az, airless, constellation);
        }

        /// <summary>A catalogue star with all it has: proper motion, parallax and radial velocity.</summary>
        public (double RaHours, double DecDeg, double AltDeg, double AzDeg, double AltAirlessDeg, string Constellation)
            Project(CatalogStar s) =>
            Project(s.RaDeg / 15, s.DecDeg, s.PmRaMas, s.PmDecMas, s.ParallaxMas, s.RadialVelocityKms ?? 0);

        /// <summary>
        /// Apparent (refracted) altitude only, by the same steps as <see cref="Project"/> but without the equatorial
        /// coordinates of date or the constellation lookup: for sampling many objects over a night.
        /// </summary>
        public double Altitude(double raHoursJ2000, double decDegJ2000, double pmRaMasPerYear = 0, double pmDecMasPerYear = 0,
            double parallaxMas = 0, double radialVelocityKms = 0)
        {
            var (raDeg, decDeg) = StarMotion.Propagate(raHoursJ2000 * 15, decDegJ2000, pmRaMasPerYear, pmDecMasPerYear,
                parallaxMas, radialVelocityKms, _yearsSinceJ2000);
            double ra = raDeg * Math.PI / 180.0, dec = decDeg * Math.PI / 180.0;
            double x = Math.Cos(dec) * Math.Cos(ra) + _vx, y = Math.Cos(dec) * Math.Sin(ra) + _vy, z = Math.Sin(dec) + _vz;
            double n = Math.Sqrt(x * x + y * y + z * z);
            var hv = AE.RotateVector(_toHor, new AstroVector(x / n, y / n, z / n, _time));
            return AE.HorizonFromVector(hv, Refraction.Normal).lat;
        }
    }

    private static (double Ra, double Dec, double Alt, double Az, double AltAirless, double Dist)
        Project(AstroVector eqj, RotationMatrix toDate, RotationMatrix toHor)
    {
        var eqd = AE.EquatorFromVector(AE.RotateVector(toDate, eqj));
        var hv = AE.RotateVector(toHor, eqj);
        var refracted = AE.HorizonFromVector(hv, Refraction.Normal);
        var airless = AE.HorizonFromVector(hv, Refraction.None);
        return (eqd.ra, eqd.dec, refracted.lat, refracted.lon, airless.lat, eqd.dist);
    }

    private static double Hours(double rad)
    {
        double h = rad * 12.0 / Math.PI;
        return h < 0 ? h + 24.0 : h;
    }

    public static double AngularDiameterArcsec(double radiusKm, double distanceAu)
        => 2.0 * Math.Asin(Math.Min(1.0, radiusKm / (distanceAu * AuKm))) * RadToArcsec;
}
