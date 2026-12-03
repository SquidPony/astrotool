using AstroTool.Core.Models;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Services;

/// <summary>A search hit: enough to label it and select it.</summary>
public sealed record SearchResult(string Id, string Name, string Detail);

public sealed record PlaybackRange(DateTime Start, DateTime End, bool Loop);

/// <summary>
/// App-facing facade: observer location, the simulation clock (live, set, paused or running at any rate),
/// and the scene/events/details the UI shows. All astronomy comes from the Sky namespace (Astronomy Engine).
/// Thread-safe: UI timers call in from background threads.
/// </summary>
public class AstronomyService
{
    private readonly object _gate = new();
    private ObserverLocation _location = ObserverLocation.Default;

    // Clock: simulated time = _anchorSim + (real now - _anchorReal) * _rate, unless live.
    private bool _live = true;
    private DateTime _anchorSim = DateTime.UtcNow;
    private DateTime _anchorReal = DateTime.UtcNow;
    private double _rate = 1;

    private (DateTime From, int Days, GeoLocation Where)? _eventsKey;
    private List<SkyEvent>? _events;
    private (DateTime At, GeoLocation Where, string Zone)? _pathsKey;
    private List<ScenePath>? _paths;
    private (string Id, DateTime At, GeoLocation Where)? _trackKey;
    private ScenePath? _track;

    /// <summary>Raised when location, time or rate change (not on every clock tick).</summary>
    public event Action? Changed;

    public ObserverLocation Location
    {
        get { lock (_gate) return _location; }
        set { lock (_gate) { _location = value; Invalidate(); } Changed?.Invoke(); }
    }

    public GeoLocation Where
    {
        get { lock (_gate) return new(_location.Latitude, _location.Longitude, _location.AltitudeMeters); }
    }

