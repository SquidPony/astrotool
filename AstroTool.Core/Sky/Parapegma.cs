using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>
/// The four visible star phases of the Greek parapegmata (Evans 1998, <i>History and Practice of Ancient Astronomy</i>,
/// 190–198; Lehoux 2007). The modern names in brackets are the usual ones, which Evans finds unhelpful.
/// </summary>
public enum StarPhase
{
    /// <summary>First morning the star is seen rising in the east before sunrise (heliacal rising).</summary>
    MorningRising,
    /// <summary>Last evening the star is seen rising in the east after sunset (acronychal rising).</summary>
    EveningRising,
    /// <summary>First morning the star is seen setting in the west before sunrise (cosmical setting).</summary>
    MorningSetting,
    /// <summary>Last evening the star is seen setting in the west after sunset (heliacal setting).</summary>
    EveningSetting,
}

/// <summary>A star of the Greek parapegmata and the catalogue star computed for it.</summary>
/// <param name="Hip">Hipparcos number of the star computed.</param>
/// <param name="Name">The name as the parapegmata use it, in English (Pleiades, Dog, Arcturus…).</param>
/// <param name="Greek">The Greek name, transliterated.</param>
/// <param name="Stars">The star computed, in words.</param>
public sealed record ParapegmaStar(int Hip, string Name, string Greek, string Stars)
{
    public string Id => "hip:" + Hip.ToString(CultureInfo.InvariantCulture);
    public CatalogStar? Star => SkyCatalog.Star(Id);
}

/// <summary>The visibility model's parameters.</summary>
public sealed record ParapegmaOptions
{
    /// <summary>
    /// Arcus visionis (°) for the morning rising and evening setting, the phases next to the Sun; null: by magnitude
    /// (<see cref="Heliacal.DefaultArcusVisionis"/>) plus <see cref="AvOffsetDeg"/>.
    /// </summary>
    public double? ArcusVisionisDeg { get; init; }

    /// <summary>Added to the by-magnitude arcus visionis (ignored when <see cref="ArcusVisionisDeg"/> is set).</summary>
    public double AvOffsetDeg { get; init; }

    /// <summary>
    /// How much smaller the arcus visionis is for the evening rising and morning setting, which happen on the side of
    /// the sky away from the Sun, where it is darker. Default 4°: P. V. Neugebauer's tables (1925, Tafel 28, as quoted by
    /// Hannah 2018) give 11° for the heliacal rising and setting of a first-magnitude star and 7° for its apparent
    /// acronychal rising and cosmical setting. 0 uses one value for all four phases.
    /// </summary>
    public double OppositeReductionDeg { get; init; } = 4;

    /// <summary>Also run the year again with ΔT −σ and +σ (about three times the cost).</summary>
    public bool DeltaTSpread { get; init; } = true;

    public double MainAv(double mag) => ArcusVisionisDeg ?? Heliacal.DefaultArcusVisionis(mag) + AvOffsetDeg;
    public double OppositeAv(double mag) => Math.Max(0.5, MainAv(mag) - OppositeReductionDeg);
}

/// <summary>
/// One computed phase. <see cref="AvMinus"/>/<see cref="AvPlus"/>: the change in local days when both arcus visionis
/// values are 1° smaller/larger; <see cref="DeltaTMinus"/>/<see cref="DeltaTPlus"/> when ΔT is σ smaller/larger. Null
/// where the phase is lost with that change (or the spread was not computed).
/// </summary>
public sealed record StarPhaseEvent(ParapegmaStar Star, StarPhase Phase, SkyTime Time, double SunAltDeg,
    double ArcusVisionisDeg, int? AvMinus, int? AvPlus, int? DeltaTMinus, int? DeltaTPlus)
{
    public string PhaseText => Parapegma.PhaseName(Phase);
}

