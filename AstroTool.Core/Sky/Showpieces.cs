using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>The least equipment that shows a showpiece well.</summary>
public enum ShowpieceEquipment { Eye, Binoculars, SmallScope, LargeScope }

/// <summary>
/// A telescope target from Data/showpieces.csv: a famous deep-sky object, double or variable star with a short
/// observing note. <see cref="Id"/> is the app's own id (deep-sky id as in <see cref="SkyCatalog.DeepSky"/>, or "hip:N").
/// </summary>
public sealed record Showpiece(string Id, string Name, string Category, ShowpieceEquipment Equipment, string Note)
{
    public bool IsStar => Id.StartsWith("hip:", StringComparison.Ordinal);

    /// <summary>"M1 Crab Nebula", "NGC 891", "Large Magellanic Cloud", "Albireo (β Cyg)".</summary>
    public string Title =>
        Name.Length == 0 ? Id :
        IsStar || !(Id.StartsWith("NGC ") || Id.StartsWith("IC ") || (Id.Length > 1 && Id[0] == 'M' && char.IsDigit(Id[1]))) ? Name :
        $"{Id} {Name}";

    public string CategoryName => Showpieces.CategoryName(Category);

    public string EquipmentName => Showpieces.EquipmentName(Equipment);
}

/// <summary>When it is dark enough to observe: the coming (or current) night for one place.</summary>
/// <param name="SunLimitDeg">The Sun's altitude (geometric, centre) the window keeps below: −12, −6 or 0; NaN when the Sun never sets.</param>
/// <param name="DarkNow">The window has already begun (it starts at the instant it was computed for).</param>
/// <param name="Note">Empty for an ordinary night; otherwise says which fallback was used and why.</param>
public sealed record DarkWindow(SkyTime Start, SkyTime End, double SunLimitDeg, bool DarkNow, string Note);

/// <summary>One showpiece over the dark window: altitudes are apparent (with refraction), in degrees.</summary>
public sealed record ShowpieceSight(Showpiece Item, double AltitudeNowDeg, double MaxAltitudeDeg, SkyTime BestTime)
{
    public bool UpNow => AltitudeNowDeg > 0;

    /// <summary>Reaches <see cref="Showpieces.UsefulAltitudeDeg"/> during the dark window.</summary>
    public bool UsefulTonight => MaxAltitudeDeg >= Showpieces.UsefulAltitudeDeg;
}

/// <summary>Every showpiece for one place and night, best first (see <see cref="Showpieces.Tonight"/>).</summary>
public sealed record ShowpieceNight(SkyTime ComputedAt, GeoLocation Where, DarkWindow Window, IReadOnlyList<ShowpieceSight> Items);

/// <summary>The showpieces list and what of it is up tonight.</summary>
public static class Showpieces
{
    /// <summary>Objects that never climb this high in the dark window go to the bottom of the list (and hide behind "show all").</summary>
    public const double UsefulAltitudeDeg = 10;

    public static readonly IReadOnlyList<(string Key, string Name)> Categories = new[]
    {
        ("galaxy", "Galaxies"), ("globular", "Globular clusters"), ("open", "Open clusters"), ("nebula", "Nebulae"),
        ("planetary", "Planetary nebulae"), ("double", "Double stars"), ("variable", "Variable stars"), ("other", "Other"),
    };

    public static string CategoryName(string key) => key switch
    {
        "galaxy" => "Galaxy", "globular" => "Globular cluster", "open" => "Open cluster", "nebula" => "Nebula",
        "planetary" => "Planetary nebula", "double" => "Double star", "variable" => "Variable star",
        "other" => "Asterism or star cloud", _ => key,
    };

    public static string EquipmentName(ShowpieceEquipment e) => e switch
    {
        ShowpieceEquipment.Eye => "Naked eye",
        ShowpieceEquipment.Binoculars => "Binoculars",
        ShowpieceEquipment.SmallScope => "Small telescope (70–100 mm)",
        _ => "Larger telescope (150 mm or more)",
    };

