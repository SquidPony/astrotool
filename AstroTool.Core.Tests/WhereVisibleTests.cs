using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// "Where visible": latitude bands for a star at an epoch (DECISIONS 2026-12-18 "Where visible"). Published J2000
/// declinations are SIMBAD's ICRS values (Hipparcos, van Leeuwen 2007 reduction).
/// </summary>
public class WhereVisibleTests
{
    private readonly ITestOutputHelper _out;
    public WhereVisibleTests(ITestOutputHelper o) => _out = o;

    private static VisibilityTarget Hip(int hip) => VisibilityTarget.Of(SkyCatalog.Star("hip:" + hip)!);

    // SIMBAD (ICRS, epoch J2000) declinations, degrees.
    public static TheoryData<int, string, double> Published => new()
    {
        { 32349, "Sirius", -(16 + 42 / 60.0 + 58.02 / 3600) },
        { 30438, "Canopus", -(52 + 41 / 60.0 + 44.38 / 3600) },
        { 69673, "Arcturus", 19 + 10 / 60.0 + 56.67 / 3600 },
        { 91262, "Vega", 38 + 47 / 60.0 + 1.28 / 3600 },
        { 60718, "Acrux", -(63 + 5 / 60.0 + 56.73 / 3600) },
        { 11767, "Polaris", 89 + 15 / 60.0 + 50.79 / 3600 },
    };

    [Theory]
    [MemberData(nameof(Published))]
    public void At_J2000_the_boundaries_are_90_minus_dec_and_the_zenith_band_is_dec_plus_minus_1(int hip, string name, double dec)
    {
        var t = Hip(hip);
        Assert.Equal(dec, t.DecDeg, 0.003); // the catalogue itself (Hipparcos) against SIMBAD
        // Rising at geometric altitude 0° (no refraction) and no useful margin: the textbook boundaries.
        var r = WhereVisible.Compute(t, 2000, new WhereVisibleOptions { RiseAltitudeDeg = WhereVisible.Apparent(0), UsefulAltitudeDeg = WhereVisible.Apparent(0) });
        _out.WriteLine($"{name}: apparent δ {r.DeclinationDeg:F4}° (published {dec:F4}°), year range {r.DeclinationMinDeg:F4}…{r.DeclinationMaxDeg:F4}");
        Assert.Equal(dec, r.DeclinationDeg, 0.012);       // apparent of date: nutation and aberration ≤ about 30″
        Assert.InRange(r.AnnualSpreadDeg, 0.0005, 0.02);
        Assert.Equal(0, r.RiseGeometricDeg, 1e-6);
        Assert.Equal(3, r.Bands.Count);
        double edge = 90 - Math.Abs(dec);
        var boundaries = r.Boundaries().ToList();
        if (dec > 0)
        {
            Assert.Equal(VisibilityZone.NeverRises, r.Bands[0].Zone);
            Assert.Equal(-edge, boundaries[0].LatDeg, 0.012);
            Assert.Equal(VisibilityZone.Circumpolar, r.Bands[^1].Zone);
            Assert.Equal(edge, boundaries[^1].LatDeg, 0.012);
        }
        else
        {
            Assert.Equal(VisibilityZone.Circumpolar, r.Bands[0].Zone);
            Assert.Equal(-edge, boundaries[0].LatDeg, 0.012);
            Assert.Equal(VisibilityZone.NeverRises, r.Bands[^1].Zone);
            Assert.Equal(edge, boundaries[^1].LatDeg, 0.012);
        }
        Assert.Equal(dec - 1, r.ZenithFromDeg, 0.012);
        Assert.Equal(Math.Min(90, dec + 1), r.ZenithToDeg, 0.012);
        // The bands cover the globe without gaps.
        Assert.Equal(-90, r.Bands[0].FromDeg);
        Assert.Equal(90, r.Bands[^1].ToDeg);
        for (int i = 1; i < r.Bands.Count; i++) Assert.Equal(r.Bands[i - 1].ToDeg, r.Bands[i].FromDeg);
    }

