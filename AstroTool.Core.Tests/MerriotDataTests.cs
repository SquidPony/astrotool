using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// Dr. Ivy Merriot's dissertation (2014, MSU; printed page numbers) against the engine: her Table 6.1 (Capella), the pole
/// stars of Image 6.7, Robinson's targets as she reproduces them (Image 5.4) and her epochs. Where the engine differs
/// from a printed number the difference itself is pinned and recorded as a question for her (PROGRESS.md, "Merriot 2014
/// in the medicine-wheel card"); nothing of hers is corrected. Reading notes: docs/research/medicine-wheels.md.
/// </summary>
public class MerriotDataTests
{
    private readonly ITestOutputHelper _out;
    public MerriotDataTests(ITestOutputHelper o) => _out = o;

    private static MedicineWheelSite Site => MedicineWheelData.BighornMerriot;
    private static double SitePressure => MedicineWheels.SitePressure(Site);
    private static MerriotCapellaRow Row(int year) => Merriot2014.CapellaTable.First(r => r.Year == year);

    [Fact]
    public void Data_cites_pages_and_every_star_is_in_the_catalogue()
    {
        Assert.All(Merriot2014.Claims, c => Assert.False(string.IsNullOrWhiteSpace(c.Page)));
        Assert.All(Merriot2014.PoleStars, p => Assert.NotNull(SkyCatalog.Star(p.Id)));
        foreach (var l in Site.Alignments)
        {
            Assert.Contains("Eddy 1974", l.Source);
            if (l.ClaimTarget is { } id && id.StartsWith("hip:")) Assert.NotNull(MedicineWheels.Target(id));
        }
        foreach (var k in Site.SourceKeys) Assert.NotNull(MedicineWheelData.Source(k));
        Assert.Equal(44.8256, Merriot2014.LatitudeDeg, 4); // 44°49′32″, p. 135
        Assert.Equal(13, Merriot2014.CapellaTable.Count);
        Assert.Equal(2, MedicineWheelData.DataSets.Count);
    }

    [Fact]
    public void Capella_north_horizon_column_is_the_geometric_altitude_below_the_horizon_and_refracted_above()
    {
        // Table 6.1, "Altitude above N horizon": Capella's lower culmination. Where the star stays below the horizon
        // even with refraction, her values equal the engine's true (unrefracted) altitude to 0.01°; where refraction
        // lifts it above (2000, 3000, 3800) they equal the apparent altitude with standard sea-level refraction, as
        // planetarium software shows it.
        foreach (var r in Merriot2014.CapellaTable)
        {
            var c = Merriot2014.Capella(r.Year, Merriot2014.LatitudeDeg, SitePressure);
            double seaLevel = c.LowerTrueAltDeg + Archaeo.RefractionForTrue(c.LowerTrueAltDeg);
            _out.WriteLine($"{r.Label}: δ {c.DecDeg:F3}°; lower culmination true {c.LowerTrueAltDeg:+0.00;-0.00}°, sea-level apparent {seaLevel:+0.00;-0.00}°, at 710 hPa {c.LowerApparentAltDeg:+0.00;-0.00}°; Merriot {r.NorthAltDeg:+0.00;-0.00}°");
        }
        foreach (int y in new[] { -2999, -1999, -999, 1, 500, 1000, 4500, 5000 })
            Assert.InRange(Merriot2014.Capella(y, Merriot2014.LatitudeDeg, SitePressure).LowerTrueAltDeg - Row(y).NorthAltDeg, -0.05, 0.05);
        foreach (int y in new[] { 2000, 3000, 3800 })
        {
            var c = Merriot2014.Capella(y, Merriot2014.LatitudeDeg, SitePressure);
            double seaLevel = c.LowerTrueAltDeg + Archaeo.RefractionForTrue(c.LowerTrueAltDeg);
            Assert.InRange(seaLevel - Row(y).NorthAltDeg, -0.06, 0.06);
        }
        // Differences recorded as questions: AD 4000 printed +0°52.5′, the engine −0°52.6′ (same size, opposite sign:
        // a dropped minus?); AD 6000 printed −8°03.5′, the engine −8°30′ (0.45° apart).
        Assert.InRange(Merriot2014.Capella(4000, Merriot2014.LatitudeDeg, SitePressure).LowerTrueAltDeg + Row(4000).NorthAltDeg, -0.03, 0.03);
        Assert.InRange(Merriot2014.Capella(6000, Merriot2014.LatitudeDeg, SitePressure).LowerTrueAltDeg - Row(6000).NorthAltDeg, -0.55, -0.35);
    }

