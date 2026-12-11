using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Which instant counts as "the passage".</summary>
public enum ApproachMode
{
    /// <summary>Equal ecliptic longitude of date: the Diaries' "passed" as modern studies compute it (Jones 2004).</summary>
    EclipticLongitude,
    /// <summary>Equal right ascension of date: the almanac "conjunction in right ascension".</summary>
    RightAscension,
    /// <summary>Least angular separation (an appulse).</summary>
    MinimumSeparation,
}

/// <summary>What a body passes: a catalogue star (perhaps a Normal Star) or another body.</summary>
public sealed record ApproachTarget(string Id, string Name, CatalogStar? Star, SkyEngine.SolarSystemBody? Body, NormalStar? Normal)
{
    public static ApproachTarget For(CatalogStar s) => new(s.Id, s.Designation ?? s.DisplayName, s, null, NormalStars.ByHip(s.Hip));

    public static ApproachTarget? For(NormalStar n) =>
        n.Star is { } s ? new ApproachTarget(s.Id, ShortName(n), s, null, n) : null;

    public static ApproachTarget For(SkyEngine.SolarSystemBody b) => new(b.Id, b.Name, null, b, null);

    /// <summary>"β Gem" from "β Geminorum"; a group keeps its first star.</summary>
    private static string ShortName(NormalStar n) => n.Star?.Designation ?? n.Identification;
}

/// <param name="Mode">Which instant is the passage.</param>
/// <param name="Topocentric">True: the mover (and a planet target) as seen from the site, which matters for the Moon
/// (parallax up to 1°). False: from the Earth's centre, as most published tables of planetary passages are.</param>
/// <param name="MaxOffsetDeg">Leave out passages further apart than this (latitude or declination difference at the
/// conjunction, or the least separation).</param>
/// <param name="SunAltitudeLimitDeg">"Night" means the Sun below this altitude (negative).</param>
public sealed record ApproachOptions(ApproachMode Mode = ApproachMode.EclipticLongitude, bool Topocentric = true,
    double MaxOffsetDeg = 15, double SunAltitudeLimitDeg = -6);

/// <summary>One contact of a lunar occultation at the site.</summary>
public sealed record OccultationContact(SkyTime Time, double MoonAltDeg, double SunAltDeg, bool Visible);

/// <summary>
/// The Moon's closest topocentric approach to the target around a passage, and the occultation if its limb reaches it.
/// The Moon is a sphere of mean radius (1737.4 km); the target is a point.
/// </summary>
public sealed record LunarOccultation(bool Occulted, SkyTime Closest, double MinSeparationDeg, double MoonSemiDiameterDeg,
    OccultationContact? Disappearance, OccultationContact? Reappearance)
{
    /// <summary>Distance of the target from the Moon's limb at closest approach, degrees; negative inside the disc.</summary>
    public double LimbDistanceDeg => MinSeparationDeg - MoonSemiDiameterDeg;
}

/// <summary>
/// One passage. Differences are mover minus target on the mean ecliptic and equator of date: <see cref="DLatDeg"/> &gt; 0
/// is "above" (north), <see cref="DLonDeg"/> &gt; 0 is "behind" (east, later in the daily rotation), &lt; 0 "in front".
/// Altitudes are apparent (standard refraction) at the site, the Moon's as seen from the site.
/// </summary>
public sealed record CloseApproach(
    SkyTime Time, SkyEngine.SolarSystemBody Mover, ApproachTarget Target, ApproachMode Mode, bool Topocentric,
    double DLonDeg, double DLatDeg, double DRaDeg, double DDecDeg, double SeparationDeg,
    bool Eastward,
    double MoverLonDeg, double MoverLatDeg, double TargetLonDeg, double TargetLatDeg,
    double MoverAltDeg, double TargetAltDeg, double SunAltDeg, bool Visible,
    double ElongationDeg,
    LunarOccultation? Occultation)
{
    /// <summary>The offset that goes with the mode: latitude, declination, or the separation itself.</summary>
    public double OffsetDeg => Mode switch
    {
        ApproachMode.EclipticLongitude => DLatDeg,
        ApproachMode.RightAscension => DDecDeg,
        _ => SeparationDeg,
    };
}