    private static readonly Lazy<IReadOnlyList<Showpiece>> _all = new(Load);
    private static readonly Lazy<Dictionary<string, Showpiece>> _byId = new(() =>
        All.ToDictionary(s => s.Id, StringComparer.OrdinalIgnoreCase));

    /// <summary>Every showpiece, in file order (Messier objects, other deep sky, double stars, variable stars).</summary>
    public static IReadOnlyList<Showpiece> All => _all.Value;

    /// <summary>The showpiece with this id ("M31", "NGC 224" and "hip:95947" style ids), or null.</summary>
    public static Showpiece? Find(string id)
    {
        if (_byId.Value.TryGetValue(id, out var s)) return s;
        return SkyCatalog.DeepSky(id) is { } d && _byId.Value.TryGetValue(d.Id, out s) ? s : null;
    }

    private static IReadOnlyList<Showpiece> Load()
    {
        var list = new List<Showpiece>();
        foreach (var c in SkyCatalog.ReadCsv("showpieces.csv"))
        {
            if (c.Length < 5) continue;
            // id,name,category,equipment,note. Deep-sky ids are stored as the catalogue's own id (the Messier number
            // when there is one); a star is checked when it is first placed, so loading does not read the star file.
            string id = c[0].StartsWith("hip:", StringComparison.Ordinal) ? c[0] : SkyCatalog.DeepSky(c[0])?.Id ?? "";
            if (id.Length == 0) continue;
            var eq = c[3] switch
            {
                "eye" => ShowpieceEquipment.Eye, "binoculars" => ShowpieceEquipment.Binoculars,
                "small" => ShowpieceEquipment.SmallScope, _ => ShowpieceEquipment.LargeScope,
            };
            list.Add(new Showpiece(id, c[1], c[2], eq, c[4]));
        }
        return list;
    }

    // ---------- tonight ----------

    private const double SunStepDays = 10.0 / 1440;
    private const int SamplesPerDay = 144;

    /// <summary>
    /// The dark window for <paramref name="now"/>: while the Sun is below −12°. Already dark: from now until the Sun
    /// rises above −12°. Daytime or twilight: the next such stretch within 24 hours. With no −12° darkness in that
    /// time (high latitudes in summer) the limit falls to −6°, then to the horizon; with the Sun up all day the window
    /// is 6 hours around its lowest point. A window is never longer than 24 hours (polar night).
    /// </summary>
    public static DarkWindow FindDarkWindow(SkyTime now, GeoLocation where)
    {
        var obs = where.ToObserver();
        int n = 2 * SamplesPerDay + 1;
        var alt = new double[n];
        for (int i = 0; i < n; i++) alt[i] = SunAltitude(now.AddDays(i * SunStepDays), obs);

        foreach (double limit in new[] { -12.0, -6.0, 0.0 })
        {
            int s = -1;
            for (int i = 0; i <= SamplesPerDay; i++) if (alt[i] < limit) { s = i; break; }
            if (s < 0) continue;
            var start = s == 0 ? now : Crossing(now, s - 1, limit, obs);
            int e = -1;
            for (int j = s + 1; j < n && j <= s + SamplesPerDay; j++) if (alt[j] >= limit) { e = j; break; }
            var end = e < 0 ? start.AddDays(1) : Crossing(now, e - 1, limit, obs);
            string note = limit switch
            {
                -12.0 when e < 0 => "Dark for more than a day (polar night): the list covers the next 24 hours.",
                -12.0 => "",
                -6.0 => "No full darkness tonight: the Sun stays above −12°, so the window is while it is below −6°.",
                _ => "Only twilight tonight: the Sun stays above −6°, so the window is while it is below the horizon.",
            };
            return new DarkWindow(start, end, limit, s == 0, note);
        }

        // Midnight sun: no night at all. Use the 6 hours around the Sun's lowest point in the coming day.
        int low = 0;
        for (int i = 1; i <= SamplesPerDay; i++) if (alt[i] < alt[low]) low = i;
        var centre = now.AddDays(low * SunStepDays);
        var from = centre.AddHours(-3) < now ? now : centre.AddHours(-3);
        return new DarkWindow(from, centre.AddHours(3), double.NaN, from == now,
            "No night: the Sun stays above the horizon all day. The window is the 6 hours around its lowest point.");
    }

