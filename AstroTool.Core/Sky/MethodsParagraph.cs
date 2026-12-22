using System.Globalization;
using System.Text;

namespace AstroTool.Core.Sky;

/// <summary>
/// A methods paragraph for a paper, from the field log's sightlines: plain English in the manner of a Journal of
/// Skyscape Archaeology methods section. It states only what the sightlines recorded (instrument, how azimuths were
/// obtained and corrected, the magnetic declination value and its source, positions, horizon, ±, dates) and the
/// software; whatever was not recorded is said to be "not recorded", never filled in.
/// </summary>
public static class MethodsParagraph
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The paragraph. <paramref name="appVersion"/> is the version writing it (null: not known);
    /// <paramref name="deltaT"/> the ΔT model in use now.</summary>
    public static string Write(IReadOnlyList<Measurement> list, string? appVersion, DeltaTModel deltaT)
    {
        if (list.Count == 0) return "No sightlines were selected.";
        int n = list.Count;
        var s = new List<string>();

        // ---- what, where, when
        var sites = list.Select(m => string.IsNullOrWhiteSpace(m.Site) ? null : m.Site.Trim()).ToList();
        var named = sites.Where(x => x != null).Select(x => x!).Distinct(StringComparer.Ordinal).ToList();
        int unnamed = sites.Count(x => x == null);
        string where = named.Count == 0 ? "at a site whose name was not recorded"
            : "at " + Join(named.Take(6).Concat(named.Count > 6 ? new[] { $"{named.Count - 6} other sites" } : Array.Empty<string>()).ToList())
              + (unnamed > 0 ? $" (and {Count(unnamed, "sightline")} with no site name)" : "");
        double first = list.Min(m => m.Ut), last = list.Max(m => m.Ut);
        string when = DateOf(first) == DateOf(last) ? $"on {DateOf(first)}" : $"between {DateOf(first)} and {DateOf(last)}";
        s.Add($"{Cap(Count(n, "sightline"))} {(n == 1 ? "was" : "were")} recorded {where} {when} (dates in UT).");

        // ---- how the azimuths were obtained
        foreach (var g in list.GroupBy(m => KindGroup(m.Method)).OrderBy(g => g.Key))
            s.AddRange(KindSentences(g.Key, g.ToList(), n));
        s.AddRange(NorthSentences(list, n));
        s.AddRange(ReductionSentences(list));

        // ---- positions
        s.Add(PositionSentence(list, n));

        // ---- horizon profile
        var horizons = list.GroupBy(m => m.Method?.HorizonSource ?? "not recorded").ToList();
        s.Add(horizons.Count == 1
            ? $"Horizon profile loaded in the app at the site: {horizons[0].Key}."
            : "Horizon profile loaded in the app at the site: " + string.Join("; ", horizons.Select(h => $"{h.Key} ({Count(h.Count(), "sightline")})")) + ".");
        int fromProfile = list.Count(m => m.Note.Contains(HorizonSources.FromProfileNote, StringComparison.Ordinal));
        if (fromProfile > 0)
            s.Add($"For {(fromProfile == n ? (n == 1 ? "the sightline" : $"all {n} sightlines") : Count(fromProfile, "sightline"))} the apparent altitude was read from that profile at the sightline's azimuth, with the altitude ± of the source in force there.");

        // ---- uncertainties
        string az = Range(list.Select(m => m.AzimuthErrDeg)), alt = Range(list.Select(m => m.AltitudeErrDeg));
        string unc = $"Stated uncertainties are ±{az} in azimuth and ±{alt} in apparent altitude; each declination range is the extreme of the nine combinations of azimuth and altitude at their stated value and at ± their uncertainty.";
        s.Add(unc);
        s.AddRange(PhoneUncertaintySentences(list, n));

        // ---- reduction and software
        var atm = list.GroupBy(m => (P: Math.Round(m.PressureHPa), T: Math.Round(m.TemperatureC))).ToList();
        string Atm((double P, double T) a) => $"{a.P.ToString("0", Inv)} hPa and {Minus(a.T.ToString("0", Inv))} °C";
        bool standard = atm.Count == 1 && atm[0].Key == (Math.Round(Archaeo.StandardPressureHPa), Math.Round(Archaeo.StandardTemperatureC));
        string atmText = standard ? $"the standard atmosphere ({Atm(atm[0].Key)})"
            : atm.Count == 1 ? Atm(atm[0].Key)
            : string.Join("; ", atm.Select(a => $"{Atm(a.Key)} ({Count(a.Count(), "sightline")})"));
        s.Add($"Apparent altitudes were corrected for refraction with Bennett's (1982) formula, scaled for {atmText}, and each sightline was reduced to the declination of its horizon point (topocentric, no parallax) at the observer's latitude.");

        var versions = list.Select(m => m.Method?.AppVersion).Where(v => v != null).Select(v => v!).Distinct().OrderBy(v => v, StringComparer.Ordinal).ToList();
        int noVersion = list.Count(m => m.Method?.AppVersion == null);
        s.Add(versions.Count == 0 ? "The AstroTool version that recorded the sightlines was not recorded."
            : $"The sightlines were recorded with AstroTool {Join(versions)}" + (noVersion > 0 ? $"; for {Count(noVersion, "sightline")} the version was not recorded." : "."));
        s.Add($"This paragraph was written by AstroTool{(appVersion is { Length: > 0 } v ? " " + v : " (version not known)")}, " +
              $"with positions from Astronomy Engine (D. Cross) corrected over the long term to JPL's DE441 ephemeris, and ΔT from {DeltaT.Name(deltaT)}.");

        return string.Join(" ", s);
    }

    /// <summary>
    /// The paragraph for a survey set: the set's name and its inclusion rules with when they were written relative to the
    /// first sightline (wall-clock times, UTC), any later amendment (when, and after how many sightlines), then the
    /// paragraph for every member (excluded ones were measured the same way), then the counts and each exclusion's
    /// reason, and whether the set is closed. Empty rule fields are "not recorded". With <paramref name="statistics"/>, its
    /// methods and results sentences (<see cref="OrientationStats.MethodsText"/>) come last.
    /// </summary>
    public static string Write(SurveySetView v, string? appVersion, DeltaTModel deltaT, OrientationReport? statistics = null)
    {
        var set = v.Set;
        var s = new List<string>();
        var first = v.FirstJoinedUtc;
        int n = v.Members.Count;

        // ---- the set and its rules, with their timing
        string name = $"The structures were recorded as the survey set \"{set.Name}\"";
        if (set.Rules.Count == 0)
            s.Add(name + "; its inclusion rules were not recorded.");
        else
        {
            var original = set.Rules[0];
            string when = $"were written down in AstroTool on {SurveySets.Utc(original.WrittenUtc)}";
            if (first is { } f)
            {
                var gap = f - original.WrittenUtc;
                when += gap >= TimeSpan.Zero
                    ? $", {Span(gap)} before the first sightline was recorded ({SurveySets.Utc(f)})"
                    : $", {Span(-gap)} after the first sightline was recorded ({SurveySets.Utc(f)})";
            }
            else when += "; no sightline had been recorded in the set when this paragraph was written";
            s.Add($"{name}, whose inclusion rules {when}: {Stop(SurveySets.RulesText(original.Rules))}");
            if (set.Rules.Count > 1)
            {
                var amendments = set.Rules.Skip(1).Select(r =>
                    $"{SurveySets.Utc(r.WrittenUtc)} (after {Count(v.Members.Count(m => m.Survey!.JoinedUtc < r.WrittenUtc), "sightline")})").ToList();
                s.Add($"The rules were amended {(amendments.Count == 1 ? "once" : amendments.Count.ToString(Inv) + " times")}, on {Join(amendments)}; " +
                      $"as last amended they read: {Stop(SurveySets.RulesText(set.Current))}");
            }
        }

        // ---- how every member was measured
        if (n > 0) s.Add(Write(v.Members, appVersion, deltaT));

        // ---- counts and exclusions
        if (n == 0) s.Add("No sightline has been recorded in the set.");
        else if (v.Excluded.Count == 0 && n == 1)
            s.Add("The one sightline measured was kept and is analysed.");
        else if (v.Excluded.Count == 0)
            s.Add($"Every structure measured was kept: none of the {Count(n, "sightline")} was excluded, and all {n.ToString(Inv)} are analysed.");
        else
        {
            var reasons = SurveySets.Reasons(v).Select(r => r.Count == 1 ? $"\"{r.Reason}\"" : $"\"{r.Reason}\" ({r.Count.ToString(Inv)})").ToList();
            s.Add($"Of the {Count(n, "sightline")} measured, {v.Excluded.Count.ToString(Inv)} {(v.Excluded.Count == 1 ? "was" : "were")} excluded from the analysis after measurement, " +
                  $"each with a stated reason: {Join(reasons)}; the analysis uses the remaining {v.Included.Count.ToString(Inv)}, and the excluded ones are kept in the exported data.");
        }
        int back = SurveySets.Reversals(set);
        if (back > 0) s.Add($"{Cap(Count(back, "exclusion"))} {(back == 1 ? "was" : "were")} later taken back; the set's record keeps {(back == 1 ? "it" : "them")}.");
        s.Add(set.ClosedUtc is { } c ? $"The set was closed on {SurveySets.Utc(c)}." : "The set was still open when this paragraph was written.");
        if (statistics is { } st && st.Azimuth.N > 0) s.Add(OrientationStats.MethodsText(st));
        return string.Join(" ", s);
    }

    /// <summary>"3 days", "2 h 5 min", "40 min", "under a minute".</summary>
    private static string Span(TimeSpan t)
    {
        if (t.TotalDays >= 2) return $"{Math.Floor(t.TotalDays).ToString(Inv)} days";
        if (t.TotalHours >= 1) return $"{Math.Floor(t.TotalHours).ToString(Inv)} h {t.Minutes.ToString(Inv)} min";
        if (t.TotalMinutes >= 1) return $"{Math.Floor(t.TotalMinutes).ToString(Inv)} min";
        return "under a minute";
    }

    // Order: phone compass, phone gyro, instrument, map, two surveyed points, other, not recorded.
    private static int KindGroup(SightlineMethod? m) => m?.Kind switch
    {
        null => 9,
        SightlineMethods.PhoneSensor or SightlineMethods.PhoneSunCalibrated => 0,
        SightlineMethods.PhoneGyro => 1,
        SightlineMethods.Instrument => 2,
        SightlineMethods.Map => 3,
        SightlineMethods.TwoPoints => 4,
        _ => 5,
    };

    private static IEnumerable<string> KindSentences(int group, List<Measurement> g, int total)
    {
        string forN = g.Count == total ? "" : $" ({Count(g.Count, "sightline")})";
        string Instruments(string none)
        {
            var named = g.Select(m => m.Method?.Instrument).Where(i => i != null).Select(i => i!).Distinct().ToList();
            int missing = g.Count(m => m.Method?.Instrument == null);
            if (named.Count == 0) return none;
            return Join(named) + (missing > 0 ? $" ({Count(missing, "sightline")}: {none})" : "");
        }

        switch (group)
        {
            case 0:
                yield return $"Azimuths and altitudes{forN} were read in AstroTool's live sky view from the orientation sensor of a smartphone " +
                             $"aimed at the skyline (the system's fusion of gyroscope, accelerometer and magnetometer; phone: {Instruments("model not recorded")}).";
                yield return MagneticSentence(g, phone: true);
                yield return CorrectionSentence(g);
                break;
            case 1:
                yield return $"Azimuths and altitudes{forN} were read in AstroTool's live sky view from the gyroscope-based orientation of a smartphone " +
                             $"aimed at the skyline (Android's game rotation vector: gyroscope and accelerometer, no magnetometer; phone: {Instruments("model not recorded")}), " +
                             "its heading anchored on a known direction; no magnetic declination was involved.";
                var anchors = g.Select(m => m.Method?.CorrectionSource).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).Distinct().ToList();
                yield return anchors.Count == 0 ? "The anchor of the gyro heading was not recorded."
                    : "Anchors as recorded: " + string.Join("; ", anchors.Take(6)) + (anchors.Count > 6 ? $"; and {anchors.Count - 6} more" : "") + ".";
                yield return $"The azimuth uncertainty of these readings is the anchor's own ± combined with an assumed gyroscope drift of {GyroHeading.DriftDegPerMinute.ToString("0.0", Inv)}° per minute since the anchor (or a larger measured one) and {(GyroHeading.TurnShare * 100).ToString("0", Inv)}% of the turn since it: a working model, not a measured scatter.";
                break;
            case 2:
            {
                // Sightlines with a north conversion or a Sun-sight reduction are described by their own sentences.
                var plain = g.Where(m => m.Method?.North == null && m.Method?.Reduction == null).ToList();
                yield return $"Azimuths{forN} were read from an instrument ({Instruments("not recorded")}) and entered by hand" +
                             (plain.Count == g.Count ? " as true azimuths" : "") + ", with their apparent altitudes.";
                if (plain.Count > 0) yield return MagneticSentence(plain, phone: false);
                break;
            }
            case 3:
                yield return $"Azimuths{forN} were measured on maps or imagery (source: {Instruments("source and image date not recorded")}).";
                break;
            case 4:
                foreach (var t in TwoPointSentences(g, forN, Instruments("not recorded"))) yield return t;
                break;
            case 5:
                yield return $"Azimuths{forN} were obtained by another method ({Instruments("not described")}).";
                break;
            default:
                var notes = g.Select(m => m.Source?.Trim()).Where(x => !string.IsNullOrEmpty(x)).Distinct().Take(4).Select(x => $"\"{x}\"").ToList();
                yield return $"How {(g.Count == 1 ? "one sightline was" : $"{g.Count} sightlines were")} measured was not recorded" +
                             (notes.Count > 0 ? $"; the log keeps only a short source note: {Join(notes)}." : ".");
                break;
        }
    }

    // Azimuths from two surveyed points (review 2026-12-18 item 12): how, the ± formula and the distances; the altitudes
    // computed from the heights, with the curvature and refraction model.
    private static IEnumerable<string> TwoPointSentences(List<Measurement> g, string forN, string instruments)
    {
        var known = g.Select(m => m.Method?.PointPair).Where(p => p != null).Select(p => p!).ToList();
        int missing = g.Count - known.Count;
        // Only rows that carry their points are said to have been computed from them (review 2 #4): a row with the kind
        // but no points may be a reading typed after the points stopped applying, in an earlier version.
        if (known.Count > 0)
        {
            string forKnown = missing == 0 ? forN : $" ({Count(known.Count, "sightline")})";
            yield return $"Azimuths{forKnown} were computed from the positions of two surveyed points, the observer's station and the foresight " +
                         $"(positions from {instruments}; WGS84), as the geodesic azimuth from the first to the second at the first by Vincenty's (1975) inverse method; " +
                         "each azimuth's uncertainty is σ_az = atan(√(σA² + σB²)/d), where σA and σB are the two points' stated horizontal uncertainties, " +
                         "taken as their errors across the line, and d is their distance.";
            string dist = known.Count == 1 ? $"{known[0].DistanceM.ToString("0.#", Inv)} m"
                : $"{known.Min(p => p.DistanceM).ToString("0.#", Inv)} m to {known.Max(p => p.DistanceM).ToString("0.#", Inv)} m";
            yield return $"The points were {dist} apart.";
        }
        if (missing > 0)
            yield return $"For {Count(missing, "sightline")} the two-point kind was recorded but the points were not stored, " +
                         $"so how {(missing == 1 ? "its azimuth was" : "their azimuths were")} obtained is not stated here (instrument as recorded: {instruments}).";
        var alt = known.Where(p => p.AltitudeFromHeights).ToList();
        if (alt.Count > 0)
        {
            var ks = alt.Select(p => (p.RefractionK ?? PointPair.StandardK).ToString("0.###", Inv)).Distinct().ToList();
            var eyes = alt.Select(p => (p.EyeHeightM ?? 0).ToString("0.0#", Inv)).Distinct().ToList();
            yield return $"For {(alt.Count == g.Count ? (g.Count == 1 ? "it" : "all of them") : Count(alt.Count, "sightline"))} the apparent altitude of the foresight was computed from the two points' heights " +
                         $"(observer's eye {Join(eyes.Select(e => e + " m").ToList())} above the ground) over a sphere of the ellipsoid's radius of curvature along the line, " +
                         $"with a coefficient of terrestrial refraction k = {Join(ks)} (refraction k·d/2R), its uncertainty from the heights' (atan(√(σhA² + σhB²)/d)) and the distance's, in quadrature; " +
                         "the day-to-day variation of terrestrial refraction is not included.";
        }
    }

    /// <summary>The first version whose phone sightlines record the live heading estimate as their azimuth ± (the
    /// compass trust pack, DECISIONS.md 2026-12-17); earlier ones recorded a fixed working figure.</summary>
    public static readonly Version LiveHeadingSigmaSince = new(1, 23, 0);

    // How the phone readings' ± came about (review 2026-12-18 #2): the azimuth ± recorded with each sightline is the live
    // heading estimate (compass) or the drift model (gyro), so state the recorded range and the model, never a fixed figure.
    private static IEnumerable<string> PhoneUncertaintySentences(IReadOnlyList<Measurement> list, int n)
    {
        var compass = list.Where(m => KindGroup(m.Method) == 0).ToList();
        var gyro = list.Where(m => KindGroup(m.Method) == 1).ToList();
        if (compass.Count == 0 && gyro.Count == 0) yield break;
        string Of(List<Measurement> g, string what) => g.Count == n ? (n == 1 ? $"the sightline {what}" : $"all {n} sightlines {what}") : $"the {Count(g.Count, "sightline")} {what}";

        if (compass.Count > 0)
        {
            var old = compass.Where(m => ParseVersion(m.Method?.AppVersion) is { } v && v < LiveHeadingSigmaSince).ToList();
            int unknown = compass.Count(m => ParseVersion(m.Method?.AppVersion) == null);
            var live = compass.Where(m => ParseVersion(m.Method?.AppVersion) is { } v && v >= LiveHeadingSigmaSince).ToList();
            var text = new StringBuilder();
            text.Append($"For {Of(compass, "read with the phone's compass")} the azimuth ± recorded with {(compass.Count == 1 ? "it" : "each")} is ±{Range(compass.Select(m => m.AzimuthErrDeg))}");
            if (live.Count > 0)
            {
                text.Append(live.Count == compass.Count ? "" : $" (±{Range(live.Select(m => m.AzimuthErrDeg))} for the {Count(live.Count, "sightline")} recorded by AstroTool {LiveHeadingSigmaSince.ToString(3)} or later)");
                text.Append($". From AstroTool {LiveHeadingSigmaSince.ToString(3)} on it is the app's live estimate of the heading's one-sigma uncertainty at the moment of recording, a stated model and not a measured scatter: " +
                            $"the phone's own heading accuracy (or, when it gives none, ±{Deg0(HeadingQualityModel.StatusSigmaDeg(3))}, ±{Deg0(HeadingQualityModel.StatusSigmaDeg(2))}, ±{Deg0(HeadingQualityModel.StatusSigmaDeg(1))} or ±{Deg0(HeadingQualityModel.StatusSigmaDeg(0))} by its magnetometer accuracy status), " +
                            "widened to the heading error a local magnetic disturbance could cause when the measured field differs from the World Magnetic Model's, " +
                            "combined in quadrature with the model's declination uncertainty at the site (NOAA's WMM error model); " +
                            $"after a sight on the Sun, the Moon, a planet, a bright star or a terrain skyline, the smaller of that and the sight's own ± combined with a share of the sensor's error that grows from {(HeadingQualityModel.CalibrationFloorShare * 100).ToString("0", Inv)}% to all of it over {HeadingQualityModel.CalibrationFadeMinutes.ToString("0", Inv)} minutes " +
                            $"(a calibration over {HeadingQualityModel.StaleHours.ToString("0", Inv)} h old, made over {HeadingQualityModel.StaleDistanceKm.ToString("0", Inv)} km away or under a field changed by over {(HeadingQualityModel.StaleFieldFraction * 100).ToString("0", Inv)}% is not counted)");
            }
            if (old.Count > 0)
                text.Append($"{(live.Count > 0 ? "; for" : ". For")} {Count(old.Count, "sightline")} recorded by an earlier version it is a fixed working figure that version set (±{Range(old.Select(m => m.AzimuthErrDeg))}), not the live estimate");
            if (unknown > 0)
                text.Append($"{(live.Count > 0 || old.Count > 0 ? "; for" : ". For")} {Count(unknown, "sightline")} the AstroTool version was not recorded, so whether {(unknown == 1 ? "its ± is" : "their ± is")} the live estimate or a fixed figure is not known");
            text.Append('.');
            yield return text.ToString();
        }
        if (gyro.Count > 0)
            yield return $"For {Of(gyro, "read with the gyro heading")} the azimuth ± recorded with {(gyro.Count == 1 ? "it" : "each")} is ±{Range(gyro.Select(m => m.AzimuthErrDeg))}, the drift model above at the moment of recording.";
        var phone = compass.Concat(gyro).ToList();
        yield return $"The apparent altitude ± of the phone readings (±{Range(phone.Select(m => m.AltitudeErrDeg))}) is a working figure for a phone's tilt sensor, not a measured scatter.";
    }

    private static Version? ParseVersion(string? v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        // "1.24.0", "1.24.0-beta", "1.24.0+abc": the numeric part.
        int end = 0;
        while (end < v.Length && (char.IsAsciiDigit(v[end]) || v[end] == '.')) end++;
        return Version.TryParse(v[..end].TrimEnd('.'), out var r) ? r : null;
    }

    private static string Deg0(double d) => d.ToString("0", Inv) + "°";

    // Typed azimuths read against magnetic or grid north, and how they were turned to true (feature-gaps item 8).
    private static IEnumerable<string> NorthSentences(IReadOnlyList<Measurement> list, int n)
    {
        var with = list.Where(m => m.Method?.North != null).ToList();
        if (with.Count == 0) yield break;
        foreach (var g in with.GroupBy(m => m.Method!.North!.Type).OrderBy(g => NorthTypes.All.ToList().IndexOf(g.Key)))
        {
            var ns = g.Select(m => m.Method!.North!).ToList();
            string forN = g.Count() == n ? "" : $" ({Count(g.Count(), "sightline")})";
            // Two decimals for a declination, three for a grid convergence (it is exact; a reader may want to check it).
            int dec = NorthTypes.IsGrid(g.Key) ? 3 : 2;
            double lo = ns.Min(x => x.CorrectionDeg), hi = ns.Max(x => x.CorrectionDeg);
            string values = SightlineMethods.Deg(lo, dec) == SightlineMethods.Deg(hi, dec) ? SightlineMethods.Deg(lo, dec)
                : $"{SightlineMethods.Deg(lo, dec)} to {SightlineMethods.Deg(hi, dec)}";
            string models = Join(ns.Select(x => x.Model).Distinct().Take(6).ToList());
            if (g.Key == NorthTypes.Magnetic)
                yield return $"Azimuths{forN} read against magnetic north were turned to true with a magnetic declination of {values} " +
                             $"({models}; ±{Range(ns.Select(x => x.CorrectionErrDeg))}).";
            else if (NorthTypes.IsGrid(g.Key))
                yield return $"Azimuths{forN} given against {NorthTypes.Label(g.Key)} were turned to true by adding the grid convergence at the site, " +
                             $"{values} ({models}); the arc-to-chord correction (under 1″ for lines shorter than about 10 km) was not applied.";
            else
                yield return $"Azimuths{forN} given against {NorthTypes.Label(g.Key)} were corrected by {values} ({models}).";
        }
        yield return "Each converted azimuth keeps its value as read in the log, and its stated uncertainty includes that of the conversion, added in quadrature.";
    }

    // Instrument set-ups oriented by Sun sights (feature-gaps item 7).
    private static IEnumerable<string> ReductionSentences(IReadOnlyList<Measurement> list)
    {
        var red = list.Where(m => m.Method?.Reduction != null).ToList();
        if (red.Count == 0) yield break;
        var setups = red.GroupBy(m => (m.Method!.Reduction!.OrientationDeg, m.Method.Reduction.Sights)).Select(x => x.First().Method!.Reduction!).ToList();
        int lo = setups.Min(r => r.SunSights), hi = setups.Max(r => r.SunSights);
        string sights = (lo == hi ? lo.ToString(Inv) : $"{lo}–{hi}") + (hi == 1 ? " sight" : " sights");
        var scatters = setups.Where(r => r.ScatterDeg != null).Select(r => r.ScatterDeg!.Value).ToList();
        yield return $"{Cap(Count(red.Count, "sightline"))} {(red.Count == 1 ? "was" : "were")} reduced from {Count(setups.Count, "instrument set-up")} oriented by Sun sights " +
                     $"({sights} per set-up): for each sight the Sun's true azimuth was computed for the site and the UT of the sight (topocentric, from the ephemeris below), " +
                     "allowing for the limb pointed at, and the horizontal circle's orientation was taken as the circular mean over the sights" +
                     (scatters.Count > 0 ? $" (scatter, one standard deviation, {Range(scatters)})" : "") +
                     $"; the orientation's uncertainty is ±{Range(setups.Select(r => r.OrientationErrDeg))}, from the scatter or from the stated pointing and timing uncertainties, whichever is larger.";
    }

    private static string MagneticSentence(List<Measurement> g, bool phone)
    {
        var with = g.Where(m => m.Method?.MagneticDeclinationDeg != null).ToList();
        int without = g.Count - with.Count;
        if (with.Count == 0)
            return phone ? "The magnetic declination applied was not recorded."
                         : "Whether a magnetic declination was applied, its value and its source were not recorded.";
        var parts = with.GroupBy(m => m.Method!.MagneticModel ?? "source not recorded")
            .Select(x =>
            {
                string values = Range(x.Select(m => m.Method!.MagneticDeclinationDeg!.Value), signed: true);
                return $"{values} ({x.Key})";
            });
        string text = phone
            ? "Magnetic headings were turned to true with a magnetic declination of " + string.Join("; ", parts) + ", computed by the phone for the site and the day."
            : "A magnetic declination of " + string.Join("; ", parts) + " was applied.";
        if (without > 0) text += $" For {Count(without, "sightline")} it was not recorded.";
        return text;
    }

    private static string CorrectionSentence(List<Measurement> g)
    {
        var known = g.Where(m => m.Method?.HeadingCorrectionDeg != null).ToList();
        if (known.Count == 0) return "Whether a compass correction was in use was not recorded.";
        var none = known.Where(m => Math.Abs(m.Method!.HeadingCorrectionDeg!.Value) <= 1e-9 && Math.Abs(m.Method.TiltCorrectionDeg ?? 0) <= 1e-9).ToList();
        var corrected = known.Except(none).ToList();
        var parts = new List<string>();
        foreach (var c in corrected.GroupBy(m => (H: m.Method!.HeadingCorrectionDeg!.Value, T: m.Method.TiltCorrectionDeg ?? 0, S: m.Method.CorrectionSource ?? "source not recorded")))
        {
            string what = Math.Abs(c.Key.H) > 1e-9 ? $"the compass by {SightlineMethods.Deg(c.Key.H)}" : "";
            if (Math.Abs(c.Key.T) > 1e-9) what += (what.Length > 0 ? " and " : "") + $"the altitude by {SightlineMethods.Deg(c.Key.T)}";
            string src = c.Key.S.StartsWith("heading: ", StringComparison.Ordinal) && !c.Key.S.Contains("; ") ? c.Key.S["heading: ".Length..] : c.Key.S;
            parts.Add($"{what} ({src}{(corrected.Count == g.Count && c.Count() == g.Count ? "" : "; " + Count(c.Count(), "sightline"))})");
        }
        var text = new StringBuilder();
        if (parts.Count > 0) text.Append("The readings were corrected: ").Append(string.Join("; ", parts)).Append('.');
        if (none.Count > 0)
            text.Append(text.Length > 0 ? " " : "").Append(none.Count == g.Count
                ? "No compass or tilt correction (Sun sight or skyline match) was in use."
                : $"No compass or tilt correction was in use for {Count(none.Count, "sightline")}.");
        int unknown = g.Count - known.Count;
        if (unknown > 0) text.Append($" For {Count(unknown, "sightline")} the correction was not recorded.");
        return text.ToString();
    }

    private static string PositionSentence(IReadOnlyList<Measurement> list, int n)
    {
        var parts = new List<string>();
        foreach (var g in list.GroupBy(m => m.Method?.PositionSource))
        {
            string text;
            if (g.Key == SightlineMethods.PositionGps)
            {
                var acc = g.Where(m => m.Method!.GpsAccuracyM != null).Select(m => m.Method!.GpsAccuracyM!.Value).ToList();
                string datum = string.Join(", ", g.Select(m => m.Method!.Datum ?? "datum not recorded").Distinct());
                text = "from the phone's GPS (" + datum + "; " + (acc.Count == 0 ? "accuracy not recorded"
                    : "stated horizontal accuracy ±" + RangeM(acc) + (acc.Count < g.Count() ? $", not recorded for {Count(g.Count() - acc.Count, "sightline")}" : "")) + ")";
            }
            else if (g.Key == null) text = "from a source that was not recorded";
            else
            {
                string datum = string.Join(", ", g.Select(m => m.Method!.Datum).Where(d => d != null).Distinct());
                // "came from coordinates entered by hand…", "came from <whatever was typed>": not "came entered by hand".
                string from = g.Key == SightlineMethods.PositionTyped ? "from coordinates "
                    : g.Key.StartsWith("from ", StringComparison.OrdinalIgnoreCase) ? "" : "from ";
                text = from + g.Key + (datum.Length > 0 ? $" ({datum}; accuracy not recorded)" : " (datum and accuracy not recorded)");
            }
            parts.Add(g.Count() == n ? text : $"{text} for {Count(g.Count(), "sightline")}");
        }
        return "Observer positions came " + Join(parts) + ".";
    }

    // ---------------------------------------------------------------- text helpers

    private static string DateOf(double ut)
    {
        var d = AstroCalendar.FromUtDays(ut);
        return AstroCalendar.DateText(d, d.Calendar == CalendarKind.Julian);
    }

    // Ends a sentence that closes on the user's own words, which may already end in a full stop (QA 2026-12-18: "3 m..").
    private static string Stop(string s) => s.TrimEnd().EndsWith('.') || s.TrimEnd().EndsWith('!') || s.TrimEnd().EndsWith('?') ? s.TrimEnd() : s.TrimEnd() + ".";

    private static string Count(int k, string what) => (k == 1 ? "one" : k.ToString(Inv)) + " " + what + (k == 1 ? "" : "s");

    private static string Cap(string x) => x.Length == 0 ? x : char.ToUpperInvariant(x[0]) + x[1..];

    private static string Minus(string number) => number.StartsWith('-') ? "−" + number[1..] : number;

    private static string Join(IReadOnlyList<string> items) => items.Count switch
    {
        0 => "",
        1 => items[0],
        2 => items[0] + " and " + items[1],
        _ => string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1],
    };

    /// <summary>"1.0°" or "0.5°–1.0°"; signed: "+1.2°" or "+1.1° to +1.3°".</summary>
    private static string Range(IEnumerable<double> values, bool signed = false)
    {
        var v = values.ToList();
        double lo = v.Min(), hi = v.Max();
        string F(double x) => signed ? SightlineMethods.Deg(x) : x.ToString("0.0##", Inv) + "°";
        if (F(lo) == F(hi)) return F(lo);
        return signed ? $"{F(lo)} to {F(hi)}" : $"{F(lo)}–{F(hi)}";
    }

    private static string RangeM(List<double> v)
    {
        string lo = v.Min().ToString("0", Inv), hi = v.Max().ToString("0", Inv);
        return lo == hi ? lo + " m" : $"{lo}–{hi} m";
    }
}
