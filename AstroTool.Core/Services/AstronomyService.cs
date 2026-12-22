using AstroTool.Core.Models;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Services;

/// <summary>A search hit: enough to label it and select it.</summary>
public sealed record SearchResult(string Id, string Name, string Detail);

public sealed record PlaybackRange(SkyTime Start, SkyTime End, bool Loop);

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
    private SkyTime _anchorSim = SkyTime.Now;
    private DateTime _anchorReal = DateTime.UtcNow;
    private double _rate = 1;

    private (double FromDay, int Days, GeoLocation Where)? _eventsKey;
    private List<SkyEvent>? _events;
    private (SkyTime At, GeoLocation Where, string Zone)? _pathsKey;
    private List<ScenePath>? _paths;
    private (string Id, SkyTime At, GeoLocation Where)? _trackKey;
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

    /// <summary>
    /// The observer's time zone: the location's own zone if known, else the device's. A place without a zone may
    /// carry "LMT", "LAT" or a typed fixed offset instead (<see cref="LocalTimeZones"/>); a stand-in zone is returned.
    /// </summary>
    public TimeZoneInfo Zone
    {
        get
        {
            var id = Location.TimeZoneId;
            if (LocalTimeZones.Create(id) is { } local) return local;
            if (!string.IsNullOrEmpty(id))
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (Exception) { /* unknown on this platform: fall back */ }
            }
            return TimeZoneInfo.Local;
        }
    }

    /// <summary>
    /// ΔT model for every calculation (process-wide, see <see cref="DeltaT"/>). Changing it drops cached events and
    /// paths, which were computed with the old model.
    /// </summary>
    public DeltaTModel DeltaTModel
    {
        get => DeltaT.Model;
        set
        {
            lock (_gate)
            {
                if (DeltaT.Model == value) return;
                DeltaT.Model = value;
                Invalidate();
                _archaeo = null; _archaeoKey = null;
            }
            Changed?.Invoke();
        }
    }

    /// <summary>Calendar used to show and enter dates (Auto = Julian before 1582-10-15).</summary>
    public CalendarKind Calendar { get; set; } = CalendarKind.Auto;

    /// <summary>
    /// The observer's wall clock (zone where known, local mean time for historical dates; a place without a zone can
    /// keep local mean time, sundial time or a typed fixed offset at all dates, see <see cref="LocalTimeZones"/>).
    /// </summary>
    public ObserverClock Clock
    {
        get { var loc = Location; return new ObserverClock(Zone, loc.Longitude, Calendar, LocalTimeZones.KindOf(loc.TimeZoneId)); }
    }

    /// <summary>The simulated (or live) instant, at any epoch.</summary>
    public SkyTime Now
    {
        get { lock (_gate) return NowLocked(); }
    }

    /// <summary>The current instant as a DateTime, for years 1–9999 (clamped outside that range).</summary>
    public DateTime CurrentTime
    {
        get
        {
            var t = Now;
            return t.Utc ?? (t.Ut < 0 ? DateTime.MinValue : DateTime.MaxValue);
        }
    }

    private SkyTime NowLocked() => _live
        ? SkyTime.Now
        : _anchorSim.AddSeconds((DateTime.UtcNow - _anchorReal).TotalSeconds * _rate);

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
        lock (_gate) { _live = true; _rate = 1; _anchorReal = DateTime.UtcNow; _anchorSim = SkyTime.FromUtc(_anchorReal); Invalidate(); }
        Changed?.Invoke();
    }

    /// <summary>Jump to an instant; the clock keeps its current rate (live becomes running at 1x from there).</summary>
    public void SetSimulatedTime(SkyTime when)
    {
        lock (_gate)
        {
            if (_live) _rate = 1;
            _live = false;
            _anchorSim = when;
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

    public void AdvanceTime(TimeSpan delta) => SetSimulatedTime(Now.AddSeconds(delta.TotalSeconds));

    /// <summary>Optional playback range: the clock loops (or stops) at its end.</summary>
    public PlaybackRange? Range { get { lock (_gate) return _range; } }
    private PlaybackRange? _range;

    /// <summary>Animate from <paramref name="startUtc"/> to <paramref name="endUtc"/> at <paramref name="rate"/>.</summary>
    public void PlayRange(SkyTime startUtc, SkyTime endUtc, double rate, bool loop)
    {
        if (endUtc < startUtc) (startUtc, endUtc) = (endUtc, startUtc);
        lock (_gate) _range = new PlaybackRange(startUtc, endUtc, loop);
        SetSimulatedTime(rate >= 0 ? startUtc : endUtc);
        SetRate(rate);
    }

    public void StopRange() { lock (_gate) _range = null; Changed?.Invoke(); }

    /// <summary>Call from the UI tick: wraps or stops the clock at the ends of the playback range.</summary>
    public bool TickRange()
    {
        PlaybackRange? r; SkyTime now; double rate;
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

    private void Invalidate() { _events = null; _eventsKey = null; _paths = null; _pathsKey = null; _track = null; _trackKey = null; _spreads = null; _spreadsKey = null; }

    // ---------- scene ----------

    public SceneCatalog BuildCatalog() => SkyScene.BuildCatalog(Now);

    /// <summary>The naked-eye part of the catalogue at the clock's epoch; the rest follows with
    /// <see cref="SkyScene.BuildCatalogDeep"/> and <see cref="SkyScene.BuildCatalogRest"/> at the returned part's epoch.</summary>
    public SceneCatalogPart BuildCatalogHead() => SkyScene.BuildCatalogHead(SkyScene.CatalogEpoch(Now));

    /// <summary>One render update. <paramref name="trackId"/> adds that body's path against the stars.</summary>
    private HorizonProfile? _horizon;

    /// <summary>Measured horizon for the current location (null = flat). Set by the app from saved profiles.</summary>
    public HorizonProfile? Horizon
    {
        get { lock (_gate) return _horizon; }
        set { lock (_gate) { _horizon = value; _archaeo = null; _archaeoKey = null; _mine = null; _mineKey = null; } Changed?.Invoke(); }
    }

    private (double Year, GeoLocation Where)? _archaeoKey;
    private List<ScenePath>? _archaeo;
    private (GeoLocation Where, string Sig, double Year)? _mineKey;
    private List<SceneUserLine>? _mine;
    // Kept between frames so an unchanged part is the same object, which lets the page skip re-sending it.
    private HorizonProfile? _sampledFrom;
    private double[]? _sampled, _sampledErr;
    private (GeoLocation Where, long Day)? _extinctionKey;
    private double[]? _extinction;

    /// <summary>One render update. <paramref name="myLines"/>: the user's own lines to draw (null = that layer is off).</summary>
    private (SkyTime At, GeoLocation Where, DeltaTModel Model)? _spreadsKey;
    private List<BodySpread>? _spreads;

    /// <param name="deltaTSpread">Layers › ΔT uncertainty: add the ΔT ± σ arcs (<see cref="DeltaTSpread.ForSky"/>) for
    /// dates before <see cref="DeltaTSpread.ShownBeforeYear"/>.</param>
    public SceneFrame BuildFrame(string? trackId = null, double updateSeconds = 1, bool archaeo = false,
        IReadOnlyList<SkyLine>? myLines = null, bool deltaTSpread = false)
    {
        SkyTime now; double rate; GeoLocation where; ObserverLocation loc;
        lock (_gate) { now = NowLocked(); rate = _live ? 1 : _rate; where = Where; loc = _location; }
        var clock = Clock;
        string zoneKey = clock.Offset(now).Label + clock.Calendar;

        double dt1 = Math.Max(60, Math.Abs(rate) * updateSeconds * 1.5);
        var m0 = SkyScene.HorizonMatrix(now, where);
        var m1 = SkyScene.HorizonMatrix(now.AddSeconds(dt1 * (rate < 0 ? -1 : 1)), where);
        var bodies = SkyScene.Bodies(now, where);
        var sunHor = SunAltitude(now, where);

        List<ScenePath> paths;
        ScenePath? track = null;
        lock (_gate)
        {
            if (_paths == null || _pathsKey is not { } pk || pk.Where != where || pk.Zone != zoneKey
                || Math.Abs(now - pk.At) * 1440 > 20)
            {
                _paths = SkyScene.DailyPaths(now, where, clock);
                _pathsKey = (now, where, zoneKey);
            }
            paths = _paths;
            if (trackId != null)
            {
                if (_track == null || _trackKey is not { } tk || tk.Id != trackId || tk.Where != where
                    || Math.Abs(now - tk.At) * 24 > 6)
                {
                    _track = SkyScene.Track(trackId, now, where, clock);
                    _trackKey = (trackId, now, where);
                }
                track = _track;
            }
        }
        List<ScenePath>? lines = null;
        if (archaeo)
        {
            lock (_gate)
            {
                if (_archaeo == null || _archaeoKey is not { } ak || ak.Where != where || Math.Abs(ak.Year - now.Year) > 1)
                {
                    _archaeo = Sky.Archaeo.Lines(now, where, _horizon);
                    _archaeoKey = (now.Year, where);
                }
                lines = _archaeo;
            }
        }
        List<SceneUserLine>? mine = null;
        if (myLines != null)
        {
            // A declination circle in the horizon frame depends only on the latitude (it is fixed on the equator of
            // date; the stars precess past it), so the lines are rebuilt only when the place, skyline or list changes,
            // or the year moves by more than one (the astronomical qiblas follow the obliquity and Canopus).
            string sig = SkyLines.Signature(myLines);
            lock (_gate)
            {
                if (_mine == null || _mineKey is not { } mk || mk.Where != where || mk.Sig != sig || Math.Abs(mk.Year - now.Year) > 1)
                {
                    _mine = SkyLines.Build(myLines, where, _horizon, now);
                    _mineKey = (where, sig, now.Year);
                }
                mine = _mine;
            }
        }
        List<SceneSmear>? smear = null;
        if (deltaTSpread && DeltaTSpread.IsDeepTime(now))
        {
            // The arcs' shape about the body changes over hours: recomputed after 10 minutes of sky time, a move or a
            // change of ΔT model, and moved onto the body's current place every update.
            List<BodySpread> spreads;
            var model = DeltaT.Current;
            lock (_gate)
            {
                if (_spreads == null || _spreadsKey is not { } sk || sk.Where != where || sk.Model != model || Math.Abs(now - sk.At) * 1440 > 10)
                {
                    _spreads = DeltaTSpread.ForSky(now, where);
                    _spreadsKey = (now, where, model);
                }
                spreads = _spreads;
            }
            if (spreads.Count > 0) smear = SkyScene.Smears(spreads, bodies);
        }
        long t = now.UnixMilliseconds;
        double[]? sampled, sampledErr, extinction;
        lock (_gate)
        {
            if (!ReferenceEquals(_sampledFrom, _horizon) || (_horizon != null && _sampled == null))
            {
                _sampledFrom = _horizon;
                _sampled = _horizon?.Sampled();
                _sampledErr = _horizon?.SampledUncertainty();
            }
            sampled = _sampled;
            sampledErr = _sampledErr;
            // Extinction depends on the site and (through the Sun's right ascension) the season: once a day is enough.
            long day = (long)Math.Floor(now.UnixMilliseconds / 86_400_000.0);
            if (_extinction == null || _extinctionKey is not { } ek || ek.Where != where || ek.Day != day)
            {
                _extinction = SkyScene.ExtinctionByAltitude(now, where);
                _extinctionKey = (where, day);
            }
            extinction = _extinction;
        }
        return new SceneFrame(t, rate, m0, m1, dt1 * (rate < 0 ? -1 : 1), loc.Latitude, loc.Longitude, sunHor, bodies, paths, track, lines,
            sampled, SkyScene.EclipticPole(now), extinction, null, SkyScene.TrueOfDate(now), SkyScene.EpochYear(now), TrueOfDate: true, MyLines: mine, HorizonErr: sampledErr, Smear: smear);
    }

    private static double SunAltitude(SkyTime utc, GeoLocation where)
    {
        var time = utc.Astro;
        var obs = new Observer(where.LatitudeDeg, where.LongitudeDeg, where.HeightM);
        var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude;
    }

    public ObjectInfo? Describe(string id) => ObjectDescriber.Describe(id, Now, Where, Clock);

    /// <summary>Name search over planets, moons, named and designated stars, and Messier objects.</summary>
    public List<SearchResult> Search(string query, int max = 12)
    {
        query = query.Trim();
        if (query.Length == 0) return new();
        var hits = new List<(int Score, SearchResult R)>();
        // "xi UMa", "alf CMa", "gamma1 Vel": the spelled-out letter (or the IAU three-letter form) as the Greek one.
        string? greek = WithGreekLetter(query);
        void Consider(string name, string id, string detail, int bonus = 0)
        {
            int i = name.IndexOf(query, StringComparison.OrdinalIgnoreCase);
            if (i < 0 && greek != null) i = name.IndexOf(greek, StringComparison.OrdinalIgnoreCase);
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
            // Variable stars by their GCVS name ("R Leo", "Mira" is the proper name of ο Cet), unless that is the Bayer one.
            if (s.VariableName is { } v && v != s.Designation) Consider(v, s.Id, $"Variable star · mag {s.VMag:F1}");
            if (s.HasHip && query.StartsWith("HIP", StringComparison.OrdinalIgnoreCase)) Consider($"HIP {s.Hip}", s.Id, s.DisplayName);
            // The few bright stars that are not in Hipparcos are known by their HD number (or Tycho-2 name, below).
            if (!s.HasHip && s.Hd > 0 && query.StartsWith("HD", StringComparison.OrdinalIgnoreCase)) Consider($"HD {s.Hd}", s.Id, $"Star · mag {s.VMag:F1}");
        }
        // A Tycho-2 name typed in full: a bright star of the main list that goes by that name, else the sky view
        // looks the star up in its faint-star file when it is chosen.
        if (FaintStars.TryParse(query, out int t1, out int t2, out int t3))
        {
            var listed = t1 is > 0 and < 16384 && t2 is > 0 and < 16384 && t3 is >= 1 and <= 4
                ? SkyCatalog.Star("hip:" + CatalogStar.PackTycho(t1, t2, t3).ToString(System.Globalization.CultureInfo.InvariantCulture)) : null;
            hits.Add(listed is not null
                ? (0, new SearchResult(listed.Id, listed.TychoName!, $"{listed.DisplayName} · mag {listed.VMag:F1}"))
                : (0, new SearchResult(FaintStars.IdOf(t1, t2, t3), $"TYC {t1}-{t2}-{t3}", "Tycho-2 star, if listed (to magnitude 10)")));
        }
        foreach (var m in SkyCatalog.DeepSkyObjects)
        {
            bool messier = m.IsMessier;
            Consider(m.Id, m.Id, m.CommonName.Length > 0 ? m.CommonName : m.TypeName, messier ? 15 : 0);
            if (m.Ngc.Length > 0) Consider(m.Ngc, m.Id, $"{m.Id} · {m.TypeName}");
            if (m.CommonName.Length > 0) Consider(m.CommonName, m.Id, $"{m.Id} · {m.TypeName}", messier ? 5 : 0);
        }
        // Famous deep pictures (the "Famous deep looks" layer), found whether or not the layer is on.
        // A picture is preferred only when its name starts with what was typed ("Roman Orion", "HUDF"): typed as part of
        // a name ("Orion Nebula" in "Roman: Orion Nebula") it is listed after the object itself (M42, "Great Orion Nebula").
        foreach (var l in FamousDeepLooks.All)
        {
            Consider(l.Name, l.Id, $"Famous picture · {l.Year} · {l.Telescope}", l.Name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 12 : 0);
            foreach (var a in l.Aliases) Consider(a, l.Id, $"{l.Name} · {l.Year}", a.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 6 : 0);
        }
        return hits.OrderBy(h => h.Score).Select(h => h.R).DistinctBy(r => r.Id).Take(max).ToList();
    }

    private static readonly Dictionary<string, string> GreekLetters = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alpha"] = "α", ["beta"] = "β", ["gamma"] = "γ", ["delta"] = "δ", ["epsilon"] = "ε", ["zeta"] = "ζ", ["eta"] = "η",
        ["theta"] = "θ", ["iota"] = "ι", ["kappa"] = "κ", ["lambda"] = "λ", ["mu"] = "μ", ["nu"] = "ν", ["xi"] = "ξ",
        ["omicron"] = "ο", ["pi"] = "π", ["rho"] = "ρ", ["sigma"] = "σ", ["tau"] = "τ", ["upsilon"] = "υ", ["phi"] = "φ",
        ["chi"] = "χ", ["psi"] = "ψ", ["omega"] = "ω",
        // IAU / SIMBAD three-letter forms (those that differ from the names above).
        ["alf"] = "α", ["bet"] = "β", ["gam"] = "γ", ["del"] = "δ", ["eps"] = "ε", ["zet"] = "ζ", ["tet"] = "θ",
        ["iot"] = "ι", ["kap"] = "κ", ["lam"] = "λ", ["ksi"] = "ξ", ["omi"] = "ο", ["sig"] = "σ", ["ups"] = "υ", ["ome"] = "ω",
    };

    /// <summary>
    /// The query with a leading spelled-out Greek letter replaced by the letter ("xi UMa" → "ξ UMa", "gamma1 Vel" →
    /// "γ1 Vel", "alf CMa" → "α CMa"); null when it does not start with one followed by a space.
    /// </summary>
    public static string? WithGreekLetter(string query)
    {
        int sp = query.IndexOf(' ');
        if (sp <= 0) return null;
        string word = query[..sp], digits = "";
        int d = word.Length;
        while (d > 0 && char.IsAsciiDigit(word[d - 1])) d--;
        if (d < word.Length) { digits = word[d..]; word = word[..d]; }
        return GreekLetters.TryGetValue(word, out var g) ? g + digits + query[sp..] : null;
    }

    // ---------- events ----------

    /// <summary>Events from 12 h before the current (real or simulated) time to <paramref name="dayCount"/> days ahead.</summary>
    public List<SkyEvent> GetUpcomingEvents(int dayCount = 7)
    {
        SkyTime from; GeoLocation where;
        lock (_gate) { from = NowLocked(); where = Where; }
        lock (_gate)
        {
            double day = Math.Floor(from.Ut - 0.5) + 0.5; // UT midnight
            var key = (FromDay: day, Days: dayCount, Where: where);
            if (_events == null || _eventsKey != key)
            {
                _events = EventEngine.Find(new SkyTime(day - 0.5), new SkyTime(day + dayCount + 1), where);
                _eventsKey = key;
            }
            return _events;
        }
    }

    // ---------- solar system (top-down) ----------

    private SkyTime? _orbitsAt;
    private List<SystemOrbit>? _orbits;

    /// <summary>Heliocentric frame for the solar-system view; orbits included when first asked or after a big time jump.</summary>
    public SystemFrame BuildSystemFrame(bool forceOrbits = false)
    {
        var now = Now;
        List<SystemOrbit>? orbits = null;
        lock (_gate)
        {
            if (forceOrbits || _orbits == null || _orbitsAt is not { } at || Math.Abs(now - at) > 365)
            {
                _orbits = SystemScene.Orbits(now);
                _orbitsAt = now;
                orbits = _orbits;
            }
        }
        return new SystemFrame(now.UnixMilliseconds, SystemScene.Bodies(now), orbits ?? (forceOrbits ? _orbits : null),
            SystemScene.MoonOrbits(now), SystemScene.EquinoxOfDate(now));
    }
}