    /// <summary>The instant between samples <paramref name="i"/> and i+1 where the Sun crosses <paramref name="limit"/> (bisection, to ~10 s).</summary>
    private static SkyTime Crossing(SkyTime t0, int i, double limit, Observer obs)
    {
        double a = t0.Ut + i * SunStepDays, b = a + SunStepDays;
        bool aBelow = SunAltitude(new SkyTime(a), obs) < limit;
        for (int k = 0; k < 6; k++)
        {
            double m = (a + b) / 2;
            if ((SunAltitude(new SkyTime(m), obs) < limit) == aBelow) a = m; else b = m;
        }
        return new SkyTime((a + b) / 2);
    }

    /// <summary>Geometric altitude of the Sun's centre, as the twilight definitions use.</summary>
    private static double SunAltitude(SkyTime t, Observer obs)
    {
        var time = t.Astro;
        var eq = AE.Equator(Body.Sun, time, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(time, obs, eq.ra, eq.dec, Refraction.None).altitude;
    }

    /// <summary>
    /// Every showpiece for the dark window of <paramref name="now"/> (<see cref="FindDarkWindow"/>): altitude now,
    /// highest altitude in the window and when, sampled every <paramref name="stepMinutes"/> minutes plus the window's
    /// ends. Best first: those reaching <see cref="UsefulAltitudeDeg"/> by highest altitude, then the rest. About
    /// 30,000 positions for a long night: call it off the UI thread.
    /// </summary>
    public static ShowpieceNight Tonight(SkyTime now, GeoLocation where, double stepMinutes = 10, CancellationToken ct = default)
    {
        var window = FindDarkWindow(now, where);
        var times = new List<SkyTime>();
        for (var t = window.Start; t < window.End; t = t.AddMinutes(stepMinutes)) times.Add(t);
        times.Add(window.End);
        var projectors = times.Select(t => new SkyEngine.StarProjector(t, where)).ToArray();
        var atNow = new SkyEngine.StarProjector(now, where);

        var items = new List<ShowpieceSight>(All.Count);
        foreach (var s in All)
        {
            ct.ThrowIfCancellationRequested();
            if (Position(s) is not { } p) continue;
            double max = double.NegativeInfinity;
            int best = 0;
            for (int k = 0; k < projectors.Length; k++)
            {
                double a = projectors[k].Altitude(p.RaHours, p.DecDeg, p.PmRa, p.PmDec, p.Plx, p.Rv);
                if (a > max) { max = a; best = k; }
            }
            items.Add(new ShowpieceSight(s, atNow.Altitude(p.RaHours, p.DecDeg, p.PmRa, p.PmDec, p.Plx, p.Rv), max, times[best]));
        }
        var ordered = items.OrderByDescending(i => i.UsefulTonight).ThenByDescending(i => i.MaxAltitudeDeg).ToList();
        return new ShowpieceNight(now, where, window, ordered);
    }

    /// <summary>J2000 position (with proper motion, parallax and radial velocity for stars), or null if the id is not in the catalogue.</summary>
    private static (double RaHours, double DecDeg, double PmRa, double PmDec, double Plx, double Rv)? Position(Showpiece s)
    {
        if (s.IsStar)
            return SkyCatalog.Star(s.Id) is { } star ? (star.RaDeg / 15, star.DecDeg, star.PmRaMas, star.PmDecMas, star.ParallaxMas, star.RadialVelocityKms ?? 0) : null;
        return SkyCatalog.DeepSky(s.Id) is { } d ? (d.RaDeg / 15, d.DecDeg, 0, 0, 0, 0) : null;
    }
}