/// <summary>The relative position at a twilight instant near a passage: what an observer could have noted that night.</summary>
/// <param name="DRaDeg">Difference in right ascension as an arc on the sky (× cos declination), east positive.</param>
/// <param name="DDecDeg">Difference in declination.</param>
public sealed record NightView(SkyTime Time, bool Evening, double DLonDeg, double DLatDeg, double SeparationDeg,
    double MoverAltDeg, double TargetAltDeg, double DRaDeg, double DDecDeg)
{
    public bool BothUp => MoverAltDeg > 0 && TargetAltDeg > 0;
}

/// <summary>The same passage with ΔT shifted by <see cref="ShiftSeconds"/>.</summary>
public sealed record ApproachVariant(double ShiftSeconds, CloseApproach Event);

/// <summary>
/// Passages of the Moon or a planet by stars and by each other: the instant of conjunction in ecliptic longitude (or
/// right ascension, or least separation), the offsets then, whether it could be seen from a site, and for the Moon the
/// occultation. Made for checking the Babylonian Astronomical Diaries, which place the Moon and planets "above",
/// "below", "in front of" or "behind" a Normal Star in cubits and fingers (<see cref="NormalStars"/>,
/// <see cref="CubitMeasure"/>).
/// <para>Places: the engine's apparent geocentric vectors (light-time and aberration; JPL DE441 corrections) and
/// catalogue stars with full space motion and annual aberration, both projected on the mean ecliptic and equator of
/// date (Vondrák 2011 precession, <see cref="Precession"/>). Nutation is left out: it moves both alike in longitude
/// and does not change latitudes; in right ascension the difference it makes is under 1″ for objects this close.</para>
/// <para>Stateless and thread-safe; searches are CPU-bound, so call them off the UI thread.</para>
/// </summary>
public static class CloseApproaches
{
    private const double SpeedOfLightAuPerDay = 173.1446326846693;
    private const double AuKm = 149_597_870.7;
    private const double MoonRadiusKm = 1737.4;
    private const double Deg = 180 / Math.PI;

    /// <summary>The bodies the tool follows: Moon, Mercury, Venus, Mars, Jupiter, Saturn.</summary>
    public static IReadOnlyList<SkyEngine.SolarSystemBody> Movers { get; } = SkyEngine.Bodies
        .Where(b => b.Body is Body.Moon or Body.Mercury or Body.Venus or Body.Mars or Body.Jupiter or Body.Saturn).ToArray();

    // ---------- small vector kit (J2000 equatorial frame) ----------