/// <summary>
/// One row of the parapegma: a star phase or a solstice/equinox, dated by local civil day (local mean time).
/// </summary>
/// <param name="Jdn">Julian Day Number of the local day.</param>
/// <param name="SunLongitudeDeg">The Sun's apparent longitude at the moment (tropical, of date).</param>
/// <param name="Sign">0 Aries … 11 Pisces: the sign the Sun is in by its longitude (signs begin at the equinoxes and
/// solstices, as Geminus puts them).</param>
/// <param name="DayInSign">Day of the Sun in that sign: 1 on the local day of the ingress.</param>
public sealed record ParapegmaRow(SkyTime Time, long Jdn, double SunLongitudeDeg, int Sign, int DayInSign,
    StarPhaseEvent? Event, string? Anchor)
{
    public CalendarDate Julian => DayCount.Date(Jdn, CalendarKind.Julian);
    public EgyptianCivilDate Egyptian => EgyptianCivilCalendar.FromJdn(Jdn);
    public string SignDay => $"{Parapegma.Signs[Sign]} {DayInSign}";
}

/// <summary>A phase by the physical model, against the arcus visionis date (<see cref="Parapegma.PhysicalCheck"/>).</summary>
/// <param name="ImpliedAvDeg">The classical arcus visionis that date implies.</param>
/// <param name="DaysFromArcus">Physical minus arcus visionis date, local days; null if no arcus date is near.</param>
public sealed record PhysicalPhase(ParapegmaStar Star, StarPhase Phase, SkyTime Time, double? ImpliedAvDeg,
    StarPhaseEvent? Arcus, int? DaysFromArcus, string Method);

/// <param name="Year">Astronomical year whose June solstice opens the parapegma.</param>
/// <param name="Start">That June solstice (Cancer 1, where Geminus's parapegma begins).</param>
/// <param name="End">The next June solstice.</param>
/// <param name="DeltaTSigmaSeconds">The ΔT σ used for the spread (0 if not computed).</param>
public sealed record ParapegmaResult(int Year, GeoLocation Where, SkyTime Start, SkyTime End,
    IReadOnlyList<ParapegmaRow> Rows, IReadOnlyList<string> Notes, string Method, double DeltaTSigmaSeconds)
{
    public IEnumerable<StarPhaseEvent> Events => Rows.Where(r => r.Event != null).Select(r => r.Event!);

    /// <summary>Days from the nearer June solstice (the year's start or end) to the local day of <paramref name="t"/>.</summary>
    public int DaysFromSolstice(SkyTime t)
    {
        long day = Parapegma.LocalJdn(t, Where);
        var anchor = t - Start <= End - t ? Start : End;
        return (int)(day - Parapegma.LocalJdn(anchor, Where));
    }
}

/// <summary>
/// A parapegma for any latitude and epoch: the four visible phases of the stars the Greek parapegmata use, in calendar
/// order through one year from the June solstice, dated by the Sun's place in the signs (as Geminus dates them), by the
/// Julian calendar and by the Egyptian civil calendar, with the solstices and equinoxes as anchors.
/// <para><b>Model.</b> The classical arcus visionis criterion of <see cref="Heliacal.Find"/>: day by day the star's
/// rising and setting at true altitude 0° on a level horizon (no refraction) are found with the engine (the star's
/// place of date from the catalogue's space motion and Vondrák precession), and the Sun's depression at that moment is
/// compared with the arcus visionis. A rising is "seen" when the Sun is at least the arcus visionis below the horizon.
/// The morning rising is the first seen rising after unseen ones (the Sun in the east), the evening rising the last
/// seen rising before unseen ones (the Sun in the west); likewise the morning setting is the first seen setting with
/// the Sun in the east and the evening setting the last seen setting with the Sun in the west. The evening rising and
/// morning setting use a smaller arcus visionis (<see cref="ParapegmaOptions.OppositeReductionDeg"/>).</para>
/// <para><b>Spread.</b> Each phase is recomputed with both arcus visionis values 1° smaller and larger, and (when asked)
/// with ΔT moved by the app's cautious 1σ (<see cref="DeltaT.CautiousSigmaSeconds(double)"/>). ΔT moves the Sun
/// against the Earth's rotation by σ of time, which for star phases is a small fraction of a day.</para>
/// </summary>
public static class Parapegma
{
    /// <summary>The signs, Aries first (index 0 = Sun at 0°–30°).</summary>
    public static readonly string[] Signs =
        ["Aries", "Taurus", "Gemini", "Cancer", "Leo", "Virgo", "Libra", "Scorpius", "Sagittarius", "Capricornus", "Aquarius", "Pisces"];

