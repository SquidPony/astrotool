using AstroTool.Core.Sky;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// The historical eclipse tool (DECISIONS.md 2026-12-10 "Historical eclipse tool: ΔT sweeps by turning the site",
/// "ΔT lunar-ephemeris term refitted on 41 records", "Source check of from-memory values"). ΔT model: SMH 2016/2020
/// with the 0.42 s/cy² lunar term. Central windows are absolute ΔT, so the term does not move them; it moves the nominal
/// ΔT, and with it everything quoted "at nominal ΔT" (re-pinned below where the round-4 numbers predate it).
/// Searches are kept to a few days around each eclipse (a century of eclipses costs about 2 s).
/// </summary>
public class HistoricalEclipsesTests(ITestOutputHelper output)
{
    private static readonly GeoLocation Babylon = new(32.55, 44.42);

    private static T Near<T>(GeoLocation site, int year, int month, int day) where T : HistoricalEclipse
    {
        var t = SkyTime.FromCalendar(new CalendarDate(year, month, day, 12));
        bool solar = typeof(T) == typeof(HistoricalSolarEclipse);
        using (DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk))
            return Assert.IsType<T>(Assert.Single(HistoricalEclipses.Find(site, t.AddDays(-2), t.AddDays(2), solar, !solar)));
    }

    private static Observer Obs(GeoLocation g) => new(g.LatitudeDeg, g.LongitudeDeg, g.HeightM);

    private static DeltaTWindow Window(HistoricalSolarEclipse e, double from) =>
        e.CentralWindows.MinBy(w => Math.Abs(w.FromSeconds - from))!;

    // ---------------------------------------------------------------------------------------------------------------
    // The round-4 validation table.
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Babylon_136_BCE_is_total_with_one_central_window()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        var local = AstroCalendar.FromUtDays(e.Greatest.Ut + Babylon.LongitudeDeg / 15 / 24);
        Assert.Equal((-135, 4, 15), (local.Year, local.Month, local.Day));
        Assert.Equal(SiteSolarType.Total, e.Nominal.Type);
        var w = Assert.Single(e.CentralWindows);
        Assert.Equal(SiteSolarType.Total, w.Type);
        Assert.Equal(11256, w.FromSeconds, 2.0);
        Assert.Equal(12179, w.ToSeconds, 2.0);
        Assert.True(w.Probability > 0.95, $"p = {w.Probability}");
        // Maximum at 08:25 sundial time with the Sun 35° up. Round 4 had 08:26: the lunar term (+33 s at 136 BCE)
        // makes every event 33 s earlier on the local clock.
        Assert.Equal(8.423, e.Nominal.Max!.ApparentSolarHours, 0.01);
        Assert.Equal(35.0, e.Nominal.Max.AltitudeDeg, 0.5);
        Assert.Contains("almost certainly total", e.Summary);
    }

    [Fact]
    public void Nineveh_763_BCE_is_a_deep_partial_with_totality_further_out()
    {
        var e = Near<HistoricalSolarEclipse>(new GeoLocation(36.36, 43.15), -762, 6, 15);
        var w = Window(e, 21868);
        Assert.Equal(21868, w.FromSeconds, 5.0);
        Assert.Equal(23686, w.ToSeconds, 5.0);
        Assert.Equal(SiteSolarType.Partial, e.Nominal.Type);
        // Round 4: 0.983 and "2.3σ", with nominal ΔT 21,205 s. The lunar term adds 97 s, which brings the nominal
        // value 97 s nearer the window: 0.986 and (21,868 − 21,302)/294 = 1.9σ.
        Assert.Equal(0.986, e.Nominal.Magnitude, 0.002);
        double away = (w.FromSeconds - e.DeltaTSeconds) / e.SigmaSeconds;
        Assert.Equal(1.92, away, 0.03);
        Assert.Contains("not total unless ΔT is 1.9σ", e.Summary);
    }

    [Theory]
    [InlineData(-1222, 3, 5, 35.60, 35.78, 30857, 31702)]   // Ugarit
    [InlineData(-708, 7, 17, 35.53, 117.02, 20266, 21200)]  // Qufu at SMH 2016's place (refit table)
    [InlineData(-180, 3, 4, 34.35, 108.88, 11828, 12751)]   // Chang'an
    public void Central_windows_of_the_validation_table(int y, int m, int d, double lat, double lon, double from, double to)
    {
        var e = Near<HistoricalSolarEclipse>(new GeoLocation(lat, lon), y, m, d);
        var w = Window(e, from);
        output.WriteLine($"{y}: {w.FromSeconds:F1}–{w.ToSeconds:F1} (nominal {e.DeltaTSeconds:F0} ± {e.SigmaSeconds:F0})");
        Assert.Equal(from, w.FromSeconds, 5.0);
        Assert.Equal(to, w.ToSeconds, 5.0);
    }

    [Fact]
    public void Carbondale_2017_is_total_for_2_min_42_s()
    {
        var e = Near<HistoricalSolarEclipse>(new GeoLocation(37.727, -89.217), 2017, 8, 21);
        Assert.Equal(SiteSolarType.Total, e.Nominal.Seen);
        Assert.Equal(162, e.Nominal.CentralSeconds, 2.0);
        Assert.Equal(1.0315, e.Nominal.Magnitude, 0.0001);
        Assert.Contains(e.CentralWindows, w => w.FromSeconds < e.DeltaTSeconds && e.DeltaTSeconds < w.ToSeconds);
    }

    /// <summary>
    /// Source check: σ at 1223 BCE is 1,119 s (Huber), and the window is unchanged. The note "+1.2σ to +2.0σ" was
    /// worked on the round-4 nominal ΔT (29,506 s); with the lunar term (+164 s) the nominal is 29,670 s and the window
    /// lies at +1.06σ to +1.82σ, still short of +2σ (the +2σ variant is partial).
    /// </summary>
    [Fact]
    public void Ugarit_1223_BCE_needs_one_to_two_sigma_for_totality()
    {
        var e = Near<HistoricalSolarEclipse>(new GeoLocation(35.60, 35.78), -1222, 3, 5);
        Assert.Equal(1119, e.SigmaSeconds, 2.0);
        var w = Window(e, 30857);
        Assert.Equal(1.06, (w.FromSeconds - e.DeltaTSeconds) / e.SigmaSeconds, 0.02);
        Assert.Equal(1.82, (w.ToSeconds - e.DeltaTSeconds) / e.SigmaSeconds, 0.02);
        Assert.Equal(SiteSolarType.Partial, e.Variants[3].Type);
        Assert.Equal(SiteSolarType.Partial, e.Variants[4].Type);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // ΔT as a turn of the site, against a real change of the engine's ΔT.
    // ---------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(-135, 4, 15, 32.55, 44.42, -2000)]
    [InlineData(-135, 4, 15, 32.55, 44.42, 0)]
    [InlineData(-135, 4, 15, 32.55, 44.42, 1500)]
    [InlineData(-762, 6, 15, 36.36, 43.15, -2000)]
    [InlineData(-762, 6, 15, 36.36, 43.15, 0)]
    [InlineData(-762, 6, 15, 36.36, 43.15, 1500)]
    public void Turning_the_site_equals_shifting_the_engines_DeltaT(int y, int m, int d, double lat, double lon, double shift)
    {
        var site = new GeoLocation(lat, lon);
        var near = SkyTime.FromCalendar(new CalendarDate(y, m, d, 12));
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var c = HistoricalEclipses.SolarAt(site, near, shift)!;
        LocalSolarEclipseInfo engine;
        using (DeltaT.ShiftOnThisThread(shift))
            engine = AE.SearchLocalSolarEclipse(new AstroTime(near.Ut - 3), Obs(site));
        output.WriteLine($"{y} δ {shift}: ours {c.Type}, begin {c.Begin!.Ut}, end {c.End!.Ut}, alt {c.Max!.AltitudeDeg:F3}; engine {engine.kind}, " +
            $"{(c.Begin.Ut.Ut - engine.partial_begin.time.ut) * 86400:F2} s, {(c.End.Ut.Ut - engine.partial_end.time.ut) * 86400:F2} s, alt {engine.peak.altitude:F3}");
        Assert.Equal(engine.kind.ToString(), c.Type.ToString());
        Assert.Equal(engine.partial_begin.time.ut, c.Begin.Ut.Ut, 1.0 / 86400);
        Assert.Equal(engine.partial_end.time.ut, c.End.Ut.Ut, 1.0 / 86400);
        Assert.Equal(engine.peak.altitude, c.Max.AltitudeDeg, 0.02);
    }

    [Fact]
    public void Variants_are_nominal_plus_n_sigma_and_the_site_turns_west()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        Assert.Equal(0.0041781, HistoricalEclipses.RotationDegPerSecond, 7);
        for (int i = 0; i < 5; i++)
        {
            var v = e.Variants[i];
            Assert.Equal((i - 2) * e.SigmaSeconds, v.ShiftSeconds, 9);
            Assert.Equal(e.DeltaTSeconds + v.ShiftSeconds, v.DeltaTSeconds, 9);
            Assert.Equal(-HistoricalEclipses.RotationDegPerSecond * v.ShiftSeconds, v.SiteShiftDeg, 12);
            // Mean time − sundial time = − the equation of time, at each moment.
            foreach (var mo in new[] { v.Begin, v.Max, v.End })
            {
                double eot = TimeSystems.EquationOfTimeMinutes(mo!.Ut, Babylon) / 60;
                double diff = TimeSystems.Wrap24(mo.MeanSolarHours - mo.ApparentSolarHours + 12) - 12;
                Assert.Equal(-eot, diff, 2.0 / 3600);
            }
        }
        // A larger ΔT puts the same TT at an earlier UT: maximum moves earlier by about the shift.
        double moved = (e.Variants[4].Max!.Ut - e.Nominal.Max!.Ut) * 86400;
        Assert.InRange(moved, -2 * e.SigmaSeconds - 60, -2 * e.SigmaSeconds + 60);

        // Lunar contacts are fixed in TT: each moment's UT is exactly the nominal one minus the shift.
        var l = Near<HistoricalLunarEclipse>(Babylon, -720, 3, 19);
        foreach (var v in l.Variants)
            for (int k = 0; k < l.Contacts.Count; k++)
                Assert.Equal(l.Nominal.Moments[k].Ut.Ut - v.ShiftSeconds / 86400, v.Moments[k].Ut.Ut, 9);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Magnitude, obscuration, horizon.
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Magnitude_and_obscuration()
    {
        var ny = new GeoLocation(40.71, -74.01);
        var partial = Near<HistoricalSolarEclipse>(ny, 2017, 8, 21);
        var engine = AE.SearchLocalSolarEclipse(new AstroTime(partial.Greatest.Ut - 1), Obs(ny));
        Assert.Equal(SiteSolarType.Partial, partial.Nominal.Type);
        Assert.Equal(engine.obscuration, partial.Nominal.Obscuration, 0.001);
        Assert.InRange(partial.Nominal.Magnitude, 0.5, 1);

        var total = Near<HistoricalSolarEclipse>(new GeoLocation(37.727, -89.217), 2017, 8, 21).Nominal;
        Assert.Equal(1, total.Obscuration);
        Assert.True(total.Magnitude > 1);

        var annular = Near<HistoricalSolarEclipse>(new GeoLocation(35.08, -106.65), 2023, 10, 14).Nominal;   // Albuquerque
        Assert.Equal(SiteSolarType.Annular, annular.Type);
        Assert.True(annular.Magnitude < 1);
        Assert.Equal(annular.Magnitude * annular.Magnitude, annular.Obscuration, 12);
    }

    [Fact]
    public void The_Sun_setting_during_the_eclipse()
    {
        // 28 May 585 BCE on the Halys (40° N 34.5° E): maximum with the Sun up, sunset before last contact.
        var halys = Near<HistoricalSolarEclipse>(new GeoLocation(40, 34.5), -584, 5, 28).Nominal;
        Assert.True(halys.Max!.Up);
        Assert.NotNull(halys.Horizon);
        Assert.False(halys.Rising);
        Assert.True(halys.Max.Ut < halys.Horizon!.Ut && halys.Horizon.Ut < halys.End!.Ut);

        // Further east (40° N 50° E) the maximum is below the horizon: the largest phase seen is the one at sunset.
        var east = Near<HistoricalSolarEclipse>(new GeoLocation(40, 50), -584, 5, 28);
        var n = east.Nominal;
        Assert.False(n.Max!.Up);
        Assert.Equal(SiteSolarType.Partial, n.Seen);
        Assert.True(n.SeenMagnitude < n.Magnitude, $"{n.SeenMagnitude} vs {n.Magnitude}");
        Assert.Contains("at sunset (maximum below the horizon)", east.Summary);

        // At 48° E the Sun is just up at maximum, its refracted centre a little below 0°: "Sun 0° up", never "-0°".
        var edge = Near<HistoricalSolarEclipse>(new GeoLocation(40, 48), -584, 5, 28);
        Assert.Contains("Sun 0° up", edge.Summary);
        Assert.DoesNotContain("-0°", edge.Summary);
    }

    [Fact]
    public void An_eclipse_wholly_at_night_is_found_but_not_seen()
    {
        // 21 Aug 2017 from southern India (13.2° N 76.1° E), where the shadow axis leaves the Earth on the night side.
        var e = Near<HistoricalSolarEclipse>(new GeoLocation(13.2, 76.1), 2017, 8, 21);
        Assert.NotEqual(SiteSolarType.None, e.Nominal.Type);
        Assert.All(e.Variants, v => Assert.Equal(SiteSolarType.None, v.Seen));
        Assert.Contains("Sun below the horizon", e.Summary);
        Assert.False(e.SeenInAnyVariant);   // what the card's "Seen here only" filters on
    }

    /// <summary>
    /// A central window with the Sun up at both ends and down between (round-14 review doubt): the total eclipse of
    /// 20 Mar 2015, whose path ended at the North Pole with the Sun on the horizon (equinox), seen from 89.3° N 153° W.
    /// So near the pole every ΔT in the ± 2 h search keeps the site in the umbra, while the Earth's turn carries it round
    /// a 78 km circle on which the Sun's refracted centre at mid-eclipse is at −0.28° near nominal ΔT (local midnight) and
    /// −0.20° at ± 2 h, against −0.215° for the upper limb on a flat horizon: up at both ends of the range, down in the
    /// middle (a margin of a few hundredths of a degree: a change of refraction or ephemeris can move the gap's ends).
    /// CentralWindows must give two stretches, each ended by the horizon on its inner side, with the Sun up inside each
    /// and down in the gap.
    /// </summary>
    [Fact]
    public void A_window_with_the_Sun_up_at_both_ends_and_down_between_gives_two_stretches()
    {
        var site = new GeoLocation(89.3, -153);
        var e = Near<HistoricalSolarEclipse>(site, 2015, 3, 20);
        Assert.Equal(EclipseKind.Total, e.GlobalKind);
        Assert.Equal(7200, e.SearchHalfRangeSeconds);
        Assert.Equal(2, e.CentralWindows.Count);
        var (a, b) = (e.CentralWindows[0], e.CentralWindows[1]);
        Assert.True(a.OpenLow && a.HorizonLow == null && a.HorizonHigh == "sunrise" && !a.OpenHigh);
        Assert.True(b.OpenHigh && b.HorizonHigh == null && b.HorizonLow == "sunset" && !b.OpenLow);
        Assert.All(e.CentralWindows, w => Assert.Equal(SiteSolarType.Total, w.Type));
        // The ends of the gap, ΔT from nominal (this tool's values, 2026-12-17).
        Assert.Equal(-6563, a.ToSeconds - e.DeltaTSeconds, 5.0);
        Assert.Equal(6268, b.FromSeconds - e.DeltaTSeconds, 5.0);

        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        SolarCircumstances At(double dt) => HistoricalEclipses.SolarAt(site, e.Greatest, dt - e.DeltaTSeconds)!;
        foreach (var inside in new[] { (a.FromSeconds + a.ToSeconds) / 2, (b.FromSeconds + b.ToSeconds) / 2 })
        {
            var c = At(inside);
            Assert.Equal(SiteSolarType.Total, c.Type);
            Assert.True(c.Max!.Up);
            Assert.Equal(SiteSolarType.Total, c.Seen);
        }
        var gap = At((a.ToSeconds + b.FromSeconds) / 2);
        Assert.Equal(SiteSolarType.Total, gap.Type);   // still in the umbra, but the Sun is down
        Assert.False(gap.Max!.Up);
        // A flat horizon given as a record (apparent altitude 0) gives the same two pieces.
        var rs = HistoricalEclipses.Constrain(e, new EclipseRecord(RecordKind.Central, site) { HorizonAltDeg = 0 });
        Assert.Equal(2, rs.Count);
        Assert.Equal(a.ToSeconds, rs[0].ToSeconds, 1.0);
        Assert.Equal(b.FromSeconds, rs[1].FromSeconds, 1.0);
    }

    /// <summary>
    /// Rome, annular eclipse of 6 Oct 350 BCE: the path is crossed at sunrise, and the Sun is up for only the first
    /// part of the ΔT range (the stretch is off-centre: the unclipped range, seen with a horizon 20° down, is
    /// 19,550–21,994 s, and the Sun is down at its middle). Round 14 fixed CentralWindows to keep such a stretch.
    /// </summary>
    [Fact]
    public void A_window_clipped_by_sunrise_keeps_its_Sun_up_stretch()
    {
        var rome = new GeoLocation(41.9, 12.5);
        var e = Near<HistoricalSolarEclipse>(rome, -349, 10, 6);
        var w = Assert.Single(e.CentralWindows);
        Assert.Equal(SiteSolarType.Annular, w.Type);
        Assert.Equal(19550, w.FromSeconds, 5.0);
        Assert.Equal(20246, w.ToSeconds, 5.0);
        Assert.Null(w.HorizonLow);
        Assert.Equal("sunrise", w.HorizonHigh);
        Assert.False(w.OpenLow || w.OpenHigh);

        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var raw = Assert.Single(HistoricalEclipses.Constrain(e, new EclipseRecord(RecordKind.Central, rome) { HorizonAltDeg = -20 }));
        double mid = (raw.FromSeconds + raw.ToSeconds) / 2;
        Assert.True(mid > w.ToSeconds);
        var atMid = HistoricalEclipses.SolarAt(rome, e.Greatest, mid - e.DeltaTSeconds)!;
        Assert.Equal(SiteSolarType.Annular, atMid.Type);
        Assert.False(atMid.Max!.Up);
        var inside = HistoricalEclipses.SolarAt(rome, e.Greatest, (w.FromSeconds + w.ToSeconds) / 2 - e.DeltaTSeconds)!;
        Assert.Equal(SiteSolarType.Annular, inside.Seen);
        Assert.True(inside.Max!.Up);
    }

    /// <summary>At a horizon edge of a window the Sun's airless altitude at mid-eclipse is the flat-horizon limit, −0.83°.</summary>
    [Theory]
    [InlineData(-349, 10, 6, 20246, "sunrise")]
    [InlineData(-218, 9, 27, 17661.5, "sunset")]
    public void A_horizon_edge_has_the_Sun_on_the_horizon(int y, int m, int d, double edge, string which)
    {
        var rome = new GeoLocation(41.9, 12.5);
        var e = Near<HistoricalSolarEclipse>(rome, y, m, d);
        var w = e.CentralWindows.Single(x => x.HorizonLow == which || x.HorizonHigh == which);
        double at = w.HorizonLow == which ? w.FromSeconds : w.ToSeconds;
        Assert.Equal(edge, at, 5.0);
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        double shift = at - e.DeltaTSeconds;
        var c = HistoricalEclipses.SolarAt(rome, e.Greatest, shift)!;
        double airless;
        using (DeltaT.ShiftOnThisThread(shift))
        {
            var t = new AstroTime(c.Max!.Ut.Ut);
            var eq = AE.Equator(Body.Sun, t, Obs(rome), EquatorEpoch.OfDate, Aberration.Corrected);
            airless = AE.Horizon(t, Obs(rome), eq.ra, eq.dec, Refraction.None).altitude;
        }
        output.WriteLine($"{y} {which}: edge {at:F1}, Sun airless {airless:F3}°");
        Assert.Equal(HistoricalEclipses.HorizonAltDeg, airless, 0.05);
    }

    /// <summary>
    /// 3 Nov 2013 (hybrid): about 99.5 min before greatest eclipse the path is under 10 km wide (27.28° N 61.00° W,
    /// path limits from <see cref="HistoricalEclipses.CentralPath"/>). The 20 s ΔT scan plus refinement must not step over it.
    /// </summary>
    [Fact]
    public void A_path_under_10_km_wide_still_gives_a_window()
    {
        var site = new GeoLocation(27.275, -61.003);
        var e = Near<HistoricalSolarEclipse>(site, 2013, 11, 3);
        var path = HistoricalEclipses.CentralPath(e, -61, 3, 26, 29);
        var p = path.MinBy(q => Math.Abs(q.LatDeg - site.LatitudeDeg) + Math.Abs(q.LonDeg - site.LongitudeDeg))!;
        double widthKm = 6371 * Math.PI / 180 * Math.Sqrt(Math.Pow(p.LeftLatDeg!.Value - p.RightLatDeg!.Value, 2)
            + Math.Pow((p.LeftLonDeg!.Value - p.RightLonDeg!.Value) * Math.Cos(site.LatitudeDeg * Math.PI / 180), 2));
        output.WriteLine($"path point {p.MinutesFromGreatest} min: width {widthKm:F1} km; windows " +
            string.Join("; ", e.CentralWindows.Select(w => $"{w.FromSeconds:F1}–{w.ToSeconds:F1} {w.Type}")));
        Assert.InRange(widthKm, 1, 10);
        var win = Assert.Single(e.CentralWindows);
        Assert.InRange(win.ToSeconds - win.FromSeconds, 1, 120);
        Assert.InRange(e.DeltaTSeconds, win.FromSeconds, win.ToSeconds);   // the site is on the nominal axis
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Lunar eclipses.
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// 19 Mar 721 BCE at Babylon: total, umbral magnitude 1.53, all contacts up at all five ΔT. Round 4 had U1 19:47 and
    /// U4 23:33 local mean time; the lunar term (+96 s at 721 BCE) makes them 1.6 min earlier: 19:45 and 23:32.
    /// </summary>
    [Fact]
    public void Babylon_721_BCE_lunar_eclipse()
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, -720, 3, 19);
        Assert.Equal(EclipseKind.Total, e.Kind);
        Assert.Equal(1.53, e.UmbralMagnitude, 0.005);
        int u1 = e.Contacts.ToList().FindIndex(c => c.Code == "U1"), u4 = e.Contacts.ToList().FindIndex(c => c.Code == "U4");
        Assert.Equal(19 + 45.4 / 60, e.Nominal.Moments[u1].MeanSolarHours, 1.0 / 60);
        Assert.Equal(23 + 31.9 / 60, e.Nominal.Moments[u4].MeanSolarHours, 1.0 / 60);
        Assert.All(e.Variants, v => Assert.All(v.Moments, mo => Assert.True(mo.Up)));
    }

    [Fact]
    public void New_York_2025_lunar_eclipse()
    {
        var e = Near<HistoricalLunarEclipse>(new GeoLocation(40.71, -74.01), 2025, 3, 14);
        var greatest = SkyTime.FromCalendar(new CalendarDate(2025, 3, 14, 6, 58, 46));
        Assert.Equal(0, (e.Greatest - greatest) * 86400, 3.0);
        Assert.Equal(1.184, e.UmbralMagnitude, 0.001);
    }

    /// <summary>
    /// 23 Aug 190 BCE at Babylon (SMH 2016 table S13: the Moon rose eclipsed): the summary says so, and the range of ΔT
    /// with the Moon up at maximum ends where its airless altitude at maximum is −0.83°.
    /// </summary>
    [Fact]
    public void A_lunar_eclipse_in_progress_at_moonrise()
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, -189, 8, 23);
        Assert.Contains("Moon rises eclipsed, between", e.Summary);
        var w = e.MaxUpWindows.Single(x => !x.OpenHigh);
        Assert.True(w.ToSeconds < e.DeltaTSeconds);   // at nominal ΔT the maximum is still below the horizon
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        double shift = w.ToSeconds - e.DeltaTSeconds, airless;
        using (DeltaT.ShiftOnThisThread(shift))
        {
            var t = new AstroTime(e.Greatest.Ut - shift / 86400);
            var eq = AE.Equator(Body.Moon, t, Obs(Babylon), EquatorEpoch.OfDate, Aberration.None);
            airless = AE.Horizon(t, Obs(Babylon), eq.ra, eq.dec, Refraction.None).altitude;
        }
        Assert.Equal(HistoricalEclipses.HorizonAltDeg, airless, 0.05);
    }

    [Fact]
    public void The_Moons_altitude_at_maximum_matches_a_real_DeltaT_shift()
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, -720, 3, 19);
        int max = e.Contacts.ToList().FindIndex(c => c.Code == "Max");
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        foreach (var v in new[] { e.Variants[0], e.Variants[4] })
        {
            var mo = v.Moments[max];
            using (DeltaT.ShiftOnThisThread(v.ShiftSeconds))
            {
                var t = new AstroTime(mo.Ut.Ut);
                var eq = AE.Equator(Body.Moon, t, Obs(Babylon), EquatorEpoch.OfDate, Aberration.None);
                double alt = AE.Horizon(t, Obs(Babylon), eq.ra, eq.dec, Refraction.Normal).altitude;
                Assert.Equal(alt, mo.AltitudeDeg, 0.001);
            }
        }
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Find: order, bounds, cancel, progress, odd places and epochs.
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Find_is_sorted_bounded_cancellable_and_reports_progress()
    {
        var from = SkyTime.FromCalendar(new CalendarDate(2000, 1, 1));
        var to = SkyTime.FromCalendar(new CalendarDate(2004, 1, 1));
        var progress = new List<double>();
        var list = HistoricalEclipses.Find(Babylon, from, to, true, true, progress.Add);
        Assert.True(list.Count >= 15, $"{list.Count} eclipses");
        Assert.All(list, e => Assert.InRange(e.Greatest.Ut, from.Ut, to.Ut));
        for (int i = 1; i < list.Count; i++) Assert.True(list[i - 1].Greatest <= list[i].Greatest);
        Assert.Contains(list, e => e.IsSolar);
        Assert.Contains(list, e => !e.IsSolar);
        Assert.Equal(1, progress[^1]);
        Assert.All(progress, p => Assert.InRange(p, 0, 1));

        using var cts = new CancellationTokenSource();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            HistoricalEclipses.Find(Babylon, from, from.AddDays(365.25 * 100), true, true, _ => cts.Cancel(), cts.Token));
        Assert.True(sw.ElapsedMilliseconds < 2000, $"{sw.ElapsedMilliseconds} ms");
    }

    [Theory]
    [InlineData(-89.9, 0, 2000)]
    [InlineData(78, 15, 1900)]
    [InlineData(0, 179.99, 2000)]
    [InlineData(-30, -179.99, 1500)]
    [InlineData(35, 45, -9499)]   // 9500 BCE: ΔT ± 6 h searched
    [InlineData(35, 45, 3000)]
    public void Find_runs_clean_at_odd_places_and_epochs(double lat, double lon, int year)
    {
        // 20 years each (about 50 eclipses); the full centuries ran clean in the round-4 harness.
        var from = SkyTime.FromCalendar(new CalendarDate(year, 1, 1));
        var list = HistoricalEclipses.Find(new GeoLocation(lat, lon), from, from.AddDays(365.25 * 20), true, true);
        Assert.True(list.Count > 30);
        Assert.All(list, e => Assert.False(string.IsNullOrEmpty(e.Summary)));
        Assert.All(list.OfType<HistoricalSolarEclipse>(), e => Assert.Equal(5, e.Variants.Count));
        Assert.All(list.OfType<HistoricalLunarEclipse>(), e => Assert.Equal(5, e.Variants.Count));
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The refit regression: central windows of the SMH 2016 records at the sites printed in their supplement.
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// The 14 printed-site records of DECISIONS.md "ΔT lunar-ephemeris term refitted on 41 records" (rows marked *),
    /// "Ours" column, within 25 s. NaN: a limit the table does not give (one-sided records; 71 CE uses Chaeroneia for
    /// the lower limit and Athens for the upper).
    /// </summary>
    [Theory]
    [InlineData(-708, 35.53, 117.02, 20266, 21200)]
    [InlineData(-180, 34.35, 108.88, 11828, 12751)]
    [InlineData(-135, 32.55, 44.42, 11256, 12179)]
    [InlineData(71, 38.40, 22.90, 9442, double.NaN)]
    [InlineData(71, 37.98, 23.73, double.NaN, 9841)]
    [InlineData(454, 32.03, 118.78, 6078, 7902)]
    [InlineData(761, 34.27, 108.90, 1710, 3282)]
    [InlineData(1124, 58.50, 31.33, 977, 2703)]
    [InlineData(1133, 48.34, 13.37, 535, 1736)]
    [InlineData(1133, 48.37, 10.90, -45, 1157)]
    [InlineData(1241, 48.34, 13.37, 443, 1392)]
    [InlineData(1241, 53.60, 9.48, 615, 1620)]
    [InlineData(1361, 31.00, 121.22, 514, 1774)]
    [InlineData(1560, 40.22, -8.42, -492, 211)]
    [InlineData(1575, 31.00, 121.22, double.NaN, 1384)]
    public void Refit_regression_against_SMH_2016_printed_sites(int year, double lat, double lon, double low, double high)
    {
        List<HistoricalEclipse> list;
        using (DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk))
            list = HistoricalEclipses.Find(new GeoLocation(lat, lon), SkyTime.FromCalendar(new CalendarDate(year, 1, 1)),
                SkyTime.FromCalendar(new CalendarDate(year + 1, 1, 1)), true, false);
        var windows = list.OfType<HistoricalSolarEclipse>().SelectMany(e => e.CentralWindows).ToList();
        var w = windows.MinBy(x => (double.IsNaN(low) ? 0 : Math.Abs(x.FromSeconds - low)) + (double.IsNaN(high) ? 0 : Math.Abs(x.ToSeconds - high)))!;
        output.WriteLine($"{year} {lat},{lon}: {w.FromSeconds:F1}–{w.ToSeconds:F1}");
        if (!double.IsNaN(low)) Assert.Equal(low, w.FromSeconds, 25.0);
        if (!double.IsNaN(high)) Assert.Equal(high, w.ToSeconds, 25.0);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // The path sketch.
    // ---------------------------------------------------------------------------------------------------------------

    /// <summary>ΔT at which a path limit (at nominal ΔT) passes over the site: its longitude there, turned by the shift.</summary>
    private static List<double> LimitDeltaTs(HistoricalSolarEclipse e, List<PathPoint> path, GeoLocation site)
    {
        var result = new List<double>();
        foreach (bool left in new[] { true, false })
        {
            var pts = path.Where(p => (left ? p.LeftLatDeg : p.RightLatDeg) != null)
                .Select(p => left ? (Lat: p.LeftLatDeg!.Value, Lon: p.LeftLonDeg!.Value) : (Lat: p.RightLatDeg!.Value, Lon: p.RightLonDeg!.Value)).ToList();
            for (int i = 1; i < pts.Count; i++)
            {
                var (a, b) = (pts[i - 1], pts[i]);
                if ((a.Lat - site.LatitudeDeg) * (b.Lat - site.LatitudeDeg) > 0) continue;
                double lon = a.Lon + (b.Lon - a.Lon) * (site.LatitudeDeg - a.Lat) / (b.Lat - a.Lat);
                result.Add(e.DeltaTSeconds + (site.LongitudeDeg - lon) / HistoricalEclipses.RotationDegPerSecond);
                break;
            }
        }
        result.Sort();
        return result;
    }

    [Fact]
    public void Central_path_limits_reproduce_the_windows()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        var path = HistoricalEclipses.CentralPath(e, Babylon.LongitudeDeg, 20, 25, 50);
        var limits = LimitDeltaTs(e, path, Babylon);
        output.WriteLine("136 BCE: " + string.Join(", ", limits.Select(x => x.ToString("F1"))));
        Assert.Equal(2, limits.Count);
        Assert.Equal(11256, limits[0], 2.0);
        Assert.Equal(12179, limits[1], 2.0);
        // The axis point at greatest eclipse is the engine's central point.
        var p0 = path.Single(p => p.MinutesFromGreatest == 0);
        Assert.Equal(46.845, p0.LatDeg, 0.001);
        Assert.Equal(58.923, p0.LonDeg, 0.001);
        Assert.Equal(e.CentralLatDeg!.Value, p0.LatDeg, 0.001);
        Assert.Equal(e.CentralLonDeg!.Value, p0.LonDeg, 0.001);

        var rb = new GeoLocation(48.34, 13.37);
        var e1133 = Near<HistoricalSolarEclipse>(rb, 1133, 8, 2);
        var l1133 = LimitDeltaTs(e1133, HistoricalEclipses.CentralPath(e1133, rb.LongitudeDeg, 20, 40, 55), rb);
        output.WriteLine("1133: " + string.Join(", ", l1133.Select(x => x.ToString("F1"))));
        Assert.Equal(535, l1133[0], 2.0);
        Assert.Equal(1736, l1133[1], 2.0);
    }

    [Fact]
    public void Central_path_of_a_partial_eclipse_is_empty_and_crossing_180_is_continuous()
    {
        var partial = Near<HistoricalSolarEclipse>(Babylon, 2011, 1, 4);
        Assert.Equal(EclipseKind.Partial, partial.GlobalKind);
        Assert.Empty(HistoricalEclipses.CentralPath(partial, 44, 60, -90, 90));

        var e2009 = Near<HistoricalSolarEclipse>(new GeoLocation(24.8, 141.3), 2009, 7, 22);
        var path = HistoricalEclipses.CentralPath(e2009, 180, 60, -60, 60);
        Assert.Contains(path, p => p.LonDeg < 180);
        Assert.Contains(path, p => p.LonDeg > 180);
        double jump = path.Zip(path.Skip(1)).Max(z => Math.Abs(z.Second.LonDeg - z.First.LonDeg));
        Assert.True(jump < 3, $"jump {jump}°");
        foreach (var p in path.Where(p => p.LeftLonDeg != null))
            Assert.True(Math.Abs(p.LeftLonDeg!.Value - p.LonDeg) < 5 && Math.Abs(p.RightLonDeg!.Value - p.LonDeg) < 5);
    }
}