    private readonly record struct V3(double X, double Y, double Z)
    {
        public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public double Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
        public V3 Cross(V3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        public V3 Unit() { double n = Length; return new(X / n, Y / n, Z / n); }
        public static V3 Of(double[] a) => new(a[0], a[1], a[2]);
        public static V3 Of(AstroVector a) => new(a.x, a.y, a.z);
    }

    /// <summary>Axes of the mean ecliptic and the mean equator of date, in the J2000 frame.</summary>
    private readonly struct Frame
    {
        public readonly V3 X, EclY, EclPole, EquY, EquPole;

        public Frame(AstroTime time)
        {
            double epj = Precession.JulianEpoch(time.tt);
            EclPole = V3.Of(Precession.EclipticPole(epj));
            EquPole = V3.Of(Precession.EquatorPole(epj));
            X = EquPole.Cross(EclPole).Unit();
            EclY = EclPole.Cross(X);
            EquY = EquPole.Cross(X);
        }

        public (double Lon, double Lat) Ecliptic(V3 unit) =>
            (Math.Atan2(unit.Dot(EclY), unit.Dot(X)) * Deg, Math.Asin(Math.Clamp(unit.Dot(EclPole), -1, 1)) * Deg);

        public (double Ra, double Dec) Equator(V3 unit) =>
            (Math.Atan2(unit.Dot(EquY), unit.Dot(X)) * Deg, Math.Asin(Math.Clamp(unit.Dot(EquPole), -1, 1)) * Deg);
    }

    private static double Wrap(double deg) => deg - 360 * Math.Round(deg / 360);

    private static double Angle(V3 a, V3 b) => Math.Atan2(a.Cross(b).Length, a.Dot(b)) * Deg;

    private static V3 StarUnit(CatalogStar s, double years)
    {
        var (ra, dec) = s.PositionAt(years);
        double r = ra / Deg, d = dec / Deg, cd = Math.Cos(d);
        return new V3(cd * Math.Cos(r), cd * Math.Sin(r), Math.Sin(d));
    }

    /// <summary>The Earth's velocity over the speed of light (annual aberration of a star: u + v/c, first order).</summary>
    private static V3 EarthBeta(AstroTime time)
    {
        var e = AE.HelioState(Body.Earth, time);
        return new V3(e.vx / SpeedOfLightAuPerDay, e.vy / SpeedOfLightAuPerDay, e.vz / SpeedOfLightAuPerDay);
    }

    // ---------- one pair at one instant ----------

    private readonly record struct Rel(double DLon, double DLat, double DRa, double DDec, double Sep,
        double MoverLon, double MoverLat, double TargetLon, double TargetLat, V3 MoverTopo, V3 TargetDir, double MoverTopoDistAu,
        double CosDec);

    private sealed class Pair(SkyEngine.SolarSystemBody mover, ApproachTarget target, Observer obs, ApproachOptions options)
    {
        public readonly SkyEngine.SolarSystemBody Mover = mover;
        public readonly ApproachTarget Target = target;
        public readonly Observer Obs = obs;
        public readonly ApproachOptions Options = options;

        /// <summary>Full-accuracy relative place. <paramref name="topocentric"/> overrides the option (occultations).</summary>
        public Rel Measure(double ut, bool? topocentric = null)
        {
            bool topo = topocentric ?? Options.Topocentric;
            var time = new AstroTime(ut);
            var frame = new Frame(time);
            var site = V3.Of(AE.ObserverVector(time, Obs, EquatorEpoch.J2000));
            var geo = V3.Of(AE.GeoVector(Mover.Body, time, Aberration.Corrected));
            var moverTopo = geo - site;
            var m = (topo ? moverTopo : geo).Unit();
            V3 t;
            if (Target.Star is { } star) t = (StarUnit(star, time.tt / 365.25) + EarthBeta(time)).Unit();
            else
            {
                var tg = V3.Of(AE.GeoVector(Target.Body!.Body, time, Aberration.Corrected));
                t = (topo ? tg - site : tg).Unit();
            }
            var (ml, mb) = frame.Ecliptic(m);
            var (tl, tb) = frame.Ecliptic(t);
            var (mr, md) = frame.Equator(m);
            var (tr, td) = frame.Equator(t);
            return new Rel(Wrap(ml - tl), mb - tb, Wrap(mr - tr), md - td, Angle(m, t),
                (ml + 360) % 360, mb, (tl + 360) % 360, tb, moverTopo.Unit(), t, moverTopo.Length, Math.Cos(td / Deg));
        }

        /// <summary>The function whose zero is the passage (longitude or right ascension mode).</summary>
        public double G(double ut)
        {
            var r = Measure(ut);
            return Options.Mode == ApproachMode.RightAscension ? r.DRa : r.DLon;
        }

        public double Sep(double ut) => Measure(ut).Sep;
    }

    // ---------- numerics ----------

    private const double TimeTolDays = 0.25 / 86400;

    /// <summary>Zero of f in [a, b], f(a) and f(b) of opposite sign (bisection with false position, Illinois rule).</summary>
    private static double Root(Func<double, double> f, double a, double fa, double b, double fb)
    {
        int side = 0;
        for (int i = 0; i < 80 && b - a > TimeTolDays; i++)
        {
            double c = (a * fb - b * fa) / (fb - fa);
            if (!(c > a && c < b)) c = 0.5 * (a + b);
            double fc = f(c);
            if (fc == 0) return c;
            if (Math.Sign(fc) == Math.Sign(fa))
            {
                a = c; fa = fc;
                if (side == -1) fb *= 0.5;
                side = -1;
            }
            else
            {
                b = c; fb = fc;
                if (side == 1) fa *= 0.5;
                side = 1;
            }
        }
        return Math.Abs(fa) < Math.Abs(fb) ? a : b;
    }

    /// <summary>Minimum of a function with one minimum in [a, b] (golden section).</summary>
    private static double Minimise(Func<double, double> f, double a, double b, double tol = 2.0 / 86400)
    {
        const double g = 0.6180339887498949;
        double c = b - g * (b - a), d = a + g * (b - a), fc = f(c), fd = f(d);
        while (b - a > tol)
        {
            if (fc < fd) { b = d; d = c; fd = fc; c = b - g * (b - a); fc = f(c); }
            else { a = c; c = d; fc = fd; d = a + g * (b - a); fd = f(d); }
        }
        return 0.5 * (a + b);
    }

    /// <summary>
    /// The zero of the full function near a bracket found on the coarse (geocentric, unaberrated) one: the bracket is
    /// widened until the full function changes sign over it. Null if it never does.
    /// </summary>
    private static double? RefineRoot(Pair pair, double a, double b, double pad)
    {
        for (int i = 0; i < 4; i++, pad *= 2)
        {
            double lo = a - pad, hi = b + pad, flo = pair.G(lo), fhi = pair.G(hi);
            if (Math.Abs(flo) > 120 || Math.Abs(fhi) > 120) return null;
            if (flo == 0) return lo;
            if (fhi == 0) return hi;
            if (Math.Sign(flo) != Math.Sign(fhi)) return Root(pair.G, lo, flo, hi, fhi);
        }
        return null;
    }

    // ---------- the search ----------

    /// <summary>
    /// All passages of <paramref name="mover"/> by the <paramref name="targets"/> with the instant in [from, to), oldest
    /// first. Synchronous and CPU-bound. <paramref name="progress"/> gets 0…1. Stops with what it has at
    /// <paramref name="maxResults"/>.
    /// </summary>
    public static List<CloseApproach> Find(SkyEngine.SolarSystemBody mover, IReadOnlyList<ApproachTarget> targets, GeoLocation site,
        SkyTime from, SkyTime to, ApproachOptions options, Action<double>? progress = null, CancellationToken cancel = default,
        int maxResults = 50_000)
    {
        var list = new List<CloseApproach>();
        targets = targets.Where(t => t.Id != mover.Id && (t.Star != null || t.Body != null)).ToArray();
        if (targets.Count == 0 || !(to.Ut > from.Ut)) return list;
        var obs = site.ToObserver();
        bool moon = mover.Body == Body.Moon || targets.Any(t => t.Body?.Body == Body.Moon);
        // The Moon moves up to 3.8° in six hours and never turns back; planets are sampled daily and their turning
        // points looked at separately.
        double step = moon ? 0.25 : 1.0, pad = moon && options.Topocentric ? 0.15 : 0.02;
        bool minSep = options.Mode == ApproachMode.MinimumSeparation;
        var pairs = targets.Select(t => new Pair(mover, t, obs, options)).ToArray();
        int n = pairs.Length;
        double[] prev1 = new double[n], prev2 = new double[n];
        var starDirs = new V3[n];
        double starsAt = double.NaN;
        double span = to.Ut - from.Ut;
        double t0 = from.Ut - 2 * step;
        for (int k = 0; ; k++)
        {
            double ut = t0 + k * step;
            if (ut > to.Ut + 2 * step) break;
            if ((k & 63) == 0)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Invoke(Math.Clamp((ut - from.Ut) / span, 0, 1));
            }
            var time = new AstroTime(ut);
            var frame = new Frame(time);
            if (double.IsNaN(starsAt) || Math.Abs(ut - starsAt) > 30)
            {
                // Proper motion in a month is far below the coarse scan's needs; the refinement recomputes it.
                for (int i = 0; i < n; i++)
                    if (pairs[i].Target.Star is { } s) starDirs[i] = StarUnit(s, time.tt / 365.25);
                starsAt = ut;
            }
            var m = V3.Of(AE.GeoVector(mover.Body, time, Aberration.Corrected)).Unit();
            var (ml, _) = minSep ? (0.0, 0.0) : options.Mode == ApproachMode.RightAscension ? frame.Equator(m) : frame.Ecliptic(m);
            for (int i = 0; i < n; i++)
            {
                var pair = pairs[i];
                var dir = pair.Target.Star != null ? starDirs[i]
                    : V3.Of(AE.GeoVector(pair.Target.Body!.Body, time, Aberration.Corrected)).Unit();
                double g;
                if (minSep) g = Angle(m, dir);
                else
                {
                    var (tl, _) = options.Mode == ApproachMode.RightAscension ? frame.Equator(dir) : frame.Ecliptic(dir);
                    g = Wrap(ml - tl);
                }
                double p1 = prev1[i], p2 = prev2[i];
                prev2[i] = p1; prev1[i] = g;
                if (k == 0) continue;
                if (minSep)
                {
                    if (k >= 2 && p1 <= p2 && p1 < g && p1 < options.MaxOffsetDeg + 8)
                        Add(pair, Minimise(pair.Sep, ut - 2 * step - pad, ut + pad));
                    continue;
                }
                if (Math.Abs(p1) < 90 && Math.Abs(g) < 90 && Math.Sign(p1) != Math.Sign(g) && p1 != 0)
                {
                    if (RefineRoot(pair, ut - step, ut, pad) is { } root) Add(pair, root);
                    // The coarse function (no annual aberration of the star, ~20″) crossed but the full one does not near
                    // this bracket: a planet turning within ~20″ of the target, whose real crossings and recrossing lie in
                    // the next interval. Look at the turning point over both neighbouring intervals.
                    else if (!moon) TurningPoint(pair, ut - 2 * step, ut + step);
                }
                else if (!moon && k >= 2 && Math.Sign(p1) == Math.Sign(p2) && Math.Sign(p1) == Math.Sign(g)
                    && Math.Abs(p1) <= Math.Abs(p2) && Math.Abs(p1) <= Math.Abs(g) && Math.Abs(p1) < 1.5)
                {
                    // A planet turning back close to the target's longitude: it may cross and recross between samples.
                    TurningPoint(pair, ut - 2 * step, ut);
                }
            }
            if (list.Count >= maxResults) break;
        }
        list.Sort((a, b) => a.Time.CompareTo(b.Time));
        progress?.Invoke(1);
        return list;

        // The turning point is the extreme of the signed full difference (towards zero) in [a, b], not a minimum of its
        // absolute value: that has two zeros when it does cross, and a search could settle on either.
        void TurningPoint(Pair pair, double a, double b)
        {
            double fa = pair.G(a), fb = pair.G(b);
            if (fa != 0 && fb != 0 && Math.Sign(fa) == Math.Sign(fb))
            {
                double sg = Math.Sign(fa);
                double tx = Minimise(x => sg * pair.G(x), a, b, 30.0 / 86400), fx = pair.G(tx);
                if (Math.Sign(fx) != Math.Sign(fa) && fx != 0)
                {
                    Add(pair, Root(pair.G, a, fa, tx, fx));
                    Add(pair, Root(pair.G, tx, fx, b, fb));
                }
            }
            else if (fa != 0 && fb != 0 && RefineRoot(pair, a, b, 0.02) is { } once)
                Add(pair, once); // aberration moved the full function across zero where the coarse one stayed short
        }

        void Add(Pair pair, double ut)
        {
            if (ut < from.Ut || ut >= to.Ut) return;
            var e = Build(pair, ut);
            if (Math.Abs(e.OffsetDeg) > options.MaxOffsetDeg) return;
            // The same instant can be reached from two neighbouring brackets (widened for the Moon's parallax).
            for (int j = list.Count - 1; j >= 0 && j >= list.Count - 2 * n - 4; j--)
                if (ReferenceEquals(list[j].Target, pair.Target) && Math.Abs(list[j].Time.Ut - ut) < 20.0 / 86400) return;
            list.Add(e);
        }
    }