    /// <summary>
    /// The stars of the Greek parapegmata (Geminus's parapegma, Ptolemy's Phaseis; Lehoux 2007; Evans &amp; Berggren
    /// 2006) and the catalogue star computed for each. Where a group is meant, its leading or brightest member stands
    /// for it (our choice; Hannah 2018 makes the same choices for the Pleiades, Hyades, Orion's shoulder and feet, the
    /// Dog and the Eagle).
    /// </summary>
    public static readonly IReadOnlyList<ParapegmaStar> Stars =
    [
        new(17702, "Pleiades", "Pleiades", "η Tau (Alcyone)"),
        new(21421, "Hyades", "Hyades", "α Tau (Aldebaran), the Hyades' brightest star"),
        new(24608, "Goat (Aix)", "Aix", "α Aur (Capella)"),
        new(25336, "Orion's shoulder", "Ōriōn", "γ Ori (Bellatrix), the shoulder seen first"),
        new(27989, "Orion (Betelgeuse)", "Ōriōn", "α Ori (Betelgeuse)"),
        new(25930, "Orion's belt", "Ōriōn", "δ Ori (Mintaka), the belt's leading star"),
        new(24436, "Orion's foot (Rigel)", "Ōriōn", "β Ori (Rigel)"),
        new(27366, "All of Orion", "Ōriōn holos", "κ Ori (Saiph), the last of Orion to rise"),
        new(32349, "Dog (Sirius)", "Kyōn", "α CMa (Sirius)"),
        new(37279, "Procyon", "Prokyōn", "α CMi (Procyon)"),
        new(49669, "Regulus", "Basiliskos", "α Leo (Regulus)"),
        new(63608, "Vintager", "Protrygētēr", "ε Vir (Vindemiatrix)"),
        new(65474, "Spica", "Stachys", "α Vir (Spica)"),
        new(69673, "Arcturus", "Arktouros", "α Boo (Arcturus)"),
        new(76267, "Crown", "Stephanos", "α CrB (Alphecca)"),
        new(80763, "Scorpion's heart", "Antarēs", "α Sco (Antares)"),
        new(91262, "Lyre", "Lyra", "α Lyr (Vega)"),
        new(97649, "Eagle", "Aetos", "α Aql (Altair)"),
        new(101769, "Dolphin", "Delphis", "β Del (Rotanev), the Dolphin's brightest"),
        new(113368, "Southern Fish", "Ichthys notios", "α PsA (Fomalhaut)"),
    ];

    public static ParapegmaStar? StarByHip(int hip) => Stars.FirstOrDefault(s => s.Hip == hip);

    public static string PhaseName(StarPhase p) => p switch
    {
        StarPhase.MorningRising => "morning rising",
        StarPhase.EveningRising => "evening rising",
        StarPhase.MorningSetting => "morning setting",
        _ => "evening setting",
    };

    /// <summary>The usual modern name: heliacal rising, acronychal rising, cosmical setting, heliacal setting.</summary>
    public static string ModernName(StarPhase p) => p switch
    {
        StarPhase.MorningRising => "heliacal rising",
        StarPhase.EveningRising => "acronychal rising",
        StarPhase.MorningSetting => "cosmical setting",
        _ => "heliacal setting",
    };

    /// <summary>Julian Day Number of the local civil day (local mean time) of <paramref name="t"/>.</summary>
    public static long LocalJdn(SkyTime t, GeoLocation where) =>
        (long)Math.Floor(t.Ut + 0.5 + where.LongitudeDeg / 360.0) + 2451545;