    [Fact]
    public void Refraction_moves_the_horizon_boundaries_about_0_57_degrees_in_the_stars_favour()
    {
        var canopus = Hip(30438);
        var r = WhereVisible.Compute(canopus, 2000); // rises at apparent 0°, useful 1°
        Assert.Equal(-0.575, r.RiseGeometricDeg, 0.005); // Bennett: 34.5′ at the horizon
        double dec = r.DeclinationDeg;
        var b = r.Boundaries().ToList();
        // South to north: circumpolar | rises well | rises low | never rises.
        Assert.Equal(new[] { VisibilityZone.Circumpolar, VisibilityZone.RisesWell, VisibilityZone.RisesLow, VisibilityZone.NeverRises },
            r.Bands.Select(x => x.Zone).ToArray());
        Assert.Equal(-90 - r.RiseGeometricDeg - dec, b[0].LatDeg, 1e-9);           // −36.7°: circumpolar south of it
        Assert.Equal(dec + 90 - r.UsefulGeometricDeg, b[1].LatDeg, 1e-9);           // culminates at 1° apparent
        Assert.Equal(dec + 90 - r.RiseGeometricDeg, b[2].LatDeg, 1e-9);             // 37.88°: never rises north of it
        Assert.Equal(37.88, b[2].LatDeg, 0.02);
        Assert.Equal(-36.73, b[0].LatDeg, 0.02);
        // Culmination at the boundary is the rising altitude, apparent.
        Assert.Equal(0, r.UpperCulminationDeg(b[2].LatDeg), 0.001);
        Assert.Equal(1, r.UpperCulminationDeg(b[1].LatDeg), 0.001);
        Assert.Equal(0, r.LowerCulminationDeg(b[0].LatDeg), 0.001);
        // A useful altitude of 5° pushes that boundary ~4° south (refraction is smaller there).
        var r5 = WhereVisible.Compute(canopus, 2000, new WhereVisibleOptions { UsefulAltitudeDeg = 5 });
        Assert.Equal(dec + 90 - (5 - Archaeo.RefractionFromApparent(5)), r5.Boundaries().ElementAt(1).LatDeg, 1e-9);
    }

    [Fact]
    public void Zenith_stars_of_Polynesian_navigation_Arcturus_over_Hawaii_and_Sirius_over_Tahiti()
    {
        // Hōkūleʻa (Arcturus) passes over the island of Hawaiʻi (~19.6° N) and ʻAʻā (Sirius) over Tahiti (~17.6° S):
        // the zenith stars of the Polynesian Voyaging Society's star compass (N. Thompson; Kyselka 1987, An Ocean in Mind).
        var arcturus = WhereVisible.Compute(Hip(69673), 2000);
        var sirius = WhereVisible.Compute(Hip(32349), 2000);
        Assert.True(arcturus.InZenithBand(19.6));
        Assert.False(arcturus.InZenithBand(21.3)); // Oʻahu is beyond the ±1° band
        Assert.True(sirius.InZenithBand(-17.6));
        Assert.Equal(VisibilityZone.RisesWell, sirius.ZoneAt(-17.6));
    }

    [Fact]
    public void Southern_Cross_never_rises_from_Britain_now_but_rose_there_in_3000_BCE()
    {
        var acrux = Hip(60718);
        var now = WhereVisible.Compute(acrux, 2000);
        var then = WhereVisible.Compute(acrux, -2999);
        _out.WriteLine($"Acrux δ 2000 {now.DeclinationDeg:F2}°, 3000 BCE {then.DeclinationDeg:F2}°");
        Assert.Equal(VisibilityZone.NeverRises, now.ZoneAt(51.2));
        Assert.Equal(VisibilityZone.NeverRises, now.ZoneAt(31.8)); // Jerusalem today: below the horizon
        // Precession had the Cross some 25° further north in 3000 BCE (δ about −38°; the IAU 1976 check below agrees).
        Assert.InRange(then.DeclinationDeg, -42, -34);
        Assert.NotEqual(VisibilityZone.NeverRises, then.ZoneAt(51.2));
    }

    [Fact]
    public void Canopus_from_Alexandria_and_Rhodes_as_Posidonius_reported()
    {
        // Posidonius (in Cleomedes, Caelestia I.7; c. 100 BCE): Canopus just grazes the horizon at Rhodes (36.4° N) and
        // culminates "a 48th of the circle" (7.5°) high at Alexandria (31.2° N). The 7.5° is a round figure that overstates
        // the real latitude difference (5.2°); grazing at Rhodes and about 6° at Alexandria is what the sky gave.
        var r = WhereVisible.Compute(Hip(30438), -99);
        double alex = r.UpperCulminationDeg(31.2), rhodes = r.UpperCulminationDeg(36.4);
        _out.WriteLine($"Canopus 100 BCE: δ {r.DeclinationDeg:F3}°, Alexandria {alex:F2}°, Rhodes {rhodes:F2}°");
        Assert.InRange(rhodes, 0, 2.5);
        Assert.InRange(alex, 5.5, 7.5);
        Assert.Equal(VisibilityZone.RisesWell, r.ZoneAt(36.4));
        Assert.Equal(VisibilityZone.NeverRises, r.ZoneAt(40.0));
    }