    /// <summary>Everything about the pair at an instant taken as the passage.</summary>
    private static CloseApproach Build(Pair pair, double ut)
    {
        var r = pair.Measure(ut);
        var time = new AstroTime(ut);
        var toHor = AE.Rotation_EQJ_HOR(time, pair.Obs);
        double moverAlt = Altitude(toHor, r.MoverTopo, time);
        var targetTopo = pair.Target.Star != null ? r.TargetDir : pair.Measure(ut, true).TargetDir;
        double targetAlt = Altitude(toHor, targetTopo, time);
        var sunVec = V3.Of(AE.GeoVector(Body.Sun, time, Aberration.Corrected));
        double sunAlt = Altitude(toHor, sunVec.Unit(), time);
        var frame = new Frame(time);
        var geo = V3.Of(AE.GeoVector(pair.Mover.Body, time, Aberration.Corrected)).Unit();
        double elong = Wrap(frame.Ecliptic(geo).Lon - frame.Ecliptic(sunVec.Unit()).Lon);
        const double h = 0.01;
        bool eastward = Wrap(pair.Measure(ut + h).DLon - pair.Measure(ut - h).DLon) > 0;
        bool visible = moverAlt > 0 && targetAlt > 0 && sunAlt < pair.Options.SunAltitudeLimitDeg;
        var occ = pair.Mover.Body == Body.Moon ? Occultation(pair, ut) : null;
        return new CloseApproach(new SkyTime(ut), pair.Mover, pair.Target, pair.Options.Mode, pair.Options.Topocentric,
            r.DLon, r.DLat, r.DRa, r.DDec, r.Sep, eastward, r.MoverLon, r.MoverLat, r.TargetLon, r.TargetLat,
            moverAlt, targetAlt, sunAlt, visible, elong, occ);
    }

