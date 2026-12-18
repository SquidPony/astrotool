using AstroTool.Core.Sky;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// ΔT uncertainty as areas (DECISIONS 2026-12-18 "ΔT uncertainty as areas"): the sky view's arcs and the details
/// sheet's spreads are the engine's places with ΔT ± σ, nothing more; the eclipse band is the engine's path moved by
/// the Earth's turn in ± σ.
/// </summary>
public class DeltaTSpreadTests(ITestOutputHelper output)
{
    private static readonly GeoLocation Giza = new(29.9792, 31.1342, 60);
    private static readonly GeoLocation Babylon = new(32.55, 44.42);

    private static SkyTime Julian(int y, int m, int d, int h) => SkyTime.FromCalendar(new CalendarDate(y, m, d, h, 0, 0, CalendarKind.Julian));

    private static double[] Direct(Body body, SkyTime ut, GeoLocation where, double shift)
    {
        using var scope = DeltaT.ShiftOnThisThread(shift);
        var eq = AE.Equator(body, new AstroTime(ut.Ut), new Observer(where.LatitudeDeg, where.LongitudeDeg, where.HeightM), EquatorEpoch.J2000, Aberration.Corrected);
        return SkyScene.UnitVector(eq.ra * 15, eq.dec);
    }

    [Fact]
    public void Moon_spread_in_deep_time_is_the_difference_of_its_places_with_delta_t_plus_and_minus_sigma()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var t = Julian(-1999, 3, 1, 20);
        double sigma = DeltaTSpread.Sigma(t);
        Assert.True(sigma > 3000, $"σ {sigma}");
        var s = DeltaTSpread.Of(Body.Moon, "moon", t, Giza, sigma);
        double[] minus = Direct(Body.Moon, t, Giza, -sigma), plus = Direct(Body.Moon, t, Giza, sigma), nominal = Direct(Body.Moon, t, Giza, 0);
        Assert.Equal(DeltaTSpread.AngleArcmin(minus, plus), s.SpreadArcmin, 1e-6);
        Assert.Equal(DeltaTSpread.AngleArcmin(nominal, minus), s.MinusArcmin, 1e-6);
        Assert.Equal(DeltaTSpread.AngleArcmin(nominal, plus), s.PlusArcmin, 1e-6);
        // The arc runs from the − σ place through the drawn one to the + σ place.
        Assert.Equal(minus, s.Arc[..3]);
        Assert.Equal(plus, s.Arc[^3..]);
        int mid = s.Samples / 2;
        Assert.Equal(nominal, s.Arc[(3 * mid)..(3 * mid + 3)]);
        // Same as the Moon's place at UT ± σ with the nominal ΔT, seen from the Earth's centre (TT is what moves; the
        // ΔT slope over σ is a fraction of a second).
        var g1 = Geo(t, sigma);
        var g2 = AE.GeoMoon(new AstroTime(t.Ut + sigma / 86400));
        Assert.True(DeltaTSpread.AngleArcmin(Unit(g1), Unit(g2)) < 0.01, $"{DeltaTSpread.AngleArcmin(Unit(g1), Unit(g2))}′");
        output.WriteLine($"σ {sigma:F0} s, Moon spread {s.SpreadArcmin:F1}′ in {s.Samples} samples");
    }

    private static AstroVector Geo(SkyTime t, double shift)
    {
        using var scope = DeltaT.ShiftOnThisThread(shift);
        return AE.GeoMoon(new AstroTime(t.Ut));
    }

    private static double[] Unit(AstroVector v)
    {
        double n = v.Length();
        return new[] { v.x / n, v.y / n, v.z / n };
    }

    [Fact]
    public void Sun_moves_far_less_than_the_Moon_and_a_star_not_at_all()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var t = Julian(-1999, 3, 1, 10);
        double sigma = DeltaTSpread.Sigma(t);
        var moon = DeltaTSpread.Of(Body.Moon, "moon", t, Giza, sigma);
        var sun = DeltaTSpread.Of(Body.Sun, "sun", t, Giza, sigma);
        Assert.True(sun.SpreadArcmin > 0.5 && sun.SpreadArcmin * 8 < moon.SpreadArcmin, $"Sun {sun.SpreadArcmin}′, Moon {moon.SpreadArcmin}′");
        AE.DefineStar(Body.Star6, 6.75, -16.7, 8.6);   // own slot: Star1 belongs to the app code under StarSlot.Gate
        var star = DeltaTSpread.Of(Body.Star6, "star", t, Giza, sigma);
        Assert.True(star.SpreadArcmin < 0.05, $"star {star.SpreadArcmin}′");   // annual aberration over hours: under 3″
    }

    [Fact]
    public void Modern_dates_have_negligible_spreads_and_draw_nothing()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var t = SkyTime.FromCalendar(new CalendarDate(2020, 6, 1, 22));
        double sigma = DeltaTSpread.Sigma(t);
        var moon = DeltaTSpread.Of(Body.Moon, "moon", t, Giza, sigma);
        Assert.True(moon.SpreadArcmin < 0.05, $"Moon {moon.SpreadArcmin}′ for σ {sigma} s");
        Assert.False(DeltaTSpread.IsDeepTime(t));
        Assert.Empty(DeltaTSpread.ForSky(t, Giza));
    }

    [Fact]
    public void Sky_arcs_in_deep_time_include_the_Moon_and_pass_through_the_drawn_disc()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var t = Julian(-1999, 3, 1, 20);
        var spreads = DeltaTSpread.ForSky(t, Giza);
        Assert.Contains(spreads, s => s.Id == "moon");
        Assert.All(spreads, s => Assert.True(s.SpreadArcmin >= DeltaTSpread.MinDrawnArcmin));
        var bodies = SkyScene.Bodies(t, Giza);
        var smears = SkyScene.Smears(spreads, bodies);
        var moon = smears.Single(s => s.Id == "moon");
        var disc = bodies.Single(b => b.Id == "moon").V;
        int mid = moon.Pts.Length / 3 / 2;
        Assert.True(DeltaTSpread.AngleArcmin(disc, moon.Pts[(3 * mid)..(3 * mid + 3)]) < 0.01);
        Assert.Equal(spreads.Single(s => s.Id == "moon").SpreadArcmin, DeltaTSpread.AngleArcmin(moon.Pts[..3], moon.Pts[^3..]), 0.05);
    }

    [Fact]
    public void Moonrise_shift_agrees_with_the_altitude_graph()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var from = Julian(-1999, 3, 1, 12);
        var g = AltitudeGraph.Compute(EphemerisTarget.Resolve("moon")!, Giza, from, from.AddDays(1.5), null);
        var rise = g.Events.First(e => e.Kind == GraphEventKind.Rise);
        var e = DeltaTSpread.RiseSet(Body.Moon, from, Giza, Direction.Rise, g.DeltaTSigmaSeconds)!;
        Assert.Equal(rise.Time.Ut, e.Nominal.Ut, 10.0 / 86400);
        Assert.Equal(rise.DeltaTShiftSeconds, e.PlusShiftSeconds!.Value, 10.0);
        // ΔT larger: the Moon is further east at the same clock time, so it rises later; smaller: earlier.
        Assert.True(e.PlusShiftSeconds > 60 && e.MinusShiftSeconds < -60, DeltaTSpread.EventShiftText(e));
        Assert.StartsWith("ΔT −1σ: −", DeltaTSpread.EventShiftText(e));
        output.WriteLine(DeltaTSpread.EventShiftText(e));
    }

    [Fact]
    public void Details_sheet_lists_the_spread_in_deep_time_only()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var utc = new ObserverClock(TimeZoneInfo.Utc, 0);
        var old = ObjectDescriber.Describe("moon", Julian(-1999, 3, 1, 20), Giza, utc)!;
        var sec = old.Sections.Single(s => s.Title == "ΔT uncertainty");
        Assert.Contains(sec.Rows, r => r.Label == "Place at this clock time" && r.Value.Contains("from ΔT −1σ to +1σ"));
        Assert.Contains(sec.Rows, r => r.Label.StartsWith("Rises") && r.Value.Contains("ΔT +1σ: +"));
        var now = ObjectDescriber.Describe("moon", SkyTime.FromCalendar(new CalendarDate(2020, 6, 1, 22)), Giza, utc)!;
        Assert.DoesNotContain(now.Sections, s => s.Title == "ΔT uncertainty");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Eclipse path band
    // ---------------------------------------------------------------------------------------------------------------

    private static HistoricalSolarEclipse Eclipse(GeoLocation site, int year, int month, int day)
    {
        var t = SkyTime.FromCalendar(new CalendarDate(year, month, day, 12));
        return Assert.IsType<HistoricalSolarEclipse>(Assert.Single(HistoricalEclipses.Find(site, t.AddDays(-2), t.AddDays(2), true, false)));
    }

    [Fact]
    public void Band_at_the_sites_latitude_gives_the_central_window_of_the_engine()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var e = Eclipse(Babylon, -135, 4, 15);   // total at Babylon, ΔT window 11,256–12,179 s
        var w = Assert.Single(e.CentralWindows);
        var band = HistoricalEclipses.PathAtLatitude(e, Babylon.LatitudeDeg, Babylon.LongitudeDeg, 30);
        var c = Assert.Single(band.Crossings);
        Assert.NotNull(c.CentreLonDeg);
        Assert.InRange(c.CentreLonDeg!.Value, c.WestLonDeg, c.EastLonDeg);
        var v = HistoricalEclipses.SiteInBand(band, Babylon.LongitudeDeg);
        output.WriteLine($"crossing {c.WestLonDeg:F3}–{c.EastLonDeg:F3} (centre {c.CentreLonDeg:F3}); site ΔT {e.DeltaTSeconds + v.FromShiftSeconds:F1}–{e.DeltaTSeconds + v.ToShiftSeconds:F1}, window {w.FromSeconds:F1}–{w.ToSeconds:F1}");
        Assert.Equal(w.FromSeconds, e.DeltaTSeconds + v.FromShiftSeconds!.Value, 3.0);
        Assert.Equal(w.ToSeconds, e.DeltaTSeconds + v.ToShiftSeconds!.Value, 3.0);
        Assert.Equal(w.Probability, v.Probability, 0.01);
        Assert.Equal(w.Probability > 0.95 ? BandCoverage.All : BandCoverage.Some, v.Coverage);
        string text = HistoricalEclipses.BandText(band);
        output.WriteLine(text);
        output.WriteLine(HistoricalEclipses.VerdictText(v, e.SigmaSeconds));
        double d = band.ShiftDeg;
        Assert.Contains($"centre line lies between {HistoricalEclipses.LonText(c.CentreLonDeg.Value - d)} and {HistoricalEclipses.LonText(c.CentreLonDeg.Value + d)}", text);
        Assert.Contains($"path covers {HistoricalEclipses.LonText(c.WestLonDeg - d)} to {HistoricalEclipses.LonText(c.EastLonDeg + d)}", text);
    }

    [Fact]
    public void Band_edges_shifted_by_sigma_are_where_the_engine_puts_the_path_with_delta_t_plus_sigma()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var e = Eclipse(Babylon, -135, 4, 15);
        var band = HistoricalEclipses.PathAtLatitude(e, Babylon.LatitudeDeg, Babylon.LongitudeDeg, 30);
        var c = Assert.Single(band.Crossings);
        foreach (double shift in new[] { -e.SigmaSeconds, e.SigmaSeconds })
        {
            double west = PathLatitudeBand.Shifted(c.WestLonDeg, shift), east = PathLatitudeBand.Shifted(c.EastLonDeg, shift);
            Assert.Equal(c.WestLonDeg + Math.Sign(shift) * band.ShiftDeg, west, 1e-9);
            foreach (var (lon, inside) in new[] { (west + 0.03, true), (west - 0.03, false), (east - 0.03, true), (east + 0.03, false) })
            {
                var at = HistoricalEclipses.SolarAt(new GeoLocation(Babylon.LatitudeDeg, lon), e.Greatest, shift)!;
                Assert.True((at.Type is SiteSolarType.Total or SiteSolarType.Annular) == inside, $"shift {shift:F0} s, lon {lon:F3}: {at.Type}");
            }
        }
    }

    [Fact]
    public void Site_against_a_band_all_some_none()
    {
        double r = HistoricalEclipses.RotationDegPerSecond;
        var band = new PathLatitudeBand(30, 100, new[] { new PathCrossing(10, 11, 10.5) });
        Assert.Equal(100 * r, band.ShiftDeg, 1e-12);
        var all = HistoricalEclipses.SiteInBand(band, 10.5);
        Assert.Equal(BandCoverage.All, all.Coverage);
        Assert.Equal(-0.5 / r, all.FromShiftSeconds!.Value, 1e-6);
        Assert.Equal(1.0, all.FractionOfRange, 1e-9);
        var some = HistoricalEclipses.SiteInBand(band, 11.3);   // inside for ΔT shifts 0.3/r … 1.3/r = 72 … 311 s
        Assert.Equal(BandCoverage.Some, some.Coverage);
        Assert.Equal((100 - 0.3 / r) / 200, some.FractionOfRange, 1e-9);
        Assert.InRange(some.Probability, 0.2, 0.25);
        var none = HistoricalEclipses.SiteInBand(band, 13);
        Assert.Equal(BandCoverage.None, none.Coverage);
        Assert.Equal(0, none.FractionOfRange);
        Assert.True(none.FromShiftSeconds > 100);
        // Longitudes wrap: 370.5° is 10.5°.
        Assert.Equal(BandCoverage.All, HistoricalEclipses.SiteInBand(band, 370.5).Coverage);
        Assert.Equal(BandCoverage.None, HistoricalEclipses.SiteInBand(new PathLatitudeBand(30, 100, Array.Empty<PathCrossing>()), 10).Coverage);
        Assert.StartsWith("Inside the path for all of ΔT ± σ", HistoricalEclipses.VerdictText(all, 100));
        Assert.StartsWith("Inside the path for part of ΔT ± σ", HistoricalEclipses.VerdictText(some, 100));
        Assert.StartsWith("Inside the path for none of ΔT ± σ", HistoricalEclipses.VerdictText(none, 100));
        Assert.Equal("3.10° W", HistoricalEclipses.LonText(-3.1));
        Assert.Equal("170.00° W", HistoricalEclipses.LonText(190));
    }

    [Fact]
    public void Partial_eclipse_has_no_band()
    {
        using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
        var t = SkyTime.FromCalendar(new CalendarDate(2011, 1, 4, 12));
        var e = Assert.IsType<HistoricalSolarEclipse>(Assert.Single(HistoricalEclipses.Find(Babylon, t.AddDays(-2), t.AddDays(2), true, false)));
        Assert.Equal(EclipseKind.Partial, e.GlobalKind);
        Assert.Empty(HistoricalEclipses.PathAtLatitude(e, 40, 20, 60).Crossings);
    }
}