    /// <summary>
    /// Mean declination by the IAU 1976 precession angles (Lieske et al. 1977; Meeus 1998 eq. 21.2–21.4), an independent
    /// formulation: it agrees with Vondrák et al. near J2000 and drifts slowly away over millennia.
    /// </summary>
    private static double LieskeDec(double raDeg, double decDeg, double julianEpoch)
    {
        double t = (julianEpoch - 2000) / 100, as2 = Math.PI / 180 / 3600, rad = Math.PI / 180;
        double zeta = (2306.2181 * t + 0.30188 * t * t + 0.017998 * t * t * t) * as2;
        double theta = (2004.3109 * t - 0.42665 * t * t - 0.041833 * t * t * t) * as2;
        double a = raDeg * rad + zeta, d = decDeg * rad;
        double c = Math.Sin(theta) * Math.Cos(d) * Math.Cos(a) + Math.Cos(theta) * Math.Sin(d);
        return Math.Asin(c) / rad;
    }

    [Theory]
    [InlineData(30438, 137.0, 0.01)]
    [InlineData(30438, -1999.5, 0.1)]
    [InlineData(60718, -2999.5, 0.15)]
    [InlineData(32349, -2999.5, 0.15)]
    public void Deep_time_declination_agrees_with_the_IAU_1976_precession(int hip, double epoch, double tol)
    {
        var t = Hip(hip);
        var (ra, dec) = t.PositionAt(epoch);
        double lieske = LieskeDec(ra, dec, epoch);
        double vondrak = t.MeanDeclination(epoch);
        _out.WriteLine($"HIP {hip} at {epoch}: Vondrák {vondrak:F4}°, IAU 1976 {lieske:F4}° (diff {(vondrak - lieske) * 60:F2}′)");
        Assert.Equal(lieske, vondrak, tol);
    }

    [Fact]
    public void Crossings_find_when_the_Southern_Cross_was_lost_from_Stonehenges_latitude()
    {
        var acrux = Hip(60718);
        const double Lat = 51.18;
        var list = WhereVisible.Crossings(acrux, Lat, 0, -12999, 2500);
        foreach (var c in list) _out.WriteLine($"{c.Year:F1} {(c.Appears ? "appears" : "lost")} ({c.YearsPerTenthDegree:F0} y per 0.1°)");
        Assert.NotEmpty(list);
        var last = list[^1];
        Assert.False(last.Appears);
        Assert.InRange(last.Year, -2999, 2000); // seen in 3000 BCE (test above), not now
        // At the crossing the boundary is the latitude.
        Assert.Equal(Lat, acrux.MeanDeclination(last.Year) + 90 - WhereVisible.Geometric(0), 0.01);
        Assert.InRange(last.YearsPerTenthDegree, 1, 100);
        // The crossings alternate.
        for (int i = 1; i < list.Count; i++) Assert.NotEqual(list[i - 1].Appears, list[i].Appears);
        Assert.NotEqual(VisibilityZone.NeverRises, WhereVisible.Compute(acrux, (int)Math.Floor(last.Year) - 100).ZoneAt(Lat));
        Assert.Equal(VisibilityZone.NeverRises, WhereVisible.Compute(acrux, (int)Math.Ceiling(last.Year) + 100).ZoneAt(Lat));
    }

    [Fact]
    public void Extinction_limited_altitude_grows_with_magnitude()
    {
        var o = new WhereVisibleOptions();
        var sirius = WhereVisible.ExtinctionLimited(-1.46, 0.0, o);
        var mag2 = WhereVisible.ExtinctionLimited(2.0, 0.5, o);
        var mag5 = WhereVisible.ExtinctionLimited(5.0, 0.5, o);
        var mag9 = WhereVisible.ExtinctionLimited(9.0, 0.5, o);
        _out.WriteLine($"k {sirius.ZenithExtinction:F3}; Sirius {sirius.AltitudeDeg:F2}°, mag 2 {mag2.AltitudeDeg:F2}°, mag 5 {mag5.AltitudeDeg:F2}°");
        Assert.InRange(sirius.ZenithExtinction, 0.15, 0.35);
        Assert.InRange(sirius.AltitudeDeg!.Value, 0, 2);
        Assert.True(mag2.AltitudeDeg > sirius.AltitudeDeg);
        Assert.True(mag5.AltitudeDeg > mag2.AltitudeDeg);
        Assert.InRange(mag5.AltitudeDeg!.Value, 5, 45);
        Assert.Null(mag9.AltitudeDeg);
        // A hazier sky (k = 0.4) needs a higher altitude.
        var hazy = WhereVisible.ExtinctionLimited(2.0, 0.5, o with { ExtinctionV = 0.4 });
        Assert.False(hazy.Derived);
        Assert.True(hazy.AltitudeDeg > mag2.AltitudeDeg);
        // Used as the useful altitude.
        var r = WhereVisible.Compute(Hip(30438), 2000, new WhereVisibleOptions { UsefulFromExtinction = true });
        Assert.NotNull(r.Extinction);
        Assert.Equal(r.Extinction!.AltitudeDeg!.Value, r.UsefulAltitudeDeg, 1e-9);
    }