    private static double Altitude(RotationMatrix toHor, V3 unit, AstroTime time) =>
        AE.HorizonFromVector(AE.RotateVector(toHor, new AstroVector(unit.X, unit.Y, unit.Z, time)), Refraction.Normal).lat;

    private static double SunAltitude(Observer obs, double ut)
    {
        var time = new AstroTime(ut);
        var v = V3.Of(AE.GeoVector(Body.Sun, time, Aberration.Corrected)).Unit();
        return Altitude(AE.Rotation_EQJ_HOR(time, obs), v, time);
    }

    /// <summary>
    /// The Moon's least topocentric distance from the target within 3.6 h of the passage, and the contacts if the limb
    /// covers it. Null when the Moon stays more than 2.5° away.
    /// </summary>
    private static LunarOccultation? Occultation(Pair pair, double ut)
    {
        if (pair.Measure(ut, true).Sep > 2.5) return null;
        double Sep(double x) => pair.Measure(x, true).Sep;
        double SemiDiameter(double x) => Math.Asin(MoonRadiusKm / (pair.Measure(x, true).MoverTopoDistAu * AuKm)) * Deg;
        double Excess(double x) { var r = pair.Measure(x, true); return r.Sep - Math.Asin(MoonRadiusKm / (r.MoverTopoDistAu * AuKm)) * Deg; }

        double tm = Minimise(Sep, ut - 0.15, ut + 0.15, 1.0 / 86400);
        double min = Sep(tm), sd = SemiDiameter(tm);
        if (min >= sd) return new LunarOccultation(false, new SkyTime(tm), min, sd, null, null);
        double fm = min - sd;
        OccultationContact? Contact(int dir)
        {
            for (double w = 0.06; w <= 0.25; w *= 2)
            {
                double x = tm + dir * w, fx = Excess(x);
                if (fx <= 0) continue;
                double c = dir < 0 ? Root(Excess, x, fx, tm, fm) : Root(Excess, tm, fm, x, fx);
                var time = new AstroTime(c);
                double moonAlt = Altitude(AE.Rotation_EQJ_HOR(time, pair.Obs), pair.Measure(c, true).MoverTopo, time);
                double sunAlt = SunAltitude(pair.Obs, c);
                return new OccultationContact(new SkyTime(c), moonAlt, sunAlt, moonAlt > 0 && sunAlt < pair.Options.SunAltitudeLimitDeg);
            }
            return null;
        }
        return new LunarOccultation(true, new SkyTime(tm), min, sd, Contact(-1), Contact(+1));
    }

