using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Normal Stars, the cubit and passages of the Moon and planets (<see cref="NormalStars"/>, <see cref="CubitMeasure"/>,
/// <see cref="CloseApproaches"/>). Published values: Sachs &amp; Hunger's star places (via Gray 2009 tables 3.1a, 3.2a),
/// Jones's Mars–Spica passage (via Bremner 2025, table 2), the occultations Gonzalez 2017 (arXiv:1705.08946) quotes;
/// contact times are the round-7 harness's. DECISIONS.md, "Close approaches (Normal Stars) (Fable round 7)".
/// </summary>
public class CloseApproachesTests
{
    private readonly ITestOutputHelper _out;
    public CloseApproachesTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Babylon = new(32.55, 44.42, 30);
    private static readonly ApproachOptions Opt = new();
    private static readonly ApproachOptions Geo = new(Topocentric: false);

    private static SkyEngine.SolarSystemBody B(string id) => SkyEngine.Bodies.First(b => b.Id == id);
    private static ApproachTarget N(string ident) => ApproachTarget.For(NormalStars.All.First(s => s.Identification.StartsWith(ident)))!;
    private static List<ApproachTarget> SachsHunger => NormalStars.SachsHunger.Select(s => ApproachTarget.For(s)!).ToList();

    /// <summary>Babylon local mean time on a Julian date (astronomical year).</summary>
    private static SkyTime D(int y, int m, int d, double h = 0) =>
        new(AstroCalendar.UtDays(new CalendarDate(y, m, d, 0, 0, 0, CalendarKind.Julian)) + h / 24 - Babylon.LongitudeDeg / 360);
    private static string L(SkyTime t)
    {
        var c = AstroCalendar.FromUtDays(t.Ut + Babylon.LongitudeDeg / 360, CalendarKind.Julian);
        return $"{c.Year}-{c.Month:00}-{c.Day:00} {c.Hour:00}:{c.Minute:00}";
    }

    // ---------------------------------------------------------------- the list and the cubit

    [Fact]
    public void Normal_star_list()
    {
        Assert.Equal(37, NormalStars.All.Count);
        Assert.Equal(32, NormalStars.SachsHunger.Count);
        Assert.Equal(28, NormalStars.Core.Count);
        Assert.All(NormalStars.All, s => Assert.NotNull(s.Star));
        Assert.Equal(NormalStars.All.Count, NormalStars.All.Select(s => s.Number).Distinct().Count());
        Assert.True(NormalStars.All.Zip(NormalStars.All.Skip(1)).All(p => p.Second.Number > p.First.Number));
        // Rising in longitude at −300, except inside the Cancer (13–16) and Scorpius-head (26–28) groups.
        var t = D(-300, 1, 1);
        var lon = NormalStars.All.ToDictionary(s => s.Number, s => CloseApproaches.EclipticOfDate(s.Star!, t).LonDeg);
        double first = lon[1];
        double Unwrapped(int n) => (lon[n] - first + 360) % 360;
        var nums = NormalStars.All.Select(s => s.Number).ToList();
        for (int i = 1; i < nums.Count; i++)
        {
            int a = nums[i - 1], b = nums[i];
            bool inGroup = (a >= 13 && b <= 16) || (a >= 26 && b <= 28);
            if (!inGroup) Assert.True(Unwrapped(b) > Unwrapped(a), $"#{b} ({lon[b]:F1}) not after #{a} ({lon[a]:F1})");
        }
    }

    [Fact]
    public void Cubit_format()
    {
        Assert.Equal("1 cubit", CubitMeasure.Empirical.Format(2.3));
        Assert.Equal("1 cubit 4 fingers", CubitMeasure.Norm2.Format(2.3));
        Assert.Equal("28 fingers", CubitMeasure.Norm2Half.Format(2.3));
        Assert.Equal("2 cubits", CubitMeasure.Norm2Half.Format(5));
        Assert.Equal("2½ fingers", CubitMeasure.Empirical.Format(0.25));
        Assert.Equal("1½ cubits", CubitMeasure.Empirical.Format(3.45));
        Assert.Equal("less than ¼ finger", CubitMeasure.Empirical.Format(0.02));
        foreach (double d in new[] { 0.02, 0.25, 2.3, 3.45, 5.0 })
            foreach (var c in CubitMeasure.Presets)
                Assert.Equal(c.Format(d), c.Format(-d));
    }

    // ---------------------------------------------------------------- star places and Jones's passage

    [Fact]
    public void Star_places_against_Sachs_and_Hunger()
    {
        // Gray 2009 tables 3.1a and 3.2a (Sachs & Hunger's places, printed to 0.1°), −300 and 0. Within 0.07°: their
        // rounding (0.05°) and the precession models (0.02°); δ Sco at 0 is 0.061° off (214.76 against 214.7, while β Sco
        // beside it agrees to 0.03°): see DECISIONS "Tier 1 tests, Babylonian group". θ Cnc is left out: its printed
        // latitude −0.1 looks like a slip (Hipparcos −0.96).
        var pub = new (string Id, double L300, double B300, double L0, double B0)[]
        {
            ("η Cancri", 93.5, 1.4, 97.6, 1.4), ("γ Cancri", 95.6, 3.0, 99.8, 3.0), ("δ Cancri", 96.7, 0.0, 100.9, 0.0),
            ("β Scorpii", 211.2, 1.3, 215.4, 1.3), ("δ Scorpii", 210.6, -1.7, 214.7, -1.7),
        };
        foreach (var p in pub)
        {
            var s = N(p.Id).Star!;
            var a = CloseApproaches.EclipticOfDate(s, D(-300, 1, 1));
            var b = CloseApproaches.EclipticOfDate(s, D(0, 1, 1));
            _out.WriteLine($"{p.Id}: −300 {a.LonDeg:F2}/{a.LatDeg:F2} (S&H {p.L300}/{p.B300}); 0 {b.LonDeg:F2}/{b.LatDeg:F2} (S&H {p.L0}/{p.B0})");
            Assert.Equal(p.L300, a.LonDeg, 0.07);
            Assert.Equal(p.B300, a.LatDeg, 0.07);
            Assert.Equal(p.L0, b.LonDeg, 0.07);
            Assert.Equal(p.B0, b.LatDeg, 0.07);
        }
    }

    [Fact]
    public void Mars_and_Spica_minus_270_October_22()
    {
        // Jones via Bremner 2025 table 2 (−270 Oct 21): Mars 172.052° / +1.098°, difference −0.264° / 3.005°. Ours,
        // geocentric, at the midnight after the evening of the 21st: Mars 172.065° / +1.099°, −0.262° / 3.006° (± 0.005°).
        var t = D(-270, 10, 22);
        var v = CloseApproaches.At(B("mars"), N("α Virginis"), Babylon, t, Geo);
        var star = CloseApproaches.EclipticOfDate(N("α Virginis").Star!, t);
        _out.WriteLine($"Mars {star.LonDeg + v.DLonDeg:F3}/{star.LatDeg + v.DLatDeg:F3}, dLon {v.DLonDeg:F3} dLat {v.DLatDeg:F3} = {CubitMeasure.Empirical.Format(v.DLatDeg)}");
        Assert.Equal(172.065, star.LonDeg + v.DLonDeg, 0.005);
        Assert.Equal(1.099, star.LatDeg + v.DLatDeg, 0.005);
        Assert.Equal(-0.262, v.DLonDeg, 0.005);
        Assert.Equal(3.006, v.DLatDeg, 0.005);
        Assert.Equal("1½ cubits", CubitMeasure.Norm2.Format(v.DLatDeg));
    }

    // ---------------------------------------------------------------- occultations (Gonzalez 2017)

    private CloseApproach Single(string mover, ApproachTarget target, int y, int m, int d)
    {
        var found = CloseApproaches.Find(B(mover), new[] { target }, Babylon, D(y, m, d, -36), D(y, m, d, 48), Opt);
        foreach (var e in found)
            _out.WriteLine($"{target.Name}: conj {L(e.Time)} dLat {e.DLatDeg:F3} occ {e.Occultation?.Occulted} sep {e.Occultation?.MinSeparationDeg * 60:F1}′ " +
                           $"in {(e.Occultation?.Disappearance is { } a ? L(a.Time) : "-")} out {(e.Occultation?.Reappearance is { } b ? L(b.Time) : "-")}");
        return Assert.Single(found);
    }

    private static void AssertLocal(SkyTime t, int y, int m, int d, int h, int min, double tolMin = 3)
    {
        double want = D(y, m, d, h + min / 60.0).Ut;
        Assert.InRange((t.Ut - want) * 1440, -tolMin, tolMin);
    }

    [Fact]
    public void Moon_occults_Antares_minus_79_September_23()
    {
        var e = Single("moon", N("α Scorpii"), -79, 9, 23);
        Assert.True(e.Occultation!.Occulted);
        AssertLocal(e.Occultation.Disappearance!.Time, -79, 9, 23, 18, 24);
        AssertLocal(e.Occultation.Reappearance!.Time, -79, 9, 23, 19, 24);
    }

    [Theory]
    // Stars: (date, disappearance or reappearance, LMT) from the harness; every one an occultation at Babylon.
    [InlineData("α Scorpii", -111, 6, 28, true, 20, 48)]
    [InlineData("α Scorpii", -283, 2, 22, true, 4, 15)]
    [InlineData("α Leonis", -132, 10, 28, true, 4, 10)]
    [InlineData("α Leonis", -289, 6, 10, true, 21, 18)]
    [InlineData("α Tauri", -328, 9, 30, false, 2, 52)]
    public void Gonzalez_star_occultations(string star, int y, int m, int d, bool disappearance, int h, int min)
    {
        var e = Single("moon", N(star), y, m, d);
        Assert.True(e.Occultation!.Occulted);
        var c = disappearance ? e.Occultation.Disappearance : e.Occultation.Reappearance;
        Assert.NotNull(c);
        var day = AstroCalendar.FromUtDays(c!.Time.Ut + Babylon.LongitudeDeg / 360, CalendarKind.Julian);
        AssertLocal(c.Time, day.Year, day.Month, day.Day, h, min);
        Assert.InRange((c.Time.Ut - D(y, m, d).Ut), -0.5, 1.5);
        if (star == "α Leonis" && y == -132) AssertLocal(e.Occultation.Reappearance!.Time, -132, 10, 28, 5, 31);
    }

    [Theory]
    [InlineData("jupiter", -84, 1, 10, 23, 0)]
    [InlineData("mars", -284, 10, 18, 24, 32)]
    [InlineData("saturn", -289, 6, 11, 22, 11)]
    [InlineData("venus", -124, 9, 4, 7, 39)]
    [InlineData("jupiter", -226, 6, 5, 20, 13)]
    public void Gonzalez_planet_occultations(string planet, int y, int m, int d, int h, int min)
    {
        var e = Single("moon", ApproachTarget.For(B(planet)), y, m, d);
        Assert.True(e.Occultation!.Occulted);
        Assert.InRange((e.Occultation.Disappearance!.Time.Ut - D(y, m, d, h + min / 60.0).Ut) * 1440, -3, 3);
    }

    [Fact]
    public void Saturn_minus_123_January_9_is_a_near_miss()
    {
        // Record: "Saturn entered the southern horn". Ours: the Moon passes 0.8′ north of it (± 0.3′).
        var e = Single("moon", ApproachTarget.For(B("saturn")), -123, 1, 9);
        Assert.False(e.Occultation!.Occulted);
        double miss = e.Occultation.LimbDistanceDeg * 60;
        _out.WriteLine($"limb distance {miss:F2}′");
        Assert.InRange(miss, 0.5, 1.1);
    }

    [Fact]
    public void Regulus_minus_132_night_views()
    {
        // At dawn after the occultation the Moon is 4 fingers behind Regulus (record: 2 fingers behind); before it, in front.
        var e = Single("moon", N("α Leonis"), -132, 10, 28);
        var views = CloseApproaches.NightViews(e, Babylon, Opt);
        foreach (var v in views) _out.WriteLine($"{(v.Evening ? "dusk" : "dawn")} {L(v.Time)} dLon {v.DLonDeg:F2} dLat {v.DLatDeg:F2}");
        var dawn = views.Where(v => !v.Evening && v.Time.Ut > e.Time.Ut).OrderBy(v => v.Time.Ut).First();
        Assert.InRange(dawn.DLonDeg, 0.3, 0.4);
        Assert.All(views.Where(v => v.Evening && v.Time.Ut < e.Time.Ut), v => Assert.True(v.DLonDeg < 0));
    }

    [Fact]
    public void DeltaT_variants_of_the_Antares_occultation()
    {
        var e = Single("moon", N("α Scorpii"), -79, 9, 23);
        double sigma = DeltaT.CautiousSigmaSeconds(e.Time.Ut);
        var vs = CloseApproaches.DeltaTVariants(e, Babylon, Opt, sigma);
        Assert.Equal(2, vs.Count);
        var minus = vs.Single(v => v.ShiftSeconds < 0).Event;
        var plus = vs.Single(v => v.ShiftSeconds > 0).Event;
        double dPlus = (plus.Time.Ut - e.Time.Ut) * 86400, dMinus = (minus.Time.Ut - e.Time.Ut) * 86400;
        _out.WriteLine($"σ {sigma:F0} s: + σ {dPlus:F0} s, − σ {dMinus:F0} s");
        // + σ earlier by σ, − σ later; seen from Babylon the Earth's turn also changes the Moon's parallax, which adds
        // about 22 s here (the check said "within 20 s"; DECISIONS "Tier 1 tests, Babylonian group"). Geocentric: σ exactly.
        Assert.InRange(dPlus, -sigma - 30, -sigma + 30);
        Assert.InRange(dMinus, sigma - 30, sigma + 30);
        var g = CloseApproaches.Find(B("moon"), new[] { N("α Scorpii") }, Babylon, D(-79, 9, 22), D(-79, 9, 25), Geo).Single();
        foreach (var v in CloseApproaches.DeltaTVariants(g, Babylon, Geo, sigma))
            Assert.InRange((v.Event.Time.Ut - g.Time.Ut) * 86400 + v.ShiftSeconds, -1, 1);
        Assert.True(plus.Occultation!.Occulted);
        Assert.True(minus.Occultation!.Occulted);
        Assert.Empty(CloseApproaches.DeltaTVariants(e, Babylon, Opt, 0));
    }

    // ---------------------------------------------------------------- the search

    [Fact]
    public void Find_is_cancellable_and_reports_progress()
    {
        var seen = new List<double>();
        CloseApproaches.Find(B("moon"), SachsHunger, Babylon, D(-300, 1, 1), D(-299, 1, 1), Opt, seen.Add);
        Assert.Equal(1, seen[^1], 1e-9);
        Assert.InRange(seen[0], 0, 0.2);
        Assert.True(seen.Zip(seen.Skip(1)).All(p => p.Second >= p.First));
        using var cts = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            CloseApproaches.Find(B("moon"), SachsHunger, Babylon, D(-300, 1, 1), D(-290, 1, 1), Opt, p => { if (p > 0.2) cts.Cancel(); }, cts.Token));
    }

    [Fact]
    public void Moon_passes_each_star_once_a_month()
    {
        // With no offset limit (the default leaves out passages more than 15° apart in latitude, which drops some of the
        // Moon's passages by α Gem, ε Leo and θ Leo, about 10° north of the ecliptic).
        var found = CloseApproaches.Find(B("moon"), SachsHunger, Babylon, D(-300, 1, 1), D(-290, 1, 1), Opt with { MaxOffsetDeg = 30 });
        foreach (var g in found.GroupBy(e => e.Target.Id))
        {
            var t = g.Select(e => e.Time.Ut).OrderBy(x => x).ToList();
            Assert.InRange(t.Count, 133, 135);
            Assert.True(t.Zip(t.Skip(1)).All(p => p.Second - p.First > 20), $"{g.First().Target.Name}: two passages within 20 days");
        }
        Assert.Equal(32, found.Select(e => e.Target.Id).Distinct().Count());
    }

    [Fact]
    public void Mars_retrograde_loops_give_three_passages()
    {
        var lonMode = CloseApproaches.Find(B("mars"), SachsHunger, Babylon, D(-300, 1, 1), D(-200, 1, 1), Geo);
        int loops = 0;
        foreach (var g in lonMode.GroupBy(e => e.Target.Id))
        {
            // Passages of one star closer than 200 days belong to one loop (otherwise Mars comes round in about 2 years).
            var list = g.OrderBy(e => e.Time.Ut).ToList();
            var cluster = new List<CloseApproach> { list[0] };
            void Close()
            {
                // A loop cut by the ends of the search is not whole.
                if (cluster[0].Time.Ut < D(-300, 1, 1).Ut + 200 || cluster[^1].Time.Ut > D(-200, 1, 1).Ut - 200) return;
                if (cluster.Count is not (1 or 3))
                    foreach (var c in cluster) _out.WriteLine($"{g.First().Target.Name} {L(c.Time)} east {c.Eastward} dLat {c.DLatDeg:F2} mover {c.MoverLonDeg:F3}");
                Assert.True(cluster.Count is 1 or 3, $"{g.First().Target.Name} {L(cluster[0].Time)}: {cluster.Count} passages in one loop");
                if (cluster.Count == 3) { loops++; Assert.Equal(new[] { true, false, true }, cluster.Select(c => c.Eastward)); }
                else Assert.True(cluster[0].Eastward);
            }
            for (int i = 1; i < list.Count; i++)
            {
                if (list[i].Time.Ut - list[i - 1].Time.Ut < 200) { cluster.Add(list[i]); continue; }
                Close();
                cluster = new List<CloseApproach> { list[i] };
            }
            Close();
        }
        _out.WriteLine($"{lonMode.Count} passages, {loops} retrograde loops over a star");
        Assert.True(loops > 5);
        var minSep = CloseApproaches.Find(B("mars"), SachsHunger, Babylon, D(-300, 1, 1), D(-200, 1, 1), Geo with { Mode = ApproachMode.MinimumSeparation });
        Assert.True(minSep.Count >= lonMode.Count, $"least separation {minSep.Count} < longitude {lonMode.Count}");
    }

    /// <summary>A star at Mars's place at <paramref name="t"/>, moved along the J2000 ecliptic by <paramref name="dLonDeg"/>.</summary>
    private static ApproachTarget StarAtMars(AstroTime t, double dLonDeg)
    {
        var v = AE.GeoVector(Body.Mars, t, Aberration.Corrected);
        var ecl = AE.RotateVector(AE.Rotation_EQJ_ECL(), v);
        var s = AE.SphereFromVector(ecl);
        var moved = AE.VectorFromSphere(new Spherical(s.lat, s.lon + dLonDeg, 1), t);
        var eq = AE.EquatorFromVector(AE.RotateVector(AE.Rotation_ECL_EQJ(), moved));
        var star = new CatalogStar(-1, eq.ra * 15, eq.dec, 0, 0, 1, 5, null, "", 0, "", "", "", "");
        return new ApproachTarget("test:mars", "test star", star, null, null);
    }

    // A star just inside a station's turning point is crossed twice within a day (direct, then retrograde, or the
    // reverse); one just beyond it is never reached. Mars, December 2024 – February 2025: the two stations put the coarse
    // scan's function (no annual aberration of the star, ~20″) on either side of the full one, so both branches of
    // the search are used (the case where the coarse one crosses and the full one does not near that bracket was
    // missed until 2026-12-11).
    [Theory]
    [InlineData(PlanetPhase.FirstStation)]
    [InlineData(PlanetPhase.SecondStation)]
    public void Turning_point_between_two_daily_samples(PlanetPhase kind)
    {
        var stations = PlanetPhenomena.Find(Body.Mars, Babylon, new SkyTime(AstroCalendar.UtDays(new CalendarDate(2024, 11, 1, 0, 0, 0, CalendarKind.Gregorian))),
            new SkyTime(AstroCalendar.UtDays(new CalendarDate(2025, 3, 31, 0, 0, 0, CalendarKind.Gregorian))), new PlanetPhenomenaOptions { Rule = PlanetVisibilityRule.ArcusVisionis });
        var st = stations.Single(p => p.Kind == kind).Time;
        double sg = kind == PlanetPhase.FirstStation ? 1 : -1; // a maximum of Mars − star at the first station, a minimum at the second
        var probe = StarAtMars(st.Astro, 0);
        double best = double.MinValue, bestUt = st.Ut;
        for (double u = st.Ut - 1; u <= st.Ut + 1; u += 1.0 / 96)
        {
            double dl = sg * CloseApproaches.At(B("mars"), probe, Babylon, new SkyTime(u), Geo).DLonDeg;
            if (dl > best) { best = dl; bestUt = u; }
        }
        best *= sg;
        _out.WriteLine($"{kind} {st}: turning point {best * 3600:F1}″ from the probe at {new SkyTime(bestUt)}");
        // The search samples daily from its start: start half a day off the turning point, so both crossings (about
        // ±0.2 d from it) fall between the same two samples.
        var a = new SkyTime(bestUt - 10.5);
        var b = new SkyTime(bestUt + 10);
        var inside = StarAtMars(st.Astro, best - sg * 0.0003);
        var two = CloseApproaches.Find(B("mars"), new[] { inside }, Babylon, a, b, Geo);
        foreach (var e in two) _out.WriteLine($"inside: {e.Time} eastward {e.Eastward}");
        Assert.Equal(2, two.Count);
        Assert.InRange(two[1].Time.Ut - two[0].Time.Ut, 0, 1);
        Assert.True(two[0].Time.Ut > bestUt - 0.5 && two[1].Time.Ut < bestUt + 0.5);
        Assert.Equal(kind == PlanetPhase.FirstStation, two[0].Eastward);
        Assert.NotEqual(two[0].Eastward, two[1].Eastward);
        var beyond = StarAtMars(st.Astro, best + sg * 0.0003);
        Assert.Empty(CloseApproaches.Find(B("mars"), new[] { beyond }, Babylon, a, b, Geo));
    }

    [Fact]
    public void Topocentric_or_geocentric()
    {
        static List<(double Dt, double DLat)> Compare(List<CloseApproach> topo, List<CloseApproach> geo) =>
            topo.Select(t => (t, g: geo.Where(g => g.Target.Id == t.Target.Id).OrderBy(g => Math.Abs(g.Time.Ut - t.Time.Ut)).First()))
                .Select(p => (Math.Abs(p.t.Time.Ut - p.g.Time.Ut) * 24, Math.Abs(p.t.DLatDeg - p.g.DLatDeg))).ToList();
        var moon = Compare(CloseApproaches.Find(B("moon"), SachsHunger, Babylon, D(-300, 1, 1), D(-299, 1, 1), Opt),
            CloseApproaches.Find(B("moon"), SachsHunger, Babylon, D(-300, 1, 1), D(-299, 1, 1), Geo));
        double mh = moon.Max(x => x.Dt), ml = moon.Max(x => x.DLat);
        _out.WriteLine($"Moon: up to {mh:F2} h and {ml:F2}°");
        Assert.InRange(mh, 1, 2.5);
        Assert.InRange(ml, 0.5, 1.05);
        var jup = Compare(CloseApproaches.Find(B("jupiter"), SachsHunger, Babylon, D(-300, 1, 1), D(-288, 1, 1), Opt),
            CloseApproaches.Find(B("jupiter"), SachsHunger, Babylon, D(-300, 1, 1), D(-288, 1, 1), Geo));
        double jh = jup.Max(x => x.Dt) * 3600, jl = jup.Max(x => x.DLat);
        _out.WriteLine($"Jupiter: up to {jh:F1} s and {jl:F5}°");
        // Jupiter's parallax is under 2.1″, so the latitude offset moves by under 0.001°; the instant moves by that
        // parallax over Jupiter's motion, minutes near a station (the check said "under 1 s": DECISIONS "Tier 1 tests,
        // Babylonian group").
        Assert.True(jl < 0.001);
        Assert.InRange(jh, 1, 15 * 60);
    }

    [Fact]
    public void Each_mode_meets_its_own_condition()
    {
        var a = D(-300, 1, 1);
        var b = D(-299, 1, 1);
        var targets = SachsHunger;
        foreach (var e in CloseApproaches.Find(B("moon"), targets, Babylon, a, b, Opt with { Mode = ApproachMode.RightAscension }))
            Assert.InRange(e.DRaDeg, -1e-4, 1e-4);
        foreach (var e in CloseApproaches.Find(B("moon"), targets, Babylon, a, b, Opt))
            Assert.InRange(e.DLonDeg, -1e-4, 1e-4);
        foreach (var e in CloseApproaches.Find(B("moon"), targets, Babylon, a, b, Opt with { Mode = ApproachMode.MinimumSeparation }))
        {
            foreach (double dm in new[] { -5.0, 5.0 })
            {
                var v = CloseApproaches.At(B("moon"), e.Target, Babylon, e.Time.AddDays(dm / 1440), Opt);
                Assert.True(e.SeparationDeg <= v.SeparationDeg + 1e-9, $"{e.Target.Name} {L(e.Time)}");
            }
        }
    }

    [Fact]
    public void Degenerate_requests_and_awkward_sites()
    {
        var a = D(-300, 1, 1);
        var b = D(-299, 1, 1);
        Assert.Empty(CloseApproaches.Find(B("mars"), new[] { ApproachTarget.For(B("mars")) }, Babylon, a, b, Opt));
        Assert.Empty(CloseApproaches.Find(B("mars"), Array.Empty<ApproachTarget>(), Babylon, a, b, Opt));
        Assert.Empty(CloseApproaches.Find(B("moon"), SachsHunger, Babylon, b, a, Opt));
        Assert.Empty(CloseApproaches.Find(B("moon"), SachsHunger, Babylon, a, a, Opt));
        foreach (var site in new[] { new GeoLocation(-45, 170, 0), new GeoLocation(89, 0, 0), new GeoLocation(-89, 0, 0) })
        {
            var found = CloseApproaches.Find(B("moon"), SachsHunger.Take(5).ToList(), site, a, a.AddDays(60), Opt);
            Assert.NotEmpty(found);
            foreach (var e in found.Take(3)) CloseApproaches.NightViews(e, site, Opt);
        }
    }
}