    [Fact]
    public void Capella_zenith_column_runs_about_a_degree_below_the_upper_culmination()
    {
        // Table 6.1, "Zenith above the Wheel": every printed value is 1.0°–1.9° lower than Capella's altitude at upper
        // culmination (90° − |φ − δ|), so it is not that quantity (a reading off the meridian? a question for her). Her
        // conclusions from it hold in the engine: Capella is nearest the zenith in AD 3800 of the table's years
        // (0.05° from it here), and from AD 500 to 4500 it culminates within about 2° of the zenith (her "less than 3°").
        var diffs = new List<double>();
        foreach (var r in Merriot2014.CapellaTable)
        {
            var c = Merriot2014.Capella(r.Year, Merriot2014.LatitudeDeg, SitePressure);
            diffs.Add(c.UpperAltDeg - r.ZenithAltDeg);
            _out.WriteLine($"{r.Label}: zenith distance {c.ZenithDistanceDeg:+0.00;-0.00}° (+ = south), upper culmination {c.UpperAltDeg:F2}°; Merriot {r.ZenithAltDeg:F2}° (difference {c.UpperAltDeg - r.ZenithAltDeg:+0.00;-0.00})");
        }
        Assert.All(diffs, d => Assert.InRange(d, 0.95, 1.9));
        var nearest = Merriot2014.CapellaTable.MinBy(r => Math.Abs(Merriot2014.Capella(r.Year, Merriot2014.LatitudeDeg, SitePressure).ZenithDistanceDeg))!;
        Assert.Equal(3800, nearest.Year);
        for (int y = 500; y <= 4500; y += 100)
            Assert.InRange(Math.Abs(Merriot2014.Capella(y, Merriot2014.LatitudeDeg, SitePressure).ZenithDistanceDeg), 0, 2.2);
    }

    [Fact]
    public void Capella_constants_compared()
    {
        // p. 133: ecliptic latitude 22.53°; proper motion 0.0752″/yr in RA, 0.4268″/yr in declination.
        var cap = SkyCatalog.Star("hip:24608")!;
        double beta = Merriot2014.EclipticJ2000(cap).LatDeg;
        _out.WriteLine($"Capella β (J2000) {beta:F3}° (Merriot 22.53°); pm {cap.PmRaMas} / {cap.PmDecMas} mas/yr");
        Assert.InRange(beta - Merriot2014.CapellaEclipticLatitudeDeg, 0.30, 0.36); // a question for her
        Assert.InRange(Math.Abs(cap.PmRaMas - Merriot2014.CapellaPmRaArcsec * 1000), 0, 0.5);
        Assert.InRange(Math.Abs(Math.Abs(cap.PmDecMas) - Merriot2014.CapellaPmDecArcsec * 1000), 0, 0.5);
    }

    [Fact]
    public void Pole_stars_of_Image_6_7_reach_the_pole_within_one_cycle()
    {
        var (rows, _, _) = Merriot2014.PoleRing(MedicineWheelData.Bighorn);
        foreach (var r in rows)
            _out.WriteLine($"{r.Entry.Name}: nearest the pole {AstroCalendar.YearText((int)Math.Round(r.Approach.Year))}, {r.Approach.MinPolarDistanceDeg:F2}°; λ {r.Approach.EclLonDeg:F2}°, β {r.Approach.EclLatDeg:F2}°");
        PoleApproach A(string id) => rows.First(r => r.Entry.Id == id).Approach;
        Assert.InRange(A("hip:68756").Year, -2850, -2750);   // Thuban
        Assert.InRange(A("hip:68756").MinPolarDistanceDeg, 0, 0.2);
        Assert.InRange(A("hip:11767").Year, 2070, 2130);     // Polaris
        Assert.InRange(A("hip:11767").MinPolarDistanceDeg, 0.4, 0.5);
        Assert.All(rows, r => Assert.InRange(r.Approach.MinPolarDistanceDeg, 0, 8));
        Assert.InRange(A("hip:102098").MinPolarDistanceDeg, 7, 8);   // Deneb comes no nearer than about 7.5°
    }