    [Fact]
    public void Skyline_clearance_uses_the_whole_path()
    {
        // A wall 5° high everywhere except a notch at 0° to the south: the star culminating at 3° due south shows in the notch.
        var wall = HorizonProfile.Parse("0 5\n170 5\n175 0\n185 0\n190 5\n359 5");
        double lat = 40;
        var low = WhereVisible.BestAboveSkyline(-47, lat, wall);  // culminates at 3° geometric
        var high = WhereVisible.BestAboveSkyline(-42, lat, wall); // 8°
        Assert.InRange(low.ClearanceDeg, 3, 4);
        Assert.Equal(180, low.AzimuthDeg, 0.5);
        Assert.InRange(high.ClearanceDeg, 3, 9);
        var flatWall = HorizonProfile.Parse("0 5\n359 5");
        Assert.True(WhereVisible.BestAboveSkyline(-47, lat, flatWall).ClearanceDeg < 0);
    }

    [Fact]
    public void Deep_sky_objects_and_unknown_ids_resolve()
    {
        Assert.NotNull(VisibilityTarget.Resolve("M31"));
        Assert.NotNull(VisibilityTarget.Resolve("hip:32349"));
        Assert.Null(VisibilityTarget.Resolve("moon"));
        Assert.Null(VisibilityTarget.Resolve(null));
        var m31 = WhereVisible.Compute(VisibilityTarget.Resolve("M31")!, -1999);
        Assert.Equal(4, m31.Bands.Count);
    }

    [Fact]
    public void Canopus_in_2000_BCE_is_seen_only_south_of_where_it_rises()
    {
        var r = WhereVisible.Compute(Hip(30438), -1999);
        var s = WhereVisible.Seen(r)!;
        _out.WriteLine(WhereVisible.SeenText(s));
        _out.WriteLine($"δ {r.DeclinationDeg:F3}°, needs {s.Nominal.AltitudeDeg:F2}° (k {s.Limit.ZenithExtinction:F3}), clearer {s.Clearer.AltitudeDeg:F2}°, hazier {s.Hazier.AltitudeDeg:F2}°");
        // A southern star: no southern edge to either band; the northern edges are where it stops rising / being seen.
        Assert.Null(s.Rises.SouthDeg);
        Assert.Null(s.Nominal.SouthDeg);
        Assert.Equal(r.Boundaries().Last().LatDeg, s.Rises.NorthDeg!.Value, 1e-9); // the card's "never rises" boundary
        Assert.True(s.Nominal.NorthDeg < s.Rises.NorthDeg);
        // Bright (V −0.7): needs only a degree or two, so the seen edge is a degree or two south of the rising edge.
        Assert.InRange(s.Nominal.AltitudeDeg!.Value, 0.2, 3);
        Assert.InRange(s.Rises.NorthDeg!.Value - s.Nominal.NorthDeg!.Value, 0.3, 3.5);
        // At the edge it culminates at exactly the needed altitude.
        Assert.Equal(s.Nominal.AltitudeDeg!.Value, r.UpperCulminationDeg(s.Nominal.NorthDeg!.Value), 0.001);
        // A clearer night moves the edge north, a hazier one south; the spread is in the sentence.
        Assert.True(s.Clearer.NorthDeg > s.Nominal.NorthDeg);
        Assert.True(s.Hazier.NorthDeg < s.Nominal.NorthDeg);
        string text = WhereVisible.SeenText(s);
        Assert.Contains("Rises south of", text);
        Assert.Contains("seen by the naked eye south of", text);
        Assert.Contains("needs ≥", text);
        Assert.Contains($"at k {s.Clearer.ZenithExtinction.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}", text);
        Assert.DoesNotContain("NaN", text);
        Assert.False(s.Extended);
    }