    // ---------- detail for one passage ----------

    /// <summary>
    /// The same passage if ΔT were smaller or larger by <paramref name="sigmaSeconds"/> (−σ first, then +σ). The bodies
    /// keep their places in uniform time; the Earth has turned less or more, so the clock time moves by about σ and
    /// the Moon's parallax, its altitude and what the night hides all change with it. Run on one thread
    /// (<see cref="DeltaT.ShiftOnThisThread(double)"/>).
    /// </summary>
    public static List<ApproachVariant> DeltaTVariants(CloseApproach e, GeoLocation site, ApproachOptions options, double sigmaSeconds)
    {
        var list = new List<ApproachVariant>();
        if (!(sigmaSeconds > 0)) return list;
        var pair = new Pair(e.Mover, e.Target, site.ToObserver(), options);
        double baseShift = DeltaT.ShiftSecondsOnThisThread;
        foreach (double s in new[] { -sigmaSeconds, sigmaSeconds })
        {
            using var scope = DeltaT.ShiftOnThisThread(baseShift + s);
            // A larger ΔT puts the same uniform-time instant earlier on the UT clock.
            double guess = e.Time.Ut - s / 86400;
            double? ut;
            if (options.Mode == ApproachMode.MinimumSeparation) ut = Minimise(pair.Sep, guess - 0.2, guess + 0.2);
            else
            {
                double w = e.Mover.Body == Body.Moon ? 0.1 : 0.5;
                ut = RefineRoot(pair, guess - w, guess + w, 0.05);
            }
            if (ut is { } u) list.Add(new ApproachVariant(s, Build(pair, u)));
        }
        return list;
    }