    /// <summary>
    /// Build the parapegma for the year from the June solstice of Julian year <paramref name="year"/> (astronomical
    /// numbering) at <paramref name="where"/>. CPU-bound (a few seconds for all stars with the ΔT spread): run it off
    /// the UI thread, on one thread (the ΔT spread is a thread-local shift).
    /// </summary>
    public static ParapegmaResult Build(int year, GeoLocation where, IEnumerable<ParapegmaStar>? stars = null,
        ParapegmaOptions? options = null, CancellationToken ct = default, IProgress<double>? progress = null)
    {
        var o = options ?? new ParapegmaOptions();
        var list = (stars ?? Stars).ToList();
        var jan1 = SkyTime.FromCalendar(new CalendarDate(year, 1, 1, 0, 0, 0, CalendarKind.Julian));
        var start = TimeJumps.SunAtLongitude(90, jan1, true);
        var end = TimeJumps.SunAtLongitude(90, start.AddDays(300), true);
        var obs = where.ToObserver();

        // Sign ingresses from the one before the start to the one after the end.
        var ingresses = new List<(SkyTime T, int Sign)>();
        var prev = TimeJumps.SunAtLongitude(60, start, false);
        ingresses.Add((prev, 2));
        for (int k = 0; k <= 12; k++)
        {
            int sign = (3 + k) % 12;
            var t = k == 0 ? start : TimeJumps.SunAtLongitude(sign * 30, ingresses[^1].T.AddDays(20), true);
            ingresses.Add((t, sign));
        }

        var rows = new List<ParapegmaRow>();
        var notes = new List<string>();
        ParapegmaRow Row(SkyTime t, StarPhaseEvent? e, string? anchor)
        {
            long day = LocalJdn(t, where);
            var ing = ingresses.Last(i => i.T <= t);
            int dayInSign = (int)(day - LocalJdn(ing.T, where)) + 1;
            return new ParapegmaRow(t, day, TimeJumps.SunLongitude(t), ing.Sign, dayInSign, e, anchor);
        }

        // Anchors: the solstices and equinoxes.
        string[] anchorNames = ["March equinox", "June solstice", "September equinox", "December solstice"];
        foreach (var (t, sign) in ingresses)
            if (sign % 3 == 0 && t >= start && t < end)
                rows.Add(Row(t, null, anchorNames[sign / 3]));

        double sigma = o.DeltaTSpread ? DeltaT.CautiousSigmaSeconds((start.Ut + end.Ut) / 2) : 0;
        var from = start.AddDays(-40);
        int days = (int)Math.Ceiling(end - start) + 80;
        for (int si = 0; si < list.Count; si++)
        {
            ct.ThrowIfCancellationRequested();
            var ps = list[si];
            var star = ps.Star;
            if (star == null) { notes.Add($"{ps.Name}: {ps.Stars} is not in the catalogue."); continue; }
            double av = o.MainAv(star.VMag), avOpp = o.OppositeAv(star.VMag);
            var track = Track(star, from, Enumerable.Range(0, days), obs, start);
            if (track.Rises.Count == 0 || track.Sets.Count == 0)
            {
                notes.Add($"{ps.Name} ({ps.Stars}): {(star.DecDeg * where.LatitudeDeg > 0 ? "never sets" : "never rises")} here at this epoch, so it has no phases.");
                progress?.Report((si + 1.0) / list.Count);
                continue;
            }
            var nominal = Phases(track, av, avOpp).Where(p => p.C.Ut >= start.Ut && p.C.Ut < end.Ut).ToList();
            var lo = Phases(track, av - 1, avOpp - 1);
            var hi = Phases(track, av + 1, avOpp + 1);
            List<(StarPhase, Crossing)>? dtLo = null, dtHi = null;
            if (sigma > 0)
            {
                // ΔT moves a phase by hours at most: recompute only the days around each phase.
                var near = nominal.SelectMany(p => Enumerable.Range(-6, 13).Select(k => (int)Math.Floor(p.C.Ut - from.Ut) + k))
                    .Where(d => d >= 0 && d < days).Distinct().Order().ToList();
                double baseShift = DeltaT.ShiftSecondsOnThisThread;
                using (DeltaT.ShiftOnThisThread(baseShift - sigma)) dtLo = Phases(Track(star, from, near, obs, start), av, avOpp);
                using (DeltaT.ShiftOnThisThread(baseShift + sigma)) dtHi = Phases(Track(star, from, near, obs, start), av, avOpp);
            }
            int? Shift(List<(StarPhase P, Crossing C)>? alt, StarPhase kind, double ut)
            {
                if (alt == null) return null;
                Crossing? best = null;
                foreach (var (p, c) in alt)
                    if (p == kind && Math.Abs(c.Ut - ut) < 40 && (best == null || Math.Abs(c.Ut - ut) < Math.Abs(best.Value.Ut - ut)))
                        best = c;
                return best == null ? null : (int)(LocalJdn(new SkyTime(best.Value.Ut), where) - LocalJdn(new SkyTime(ut), where));
            }
            foreach (var (kind, c) in nominal)
            {
                bool main = kind is StarPhase.MorningRising or StarPhase.EveningSetting;
                var e = new StarPhaseEvent(ps, kind, new SkyTime(c.Ut), c.SunAlt, main ? av : avOpp,
                    Shift(lo, kind, c.Ut), Shift(hi, kind, c.Ut),
                    sigma > 0 ? Shift(dtLo, kind, c.Ut) : null, sigma > 0 ? Shift(dtHi, kind, c.Ut) : null);
                rows.Add(Row(e.Time, e, null));
            }
            foreach (var g in nominal.GroupBy(p => p.P).Where(g => g.Count() > 1))
                notes.Add($"{ps.Name}: {g.Count()} {PhaseName(g.Key)}s in the year: the twilight never gets {(g.Key is StarPhase.MorningRising or StarPhase.EveningSetting ? av : avOpp).ToString("0.#", CultureInfo.InvariantCulture)}° deep for part of the summer here, so the star is lost and found again.");
            foreach (var kind in Enum.GetValues<StarPhase>())
                if (nominal.All(p => p.P != kind))
                    notes.Add($"{ps.Name}: no {PhaseName(kind)} in this year (the star stays visible or invisible at that end of the night through the year).");
            progress?.Report((si + 1.0) / list.Count);
        }

        rows.Sort((a, b) => a.Time.Ut.CompareTo(b.Time.Ut));
        static string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        string avText = o.ArcusVisionisDeg is { } fixedAv
            ? $"AV {F(fixedAv)}° for every star"
            : "AV by magnitude, 11.5° + 1.1° × V (9.5°–17°)" + (o.AvOffsetDeg != 0 ? $" {(o.AvOffsetDeg > 0 ? "+" : "−")} {F(Math.Abs(o.AvOffsetDeg))}°" : "");
        string method = "Arcus visionis: the Sun's centre (no refraction) at least AV below the level horizon when the star is at true altitude 0°. "
            + avText + " for the morning rising and evening setting; "
            + (o.OppositeReductionDeg != 0 ? $"{F(o.OppositeReductionDeg)}° less" : "the same") + " for the evening rising and morning setting. "
            + "Dates are local days by local mean time; the sign day counts from the local day of the Sun's ingress (day 1)."
            + (sigma > 0 ? $" ΔT spread: ±{(sigma / 3600).ToString("0.0", CultureInfo.InvariantCulture)} h (the app's cautious 1σ)." : "");
        return new ParapegmaResult(year, where, start, end, rows, notes, method, sigma);
    }

    /// <summary>
    /// The same star's morning rising and evening setting by Schaefer's physical model (<see cref="HeliacalPhysical"/>:
    /// extinction, twilight sky, the eye's threshold) over the parapegma's year, each set against the arcus visionis
    /// date. The evening rising and morning setting are not given: the physical search scans twilight only, and those
    /// phases are decided at the dark end of it (see <see cref="HeliacalPhysical.Find"/>). Slow (seconds per star).
    /// </summary>
    public static IReadOnlyList<PhysicalPhase> PhysicalCheck(ParapegmaResult r, ParapegmaStar s, VisibilityConditions cond)
    {
        var list = new List<PhysicalPhase>();
        if (s.Star is not { } star) return list;
        var res = HeliacalPhysical.Find(HeliacalTarget.Of(star), r.Start, r.Where, cond);
        foreach (var e in res.Events)
        {
            StarPhase? kind = e.Kind switch
            {
                HeliacalEventKind.FirstMorning => StarPhase.MorningRising,
                HeliacalEventKind.LastEvening => StarPhase.EveningSetting,
                _ => null,
            };
            if (kind is not { } k) continue;
            var t = e.Moment.Time;
            var arcus = r.Events.Where(a => a.Star.Hip == s.Hip && a.Phase == k && Math.Abs(a.Time.Ut - t.Ut) < 40)
                .MinBy(a => Math.Abs(a.Time.Ut - t.Ut));
            int? diff = arcus == null ? null : (int)(LocalJdn(t, r.Where) - LocalJdn(arcus.Time, r.Where));
            list.Add(new PhysicalPhase(s, k, t, e.ArcusVisionisDeg, arcus, diff, res.Method));
        }
        return list;
    }

    // ------------------------------------------------------------------ the daily track

    /// <param name="SunEast">The Sun is in the eastern half of the sky (azimuth 0°–180°): a morning event.</param>
    internal readonly record struct Crossing(double Ut, double SunAlt, bool SunEast);

    internal sealed record DailyTrack(List<Crossing> Rises, List<Crossing> Sets);

    /// <summary>The star's rising and setting at true altitude 0° on the given days after <paramref name="from"/>
    /// (ascending), with the Sun's altitude then.</summary>
    internal static DailyTrack Track(CatalogStar star, SkyTime from, IEnumerable<int> dayOffsets, Observer obs, SkyTime epoch)
    {
        var rises = new List<Crossing>();
        var sets = new List<Crossing>();
        lock (StarSlot.Gate)
        {
            var (ra, dec) = star.PositionAt(epoch.Astro.tt / 365.25);
            AE.DefineStar(Body.Star1, ra / 15, dec, star.ParallaxMas > 0 ? 3261.56 / star.ParallaxMas : 1000);
            foreach (int day in dayOffsets)
            {
                var t0 = from.AddDays(day).Astro;
                AstroTime? up = null, down = null;
                try
                {
                    up = AE.SearchAltitude(Body.Star1, obs, Direction.Rise, t0, 1, 0);
                    down = AE.SearchAltitude(Body.Star1, obs, Direction.Set, t0, 1, 0);
                }
                catch (InternalError) { continue; } // rare search failure near grazing geometry: skip the day
                if (up != null && (rises.Count == 0 || up.ut - rises[^1].Ut > 0.5)) rises.Add(At(up, obs));
                if (down != null && (sets.Count == 0 || down.ut - sets[^1].Ut > 0.5)) sets.Add(At(down, obs));
            }
        }
        return new DailyTrack(rises, sets);
    }

    private static Crossing At(AstroTime t, Observer obs)
    {
        var eq = AE.Equator(Body.Sun, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var h = AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.None);
        return new Crossing(t.ut, h.altitude, h.azimuth < 180);
    }

    /// <summary>The phases of a track for the given arcus visionis values (main: morning rising, evening setting).</summary>
    internal static List<(StarPhase P, Crossing C)> Phases(DailyTrack tr, double av, double avOpp)
    {
        var found = new List<(StarPhase, Crossing)>();
        for (int i = 1; i < tr.Rises.Count; i++)
        {
            var (a, b) = (tr.Rises[i - 1], tr.Rises[i]);
            if (b.Ut - a.Ut > 1.5) continue; // a gap (search failure or the star grazing the horizon): no verdict
            if (a.SunAlt > -av && b.SunAlt <= -av && b.SunEast) found.Add((StarPhase.MorningRising, b));
            if (a.SunAlt <= -avOpp && b.SunAlt > -avOpp && !a.SunEast) found.Add((StarPhase.EveningRising, a));
        }
        for (int i = 1; i < tr.Sets.Count; i++)
        {
            var (a, b) = (tr.Sets[i - 1], tr.Sets[i]);
            if (b.Ut - a.Ut > 1.5) continue;
            if (a.SunAlt > -avOpp && b.SunAlt <= -avOpp && b.SunEast) found.Add((StarPhase.MorningSetting, b));
            if (a.SunAlt <= -av && b.SunAlt > -av && !a.SunEast) found.Add((StarPhase.EveningSetting, a));
        }
        return found;
    }
}