    [Fact]
    public void A_bright_star_near_the_pole_has_no_limit_on_its_own_side()
    {
        var r = WhereVisible.Compute(Hip(11767), 2000); // Polaris, V 2.0, δ +89.3°
        var s = WhereVisible.Seen(r)!;
        _out.WriteLine(WhereVisible.SeenText(s));
        Assert.Null(s.Rises.NorthDeg);
        Assert.Null(s.Nominal.NorthDeg);
        Assert.Null(s.Hazier.NorthDeg);
        // It is lost south of a few degrees north of the equator, a little north of where it stops rising (just south of it).
        Assert.InRange(s.Rises.SouthDeg!.Value, -1.5, 0);
        Assert.InRange(s.Nominal.SouthDeg!.Value, s.Rises.SouthDeg.Value + 0.3, 8);
        Assert.StartsWith("Rises north of", WhereVisible.SeenText(s));
    }

    [Fact]
    public void A_faint_star_is_seen_only_where_it_climbs_high_and_a_fainter_one_nowhere()
    {
        // Synthetic stars. V 6 on the equator needs a high culmination, so the band closes in from both sides; V 8 at
        // Canopus's place is never seen.
        var c = Hip(30438);
        var eq = new VisibilityTarget("hip:0", "test", 90, 0, VMag: 6, BV: 0.5);
        var r6 = WhereVisible.Compute(eq, 2000);
        var s6 = WhereVisible.Seen(r6)!;
        _out.WriteLine(WhereVisible.SeenText(s6));
        Assert.Null(s6.Rises.SouthDeg);
        Assert.InRange(s6.Nominal.AltitudeDeg!.Value, 10, 60);
        Assert.NotNull(s6.Nominal.SouthDeg);
        Assert.NotNull(s6.Nominal.NorthDeg);
        Assert.True(s6.Nominal.NorthDeg - s6.Nominal.SouthDeg < 180 - 2 * 10);
        Assert.Contains("between", WhereVisible.SeenText(s6));

        var r8 = WhereVisible.Compute(c with { Id = "hip:0", VMag = 8, BV = 0.5 }, 2000);
        var s8 = WhereVisible.Seen(r8)!;
        string text = WhereVisible.SeenText(s8);
        _out.WriteLine(text);
        Assert.True(s8.Nominal.Nowhere);
        Assert.Null(s8.Nominal.NorthDeg);
        Assert.True(s8.ZenithMarginMag < 0 && double.IsFinite(s8.ZenithMarginMag));
        Assert.Contains("too faint for the naked eye from anywhere", text);
        Assert.DoesNotContain("NaN", text);
        // No magnitude: no answer rather than a guess; a deep-sky object is flagged as treated as a point.
        Assert.Null(WhereVisible.Seen(WhereVisible.Compute(c with { VMag = null }, 2000)));
        Assert.True(WhereVisible.Seen(WhereVisible.Compute(VisibilityTarget.Resolve("M31")!, 2000))!.Extended);
    }

    [Fact]
    public void Needed_altitude_grows_as_the_star_fades_and_as_extinction_rises()
    {
        var o = new WhereVisibleOptions();
        double prev = -1;
        foreach (double v in new[] { -1.0, 0, 1, 2, 3, 4, 5, 6 })
        {
            var l = WhereVisible.ExtinctionLimited(v, 0.5, o);
            _out.WriteLine($"V {v}: {l.AltitudeDeg:F2}°");
            Assert.NotNull(l.AltitudeDeg);
            Assert.True(l.AltitudeDeg >= prev, $"V {v}");
            if (v >= 1) Assert.True(l.AltitudeDeg > prev, $"V {v}");
            prev = l.AltitudeDeg!.Value;
        }
        prev = -1;
        foreach (double k in new[] { 0.12, 0.2, 0.3, 0.45, 0.7 })
        {
            var l = WhereVisible.ExtinctionLimited(2.5, 0.5, o with { ExtinctionV = k });
            _out.WriteLine($"k {k}: {l.AltitudeDeg:F2}°");
            Assert.True(l.AltitudeDeg > prev, $"k {k}");
            prev = l.AltitudeDeg!.Value;
        }
        // And the seen edge follows: a fainter star at the same place is lost further south.
        var c = Hip(30438);
        double? Edge(double v) => WhereVisible.Seen(WhereVisible.Compute(c with { Id = "hip:0", VMag = v }, -1999))!.Nominal.NorthDeg;
        Assert.True(Edge(1) < Edge(-0.7));
        Assert.True(Edge(3) < Edge(1));
    }
}