    /// <summary>
    /// The relative position at the two twilights before and the two after the passage (Sun at
    /// <see cref="ApproachOptions.SunAltitudeLimitDeg"/>, falling = beginning of the night, rising = its end): the
    /// moments a Diary entry "beginning of the night" or "last part of the night" is closest to. Empty where the Sun
    /// does not reach that altitude.
    /// </summary>
    public static List<NightView> NightViews(CloseApproach e, GeoLocation site, ApproachOptions options)
    {
        var obs = site.ToObserver();
        var pair = new Pair(e.Mover, e.Target, obs, options);
        var marks = new List<(double Ut, bool Evening)>();
        foreach (var dir in new[] { Direction.Set, Direction.Rise })
        {
            var t = new AstroTime(e.Time.Ut - 1.3);
            for (int i = 0; i < 4; i++)
            {
                var hit = AE.SearchAltitude(Body.Sun, obs, dir, t, 1.5, options.SunAltitudeLimitDeg);
                if (hit is null || hit.ut > e.Time.Ut + 1.3) break;
                marks.Add((hit.ut, dir == Direction.Set));
                t = hit.AddDays(0.3);
            }
        }
        marks.Sort((a, b) => a.Ut.CompareTo(b.Ut));
        var before = marks.Where(m => m.Ut <= e.Time.Ut).TakeLast(2);
        var after = marks.Where(m => m.Ut > e.Time.Ut).Take(2);
        var list = new List<NightView>();
        foreach (var (ut, evening) in before.Concat(after))
        {
            var r = pair.Measure(ut);
            var time = new AstroTime(ut);
            var toHor = AE.Rotation_EQJ_HOR(time, obs);
            var targetTopo = pair.Target.Star != null ? r.TargetDir : pair.Measure(ut, true).TargetDir;
            list.Add(new NightView(new SkyTime(ut), evening, r.DLon, r.DLat, r.Sep,
                Altitude(toHor, r.MoverTopo, time), Altitude(toHor, targetTopo, time), r.DRa * r.CosDec, r.DDec));
        }
        return list;
    }

    /// <summary>The relative position of a pair at any instant (for checking a record made at a known time).</summary>
    public static NightView At(SkyEngine.SolarSystemBody mover, ApproachTarget target, GeoLocation site, SkyTime when, ApproachOptions options)
    {
        var obs = site.ToObserver();
        var pair = new Pair(mover, target, obs, options);
        var r = pair.Measure(when.Ut);
        var time = new AstroTime(when.Ut);
        var toHor = AE.Rotation_EQJ_HOR(time, obs);
        var targetTopo = target.Star != null ? r.TargetDir : pair.Measure(when.Ut, true).TargetDir;
        return new NightView(when, SunAltitude(obs, when.Ut + 0.01) < SunAltitude(obs, when.Ut - 0.01), r.DLon, r.DLat, r.Sep,
            Altitude(toHor, r.MoverTopo, time), Altitude(toHor, targetTopo, time), r.DRa * r.CosDec, r.DDec);
    }

    /// <summary>Ecliptic longitude and latitude of date (mean ecliptic, no aberration) of a catalogue star.</summary>
    public static (double LonDeg, double LatDeg) EclipticOfDate(CatalogStar star, SkyTime when)
    {
        var time = when.Astro;
        var (lon, lat) = new Frame(time).Ecliptic(StarUnit(star, time.tt / 365.25));
        return ((lon + 360) % 360, lat);
    }
}