    /// <summary>The observer's time zone: the location's own zone if known, else the device's.</summary>
    public TimeZoneInfo Zone
    {
        get
        {
            var id = Location.TimeZoneId;
            if (!string.IsNullOrEmpty(id))
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (Exception) { /* unknown on this platform: fall back */ }
            }
            return TimeZoneInfo.Local;
        }
    }

    public DateTime CurrentTime
    {
        get { lock (_gate) return NowLocked(); }
    }

    private DateTime NowLocked() => _live
        ? DateTime.UtcNow
        : _anchorSim + TimeSpan.FromTicks((long)((DateTime.UtcNow - _anchorReal).Ticks * _rate));

    /// <summary>True while following the real clock.</summary>
    public bool IsLive { get { lock (_gate) return _live; } }

    /// <summary>Simulated seconds per real second (1 = real time, 0 = paused, negative = backwards).</summary>
    public double Rate { get { lock (_gate) return _live ? 1 : _rate; } }

    /// <summary>Kept for older callers: true = live.</summary>
    public bool UseRealTime
    {
        get => IsLive;
        set { if (value) GoLive(); else SetRate(Rate); }
    }

    public void GoLive()
    {
        lock (_gate) { _live = true; _rate = 1; _anchorSim = _anchorReal = DateTime.UtcNow; Invalidate(); }
        Changed?.Invoke();
    }

    /// <summary>Jump to an instant; the clock keeps its current rate (live becomes running at 1x from there).</summary>
    public void SetSimulatedTime(DateTime utc)
    {
        lock (_gate)
        {
            if (_live) _rate = 1;
            _live = false;
            _anchorSim = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
            _anchorReal = DateTime.UtcNow;
            Invalidate();
        }
        Changed?.Invoke();
    }

    public void SetRate(double rate)
    {
        lock (_gate)
        {
            var now = NowLocked();
            _live = false;
            _anchorSim = now;
            _anchorReal = DateTime.UtcNow;
            _rate = rate;
        }
        Changed?.Invoke();
    }

    public void AdvanceTime(TimeSpan delta) => SetSimulatedTime(CurrentTime + delta);

    /// <summary>Optional playback range: the clock loops (or stops) at its end.</summary>
    public PlaybackRange? Range { get { lock (_gate) return _range; } }
    private PlaybackRange? _range;

    /// <summary>Animate from <paramref name="startUtc"/> to <paramref name="endUtc"/> at <paramref name="rate"/>.</summary>
    public void PlayRange(DateTime startUtc, DateTime endUtc, double rate, bool loop)
    {
        if (endUtc < startUtc) (startUtc, endUtc) = (endUtc, startUtc);
        lock (_gate) _range = new PlaybackRange(DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), DateTime.SpecifyKind(endUtc, DateTimeKind.Utc), loop);
        SetSimulatedTime(rate >= 0 ? startUtc : endUtc);
        SetRate(rate);
    }

    public void StopRange() { lock (_gate) _range = null; Changed?.Invoke(); }

    /// <summary>Call from the UI tick: wraps or stops the clock at the ends of the playback range.</summary>
    public bool TickRange()
    {
        PlaybackRange? r; DateTime now; double rate;
        lock (_gate) { r = _range; now = NowLocked(); rate = _live ? 1 : _rate; }
        if (r == null) return false;
        if (rate > 0 && now > r.End || rate < 0 && now < r.Start)
        {
            if (r.Loop) SetSimulatedTime(rate > 0 ? r.Start : r.End);
            else { SetSimulatedTime(rate > 0 ? r.End : r.Start); SetRate(0); }
            return true;
        }
        return false;
    }

    private void Invalidate() { _events = null; _eventsKey = null; _paths = null; _pathsKey = null; _track = null; _trackKey = null; }

    // ---------- scene ----------

    public SceneCatalog BuildCatalog() => SkyScene.BuildCatalog(CurrentTime);

    /// <summary>One render update. <paramref name="trackId"/> adds that body's path against the stars.</summary>
    public SceneFrame BuildFrame(string? trackId = null, double updateSeconds = 1)
    {
        DateTime now; double rate; GeoLocation where; ObserverLocation loc;
        lock (_gate) { now = NowLocked(); rate = _live ? 1 : _rate; where = Where; loc = _location; }
        var zone = Zone;

        double dt1 = Math.Max(60, Math.Abs(rate) * updateSeconds * 1.5);
        var m0 = SkyScene.HorizonMatrix(now, where);
        var m1 = SkyScene.HorizonMatrix(now.AddSeconds(dt1 * (rate < 0 ? -1 : 1)), where);
        var bodies = SkyScene.Bodies(now, where);
        var sunHor = SunAltitude(now, where);

        List<ScenePath> paths;
        ScenePath? track = null;
        lock (_gate)
        {
            if (_paths == null || _pathsKey is not { } pk || pk.Where != where || pk.Zone != zone.Id
                || Math.Abs((now - pk.At).TotalMinutes) > 20)
            {
                _paths = SkyScene.DailyPaths(now, where, zone);
                _pathsKey = (now, where, zone.Id);
            }
            paths = _paths;
            if (trackId != null)
            {
                if (_track == null || _trackKey is not { } tk || tk.Id != trackId || tk.Where != where
                    || Math.Abs((now - tk.At).TotalHours) > 6)
                {
                    _track = SkyScene.Track(trackId, now, where, zone);
                    _trackKey = (trackId, now, where);
                }
                track = _track;
            }
        }
        long t = new DateTimeOffset(now).ToUnixTimeMilliseconds();
        return new SceneFrame(t, rate, m0, m1, dt1 * (rate < 0 ? -1 : 1), loc.Latitude, loc.Longitude, sunHor, bodies, paths, track);
    }

    private static double SunAltitude(DateTime utc, GeoLocation where)
    {
        var time = new AstroTime(utc);
        var obs = new Observer(where.LatitudeDeg, where.LongitudeDeg, where.HeightM);
        var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude;
    }

    public ObjectInfo? Describe(string id) => ObjectDescriber.Describe(id, CurrentTime, Where, Zone);

    /// <summary>Name search over planets, moons, named and designated stars, and Messier objects.</summary>
    public List<SearchResult> Search(string query, int max = 12)
    {
        query = query.Trim();
        if (query.Length == 0) return new();
        var hits = new List<(int Score, SearchResult R)>();
        void Consider(string name, string id, string detail, int bonus = 0)
        {
            int i = name.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return;
            int score = (i == 0 ? 0 : 50) + (name.Length - query.Length) - bonus;
            hits.Add((score, new SearchResult(id, name, detail)));
        }
        foreach (var b in SkyEngine.Bodies) Consider(b.Name, b.Id, b.Kind == SkyObjectKind.DwarfPlanet ? "Dwarf planet" : b.Kind.ToString(), 30);
        foreach (var m in SkyEngine.GalileanMoons) Consider(m.Name, m.Id, "Moon of Jupiter", 20);
        foreach (var s in SkyCatalog.Stars)
        {
            if (s.ProperName.Length > 0) Consider(s.ProperName, s.Id, $"Star · mag {s.VMag:F1}", 10);
            if (s.Designation is { } d) Consider(d, s.Id, s.ProperName.Length > 0 ? s.ProperName : $"Star · mag {s.VMag:F1}");
            if (query.StartsWith("HIP", StringComparison.OrdinalIgnoreCase)) Consider($"HIP {s.Hip}", s.Id, s.DisplayName);
        }
        foreach (var m in SkyCatalog.Messier)
        {
            Consider(m.Id, m.Id, m.CommonName.Length > 0 ? m.CommonName : m.TypeName, 15);
            if (m.CommonName.Length > 0) Consider(m.CommonName, m.Id, $"{m.Id} · {m.TypeName}", 5);
        }
        return hits.OrderBy(h => h.Score).Select(h => h.R).DistinctBy(r => r.Id).Take(max).ToList();
    }

    // ---------- events ----------

    /// <summary>Events from 12 h before the current (real or simulated) time to <paramref name="dayCount"/> days ahead.</summary>
    public List<SkyEvent> GetUpcomingEvents(int dayCount = 7)
    {
        DateTime from; GeoLocation where;
        lock (_gate) { from = NowLocked(); where = Where; }
        lock (_gate)
        {
            var key = (From: from.Date, Days: dayCount, Where: where);
            if (_events == null || _eventsKey != key)
            {
                _events = EventEngine.Find(from.Date.AddHours(-12), from.Date.AddDays(dayCount + 1), where);
                _eventsKey = key;
            }
            return _events;
        }
    }

    // ---------- solar system (top-down) ----------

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
