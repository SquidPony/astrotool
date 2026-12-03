using AstroTool.Core.Models;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Services;

/// <summary>
/// App-facing facade: observer location, real or simulated time, and the bodies/events the UI shows.
/// All astronomy comes from <see cref="SkyEngine"/> and <see cref="EventEngine"/> (Astronomy Engine).
/// Thread-safe: UI timers call in from background threads.
/// </summary>
public class AstronomyService
{
    private readonly object _gate = new();
    private ObserverLocation _location = ObserverLocation.Default;
    private DateTime _simulatedTime = DateTime.UtcNow;
    private bool _useRealTime = true;

    private DateTime _bodiesAt;
    private GeoLocation _bodiesWhere;
    private List<CelestialBody>? _bodies;

    private (DateTime From, int Days, GeoLocation Where)? _eventsKey;
    private List<SkyEvent>? _events;

    private static readonly Dictionary<string, string> Colors = new()
    {
        ["sun"] = "#fff3b0", ["moon"] = "#d8d8d0", ["mercury"] = "#b5a89a", ["venus"] = "#f5e6b8",
        ["mars"] = "#e2683c", ["jupiter"] = "#e8c79a", ["saturn"] = "#e9d48a", ["uranus"] = "#9fe3e8",
        ["neptune"] = "#6f8ff0", ["pluto"] = "#c9b8a6",
        ["io"] = "#f2e07a", ["europa"] = "#e8dccb", ["ganymede"] = "#bfb3a3", ["callisto"] = "#8f8273",
    };

    public ObserverLocation Location
    {
        get { lock (_gate) return _location; }
        set { lock (_gate) { _location = value; Invalidate(); } }
    }

    public DateTime CurrentTime
    {
        get { lock (_gate) return _useRealTime ? DateTime.UtcNow : _simulatedTime; }
    }

    public bool UseRealTime
    {
        get { lock (_gate) return _useRealTime; }
        set { lock (_gate) { _useRealTime = value; if (value) _simulatedTime = DateTime.UtcNow; Invalidate(); } }
    }

    public void SetSimulatedTime(DateTime utc)
    {
        lock (_gate) { _useRealTime = false; _simulatedTime = DateTime.SpecifyKind(utc, DateTimeKind.Utc); Invalidate(); }
    }

    public void AdvanceTime(TimeSpan delta)
    {
        lock (_gate)
        {
            if (_useRealTime) _simulatedTime = DateTime.UtcNow;
            _simulatedTime += delta;
            _useRealTime = false;
            Invalidate();
        }
    }

    private GeoLocation Where => new(_location.Latitude, _location.Longitude, _location.AltitudeMeters);

    private void Invalidate() { _bodies = null; _events = null; _eventsKey = null; }

    /// <summary>All tracked bodies for the current time, sorted by altitude (highest first).</summary>
    public List<CelestialBody> GetVisibleBodies(
        bool includeSun = true, bool includeMoon = true,
        bool includePlanets = true, bool includeStars = true,
        double minAlt = 0.0)
    {
        List<CelestialBody> all;
        lock (_gate)
        {
            var now = _useRealTime ? DateTime.UtcNow : _simulatedTime;
            // Recompute at most once per second of simulated time (positions move < 15" per second).
            if (_bodies == null || Math.Abs((now - _bodiesAt).TotalSeconds) >= 1 || _bodiesWhere != Where)
            {
                _bodies = Compute(now, Where);
                _bodiesAt = now;
                _bodiesWhere = Where;
            }
            all = _bodies;
        }

        return all.Where(b => b.Position.Altitude >= minAlt && b.BodyType switch
        {
            CelestialBodyType.Sun => includeSun,
            CelestialBodyType.Moon => includeMoon,
            CelestialBodyType.Star => includeStars,
            _ => includePlanets, // planets, dwarf planets and planetary moons
        }).ToList();
    }