    [Fact]
    public void Image_6_7_follows_the_mirrored_ecliptic_longitudes()
    {
        // Her figure places the stars around the hub at their ecliptic longitudes, mirrored (clockwise = decreasing λ):
        // after one rotation every star is within 5° of that (our reading of the figure is good to about 2°).
        var (rows, figRot, _) = Merriot2014.PoleRing(MedicineWheelData.Bighorn);
        foreach (var r in rows) _out.WriteLine($"{r.Entry.Name}: figure {r.Entry.FigureAngleDeg:F1}°, residual {r.FigureResidualDeg:+0.0;-0.0}°");
        _out.WriteLine($"rotation {figRot:F1}°");
        Assert.All(rows, r => Assert.InRange(Math.Abs(r.FigureResidualDeg), 0, 5));
    }

    [Fact]
    public void With_Deneb_on_cairn_E_Polaris_and_Vega_fall_near_C_and_F()
    {
        // p. 148: Deneb sits in the small outlying circle (cairn E). Keeping the others' mirrored longitude differences,
        // on Eddy's surveyed cairns: Polaris lands 7° from C, Vega 10° from F; Thuban, τ Her, Kurhah and Alderamin fall on
        // the rim 17°–31° from the nearest cairn (her figure has them on the rim, not on cairns).
        var (rows, _, _) = Merriot2014.PoleRing(MedicineWheelData.Bighorn);
        foreach (var r in rows) _out.WriteLine($"{r.Entry.Name}: on the wheel at azimuth {r.WheelAzDeg:F1}°, nearest cairn {r.NearestCairn} ({r.CairnOffsetDeg:+0.0;-0.0}°)");
        PoleRingRow R(string id) => rows.First(r => r.Entry.Id == id);
        Assert.Equal("E", R("hip:102098").NearestCairn);
        Assert.InRange(Math.Abs(R("hip:102098").CairnOffsetDeg), 0, 1e-6);
        Assert.Equal("C", R("hip:11767").NearestCairn);
        Assert.InRange(Math.Abs(R("hip:11767").CairnOffsetDeg), 6, 8.5);
        Assert.Equal("F", R("hip:91262").NearestCairn);
        Assert.InRange(Math.Abs(R("hip:91262").CairnOffsetDeg), 9, 11);
        foreach (var id in new[] { "hip:68756", "hip:79992", "hip:108917", "hip:105199" })
            Assert.InRange(Math.Abs(R(id).CairnOffsetDeg), 15, 32);
    }

    [Fact]
    public void Denebs_proportion_matches_cairn_E_by_Eddys_description()
    {
        // p. 148: Deneb is as far outside the precession circle as the small circle is outside the rim. Deneb's distance
        // from the ecliptic pole over the obliquity: 1.284. Cairn E by Eddy's text (about 4 m outside a 25 m rim): 1.32;
        // by Eddy's Table 1 separations (E 13.4 m, the other cairns 12.1–12.9 m): 1.08.
        double deneb = Merriot2014.DenebRatio();
        var cairns = MedicineWheelData.Bighorn.Cairns;
        double table = cairns.First(c => c.Id == "E").DistanceM / cairns.Where(c => c.Id != "E").Average(c => c.DistanceM);
        _out.WriteLine($"Deneb {deneb:F3}; E (Eddy p. 1035) {Merriot2014.EddyEOutsideRatio:F3}; E (Table 1) {table:F3}");
        Assert.InRange(deneb, 1.27, 1.30);
        Assert.InRange(Math.Abs(deneb / Merriot2014.EddyEOutsideRatio - 1), 0, 0.05);
        Assert.InRange(table, 1.05, 1.10);
    }