    private static List<CelestialBody> Compute(DateTime utc, GeoLocation where)
    {
        var list = new List<CelestialBody>();
        foreach (var b in SkyEngine.Bodies)
        {
            var p = SkyEngine.Place(b, utc, where);
            CelestialBody body = b.Kind switch
            {
                SkyObjectKind.Moon => MoonBody(p, utc),
                SkyObjectKind.Sun => new CelestialBody(),
                _ => new Planet(),
            };
            Fill(body, p, b.RadiusKm);
            body.BodyType = b.Kind switch
            {
                SkyObjectKind.Sun => CelestialBodyType.Sun,
                SkyObjectKind.Moon => CelestialBodyType.Moon,
                SkyObjectKind.DwarfPlanet => CelestialBodyType.DwarfPlanet,
                _ => CelestialBodyType.Planet,
            };
            list.Add(body);
        }

        var radii = SkyEngine.GalileanMoons.ToDictionary(m => m.Id, m => m.RadiusKm);
        foreach (var p in SkyEngine.PlaceGalileanMoons(utc, where))
        {
            var m = new Moon { BodyType = CelestialBodyType.PlanetaryMoon, ParentBody = "Jupiter" };
            Fill(m, p, radii[p.Id]);
            list.Add(m);
        }

        var stars = new SkyEngine.StarProjector(utc, where);
        foreach (var s in BrightStars.Entries)
        {
            var r = stars.Project(s.RAh, s.Dec, s.pmRA, s.pmDec);
            list.Add(new Star
            {
                Name = s.Name,
                BayerDesignation = s.Bayer,
                BodyType = CelestialBodyType.Star,
                SpectralType = s.SpType,
                RA2000 = s.RAh,
                Dec2000 = s.Dec,
                ApparentMagnitude = s.Mag,
                Parallax = s.Parallax / 1000.0,
                ProperMotionRA = s.pmRA / 1000.0,
                ProperMotionDec = s.pmDec / 1000.0,
                DistanceLy = s.Parallax > 0 ? 3261.56 / s.Parallax : 0,
                Constellation = r.Constellation,
                Color = SpectralColor(s.SpType),
                Position = new SkyPosition
                {
                    Altitude = r.AltDeg, Azimuth = r.AzDeg,
                    RightAscension = r.RaHours, Declination = r.DecDeg,
                    Magnitude = s.Mag,
                },
            });
        }

        list.Sort((a, b) => b.Position.Altitude.CompareTo(a.Position.Altitude));
        return list;
    }

    private static Moon MoonBody(SkyPlacement p, DateTime utc)
    {
        double phaseDeg = AE.MoonPhase(new AstroTime(utc)); // 0 new, 90 first quarter, 180 full, 270 last quarter
        return new Moon
        {
            Phase = phaseDeg / 360.0,
            PhaseName = PhaseName(phaseDeg),
            Age = phaseDeg / 360.0 * 29.530588,
        };
    }

    private static void Fill(CelestialBody body, SkyPlacement p, double radiusKm)
    {
        body.Name = p.Name;
        body.RadiusKm = radiusKm;
        body.ParentBody ??= p.Parent;
        body.Constellation = p.Constellation;
        body.Color = Colors.GetValueOrDefault(p.Id, "#ffffff");
        body.Position = new SkyPosition
        {
            Altitude = p.AltitudeDeg,
            Azimuth = p.AzimuthDeg,
            RightAscension = p.RightAscensionHours,
            Declination = p.DeclinationDeg,
            Distance = p.DistanceAu,
            Magnitude = p.Magnitude ?? 0,
            AngularDiameter = p.AngularDiameterArcsec / 60.0,
            PhaseAngle = p.PhaseAngleDeg ?? 0,
            IlluminatedFraction = p.IlluminatedFraction ?? 1,
        };
    }

    public static string PhaseName(double phaseDeg) => phaseDeg switch
    {
        < 6 or >= 354 => "New Moon",
        < 84 => "Waxing Crescent",
        < 96 => "First Quarter",
        < 174 => "Waxing Gibbous",
        < 186 => "Full Moon",
        < 264 => "Waning Gibbous",
        < 276 => "Last Quarter",
        _ => "Waning Crescent",
    };

    private static string SpectralColor(string sp) => (sp.Length > 0 ? sp[0] : 'G') switch
    {
        'O' => "#9bb0ff", 'B' => "#aabfff", 'A' => "#cad7ff", 'F' => "#f8f7ff",
        'G' => "#fff4ea", 'K' => "#ffd2a1", 'M' => "#ffcc6f", _ => "#ffffff",
    };

    /// <summary>Upcoming events from the current (real or simulated) time.</summary>
    public List<SkyEvent> GetUpcomingEvents(int dayCount = 7)
    {
        lock (_gate)
        {
            var from = (_useRealTime ? DateTime.UtcNow : _simulatedTime);
            var key = (From: from.Date, Days: dayCount, Where);
            if (_events == null || _eventsKey != key)
            {
                // Start a day early so an event that is happening "now" is still listed; the UI filters.
                _events = EventEngine.Find(from.AddHours(-12), from.AddDays(dayCount), Where);
                _eventsKey = key;
            }
            return _events;
        }
    }

    /// <summary>Next rise, upper transit and set of a body after the current time (null if none within 2 days).</summary>
    public (DateTime? Rise, DateTime? Transit, DateTime? Set) GetRiseTransitSet(CelestialBody body)
    {
        var time = new AstroTime(CurrentTime);
        var obs = new Observer(Location.Latitude, Location.Longitude, Location.AltitudeMeters);
        Body target;
        var sb = SkyEngine.Bodies.FirstOrDefault(b => b.Name == body.Name);
        if (sb != null) target = sb.Body;
        else if (body is Star s)
        {
            // Star1 slot is global library state: guard against concurrent callers.
            lock (StarSlotGate)
            {
                AE.DefineStar(Body.Star1, body.Position.RightAscension, body.Position.Declination,
                    s.DistanceLy > 0 ? s.DistanceLy : 1000);
                return Search(Body.Star1);
            }
        }
        else return (null, null, null); // planetary moons: use the parent planet's times
        return Search(target);

        (DateTime?, DateTime?, DateTime?) Search(Body b)
        {
            var rise = AE.SearchRiseSet(b, obs, Direction.Rise, time, 2);
            var set = AE.SearchRiseSet(b, obs, Direction.Set, time, 2);
            var transit = AE.SearchHourAngle(b, obs, 0, time, +1);
            return (rise?.ToUtcDateTime(), transit.time.ToUtcDateTime(), set?.ToUtcDateTime());
        }
    }

    private static readonly object StarSlotGate = new();

    /// <summary>Heliocentric ecliptic (J2000) X/Y in AU of each planet now, for the top-down view.</summary>
    public Dictionary<string, (double X, double Y)> GetCurrentPositions()
    {
        var time = new AstroTime(CurrentTime);
        var rot = AE.Rotation_EQJ_ECL();
        return SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet or SkyObjectKind.DwarfPlanet)
            .ToDictionary(b => b.Name, b =>
            {
                var v = AE.RotateVector(rot, AE.HelioVector(b.Body, time));
                return (v.x, v.y);
            });
    }

    /// <summary>One full orbit per planet, sampled from the ephemeris (not idealised ellipses).</summary>
    public Dictionary<string, List<(double X, double Y)>> GetOrbitPaths(int points = 180)
    {
        var start = new AstroTime(CurrentTime);
        var rot = AE.Rotation_EQJ_ECL();
        var result = new Dictionary<string, List<(double X, double Y)>>();
        foreach (var b in SkyEngine.Bodies.Where(b => b.Kind is SkyObjectKind.Planet or SkyObjectKind.DwarfPlanet))
        {
            double period = AE.PlanetOrbitalPeriod(b.Body);
            var path = new List<(double, double)>(points + 1);
            for (int i = 0; i <= points; i++)
            {
                var v = AE.RotateVector(rot, AE.HelioVector(b.Body, start.AddDays(period * i / points)));
                path.Add((v.x, v.y));
            }
            result[b.Name] = path;
        }
        return result;
    }
}