    [Fact]
    public void Vega_and_Capella_reach_the_meridian_together_about_AD_4000()
    {
        // Table 6.1 and Image 6.1: about AD 4000, Capella at the zenith and Vega at the northern horizon. Their right
        // ascensions are 180° apart in AD 4018 here; in AD 4000, when Capella culminates (0.5° south of the zenith),
        // Vega is at lower culmination 2.9° below the true horizon (the figure shows it at 0°).
        var cap = SkyCatalog.Star("hip:24608")!; var vega = SkyCatalog.Star("hip:91262")!;
        double? year = Merriot2014.MeridianOpposition(cap, vega, 2000, 7000);
        var (alt, az) = Merriot2014.WhenCulminates(cap, vega, Merriot2014.LatitudeDeg, 4000);
        _out.WriteLine($"RA difference 180° in {year:F0}; AD 4000: Vega at altitude {alt:F2}°, azimuth {az:F1}° when Capella culminates");
        Assert.NotNull(year);
        Assert.InRange(year!.Value, 3950, 4050);
        Assert.InRange(alt, -3.0, -2.7);
        Assert.InRange(Math.Abs(MedicineWheels.Wrap180(az)), 0, 0.5);
    }

    [Fact]
    public void Rising_points_move_more_at_the_wheel_than_at_the_equator()
    {
        // p. 135: at 45° a star's rising point moves further along the horizon between 1000 BC and AD 1000 than at the
        // equator. Holds for every star tried; the shift keeps growing with latitude (more at 60°), so the engine shows
        // no optimum at 45° for this quantity (her "sweet spot" also concerns the zenith star: a question, not a correction).
        foreach (var id in new[] { "hip:21421", "hip:17702", "hip:65474", "hip:32349" })
        {
            var s = SkyCatalog.Star(id)!;
            double s0 = Merriot2014.RisingShift(s, 0, -999, 1000)!.Value, s45 = Merriot2014.RisingShift(s, Merriot2014.LatitudeDeg, -999, 1000)!.Value;
            double s60 = Merriot2014.RisingShift(s, 60, -999, 1000)!.Value;
            _out.WriteLine($"{s.DisplayName}: {s0:F2}° at 0°, {s45:F2}° at the Wheel, {s60:F2}° at 60°");
            Assert.True(s45 > s0 * 1.2);
            Assert.True(s60 > s45);
        }
    }

    [Fact]
    public void Precession_cycle_and_season_drift_compared()
    {
        // Note 46 (p. 207): 24,000 years; pp. 35, 148: the seasons shift a day every 66.6 years. The app's precession
        // (Vondrák et al. 2011) at J2000: 25,774 years per turn, a day every 70.6 years.
        var (period, ypd) = Merriot2014.ModelPrecession();
        _out.WriteLine($"model: {period:F0} years, a day every {ypd:F2} years; Merriot: {Merriot2014.PrecessionCycleYears}, {Merriot2014.YearsPerDayOfSeasonShift}");
        Assert.InRange(period, 25700, 25850);
        Assert.InRange(ypd, 70.3, 70.9);
    }

    [Fact]
    public void Robinsons_targets_fit_Eddys_lines_about_AD_1100_except_the_Pleiades()
    {
        // p. 23: her field work supported Robinson's star positions, last aligned about AD 1100 ± 100. On Eddy's measured
        // lines at 1100: Aldebaran (E–B), Spica (F–B) and Sirius (F–O) within 0.4° in declination, Fomalhaut (F–D, our
        // derived azimuth) within 0.7°; the Pleiades (Alcyone) on F–A miss by about 4.3° (a question for her: Robinson's
        // own F–A azimuth?). Without F–A the four star lines fit best near AD 1100; with it, near AD 850.
        var lines = MedicineWheels.Reduce(Site, MedicineWheels.JuneSolstice(1100), WheelHorizonMode.Published);
        double Off(string id) { var l = lines.First(x => x.Line.Id == id); return l.Targets.First(t => t.Target.Id == l.Line.ClaimTarget).OffsetDeg; }
        foreach (var id in new[] { "FA", "EB", "FB", "FO", "FD" }) _out.WriteLine($"{id}: Δδ {Off(id):+0.00;-0.00}°");
        Assert.InRange(Math.Abs(Off("EB")), 0, 0.4);
        Assert.InRange(Math.Abs(Off("FB")), 0, 0.4);
        Assert.InRange(Math.Abs(Off("FO")), 0, 0.4);
        Assert.InRange(Math.Abs(Off("FD")), 0, 0.7);
        Assert.InRange(Off("FA"), 4.0, 4.6);

        var all = Merriot2014.FitStarLines(Site, 0, 2000, 25);
        var four = Merriot2014.FitStarLines(Site, 0, 2000, 25, exclude: new[] { "FA" });
        var bestAll = all.MinBy(f => f.RmsDeg)!; var bestFour = four.MinBy(f => f.RmsDeg)!;
        _out.WriteLine($"best with F–A: {bestAll.Year} (RMS {bestAll.RmsDeg:F2}°); without: {bestFour.Year} (RMS {bestFour.RmsDeg:F2}°, worst {bestFour.WorstLine} {bestFour.MaxAbsDeg:F2}°)");
        Assert.InRange(bestFour.Year, Merriot2014.LastAlignedYear - Merriot2014.LastAlignedPlusMinus, Merriot2014.LastAlignedYear + Merriot2014.LastAlignedPlusMinus);
        Assert.InRange(bestFour.RmsDeg, 0, 0.5);
        Assert.InRange(bestAll.Year, 750, 950);
    }

    [Fact]
    public void Aldebaran_rises_heliacally_at_the_solstice_about_AD_1100()
    {
        // With Eddy's 11° arcus visionis and the E–B horizon, Aldebaran's first dawn rising falls on the June solstice
        // about AD 1100 (Merriot's epoch; Fries's refraction-corrected date was AD 1270, p. 118; Eddy's 1700).
        var h = MedicineWheels.HeliacalAt(Site, MedicineWheels.Target("hip:21421")!, 1100, WheelHorizonMode.Published);
        _out.WriteLine($"Aldebaran 1100: {h.DaysAfterSolstice:+0.0;-0.0} d from the solstice, horizon {h.HorizonAltDeg}°, separation {h.SolsticeSeparationDeg:F2}°");
        Assert.Equal(-0.4, h.HorizonAltDeg);
        Assert.InRange(h.DaysAfterSolstice!.Value, -3, 3);
    }

    [Fact]
    public void Northern_dip_finds_the_lowest_point_and_its_centre()
    {
        // A skyline with a symmetric notch to −1° centred on azimuth 355°, lowest at 352°.
        var p = new HorizonProfile(new[] { (300.0, 1.0), (340.0, 0.2), (352.0, -1.0), (358.0, -0.9), (10.0, 0.2), (60.0, 1.0), (180.0, 2.0) });
        var (lowAz, lowAlt, centre, span) = Merriot2014.NorthernDip(p, 0.5);
        _out.WriteLine($"lowest {lowAz:F1}° at {lowAlt:F2}°, centre {centre:F1}°, span {span:F1}°");
        Assert.InRange(lowAz, 351.5, 352.5);
        Assert.Equal(-1.0, lowAlt, 2);
        Assert.InRange(MedicineWheels.Wrap180(centre), -8, -2);
        Assert.InRange(span, 8, 20);
    }

    [Fact]
    public void Merriot_set_runs_through_the_card_paths()
    {
        var hel = MedicineWheels.ClaimedStars(Site);
        Assert.Equal(new[] { "hip:17702", "hip:21421", "hip:65474", "hip:32349", "hip:113368" }, hel.Select(t => t.Id));
        var text = MedicineWheels.CurvigramText(Site, WheelHorizonMode.Published, null);
        var (rows, problems) = Curvigram.ParseList(text, 0, 1, 0.2, 0.5, 0);
        Assert.Empty(problems);
        Assert.Equal(Site.Alignments.Count, rows.Count);
    }
}
