using Xunit;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

public class SkySceneTests
{
    private static readonly GeoLocation Nyc = new(40.7128, -74.0060, 10);
    private static readonly DateTime When = new(2026, 12, 3, 6, 43, 12, DateTimeKind.Utc);
    private static readonly ObserverClock NewYork = new(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"), -74.006);

    private static (double Alt, double Az) Apply(double[] m, double[] v)
    {
        double n = m[0] * v[0] + m[1] * v[1] + m[2] * v[2];
        double e = m[3] * v[0] + m[4] * v[1] + m[5] * v[2];
        double u = m[6] * v[0] + m[7] * v[1] + m[8] * v[2];
        double az = Math.Atan2(e, n) * 180 / Math.PI;
        return (Math.Asin(u / Math.Sqrt(n * n + e * e + u * u)) * 180 / Math.PI, az < 0 ? az + 360 : az);
    }

    [Fact]
    public void Horizon_matrix_reproduces_the_engine_airless_alt_az_for_every_body()
    {
        var m = SkyScene.HorizonMatrix(When, Nyc);
        var bodies = SkyScene.Bodies(When, Nyc);
        foreach (var b in SkyEngine.Bodies)
        {
            var p = SkyEngine.Place(b, When, Nyc);
            var (alt, az) = Apply(m, bodies.Single(x => x.Id == b.Id).V);
            Assert.InRange(alt - p.AltitudeAirlessDeg, -2.0 / 3600, 2.0 / 3600);
            double dAz = (az - p.AzimuthDeg + 540) % 360 - 180;
            Assert.InRange(dAz * Math.Cos(alt * Math.PI / 180), -2.0 / 3600, 2.0 / 3600);
        }
    }

    [Fact]
    public void Matrix_one_minute_later_turns_the_sky_westward_by_a_quarter_degree()
    {
        var m0 = SkyScene.HorizonMatrix(When, Nyc);
        var m1 = SkyScene.HorizonMatrix(When.AddSeconds(60), Nyc);
        var sirius = SkyCatalog.Star("hip:32349")!;
        var v = SkyScene.UnitVector(sirius.RaDeg, sirius.DecDeg);
        var (a0, z0) = Apply(m0, v);
        var (a1, z1) = Apply(m1, v);
        // Sirius rises in the south-east at this hour: azimuth increases and altitude grows.
        Assert.True(z1 > z0);
        Assert.True(a1 > a0);
        double moved = Math.Sqrt(Math.Pow((z1 - z0) * Math.Cos(a0 * Math.PI / 180), 2) + Math.Pow(a1 - a0, 2));
        Assert.InRange(moved, 0.1, 0.26);
    }

    [Fact]
    public void Catalog_has_the_naked_eye_sky_brightest_first()
    {
        var stars = SkyCatalog.Stars;
        // Hipparcos to V 8 plus the restored bright stars and the Miras at maximum (DECISIONS 2026-12-10, "Mira
        // variables drawn at their maximum"): 41,205 rows, 9,901 of them brighter than V 6.6 (was 9,000-10,000 rows).
        Assert.Equal(41_205, stars.Count);
        Assert.Equal(9_901, SkyCatalog.BrightStars.Count);
        Assert.Equal("Sirius", stars[0].ProperName);
        Assert.True(stars.Zip(stars.Skip(1)).All(p => p.First.VMag <= p.Second.VMag));
        var polaris = stars.Single(s => s.ProperName == "Polaris");
        Assert.InRange(polaris.DecDeg, 89.2, 89.3);
        Assert.Equal(110, SkyCatalog.Messier.Count());
        Assert.InRange(SkyCatalog.DeepSkyObjects.Count, 2000, 3000);
        Assert.Equal("M31", SkyCatalog.DeepSky("NGC 224")!.Id);
        Assert.NotNull(SkyCatalog.DeepSky("NGC 7000"));
        var payload = SkyScene.BuildCatalog(When);
        Assert.Equal(stars.Count, payload.Ra.Length);
        Assert.Contains(payload.Names, n => (string)n[1] == "Betelgeuse");
    }

    [Theory]
    [InlineData("sun")]
    [InlineData("moon")]
    [InlineData("mars")]
    [InlineData("saturn")]
    [InlineData("io")]
    [InlineData("hip:32349")]
    [InlineData("hip:11767")]
    [InlineData("M31")]
    public void Every_kind_of_object_can_be_described(string id)
    {
        var info = ObjectDescriber.Describe(id, When, Nyc, NewYork);
        Assert.NotNull(info);
        Assert.NotEmpty(info!.Sections);
        Assert.All(info.Sections.SelectMany(s => s.Rows), r => Assert.False(string.IsNullOrWhiteSpace(r.Value)));
        Assert.Contains(info.Sections, s => s.Title == "Position now");
    }

    [Fact]
    public void Sun_details_use_the_observer_clock()
    {
        // JPL: sunrise 12:03 UT = 07:03 EST on 3 Dec 2026; we are at 01:43 EST.
        var info = ObjectDescriber.Describe("sun", When, Nyc, NewYork)!;
        var rises = info.Sections.Single(s => s.Title == "Rise and set").Rows.Single(r => r.Label == "Rises").Value;
        Assert.StartsWith("Today 07:0", rises);
        var polaris = ObjectDescriber.Describe("hip:11767", When, Nyc, NewYork)!;
        Assert.Contains(polaris.Sections.Single(s => s.Title == "Rise and set").Rows, r => r.Value.StartsWith("Circumpolar"));
    }

    [Fact]
    public void Search_finds_planets_stars_and_messier_objects()
    {
        var svc = new AstronomyService();
        Assert.Equal("mars", svc.Search("mars")[0].Id);
        Assert.Equal("hip:32349", svc.Search("siri")[0].Id);
        Assert.Equal("M31", svc.Search("M31")[0].Id);
        Assert.Contains(svc.Search("andromeda"), r => r.Id == "M31");
        Assert.Empty(svc.Search("   "));
    }

    [Fact]
    public void Clock_runs_at_the_chosen_rate_and_returns_to_live()
    {
        var svc = new AstronomyService();
        Assert.True(svc.IsLive);
        svc.SetSimulatedTime(When);
        svc.SetRate(0);
        var t0 = svc.CurrentTime;
        Thread.Sleep(50);
        Assert.Equal(t0, svc.CurrentTime);
        svc.SetRate(3600);
        Thread.Sleep(100);
        Assert.InRange((svc.CurrentTime - t0).TotalSeconds, 300, 1200);
        svc.GoLive();
        Assert.InRange((svc.CurrentTime - DateTime.UtcNow).TotalSeconds, -1, 1);
    }

    [Fact]
    public void Frame_carries_daily_paths_with_hour_ticks_and_an_optional_track()
    {
        var svc = new AstronomyService();
        svc.SetSimulatedTime(When);
        svc.SetRate(0);
        var f = svc.BuildFrame("mars");
        Assert.Equal(2, f.Paths.Count);
        Assert.All(f.Paths, p => Assert.InRange(p.Ticks.Count, 23, 25));
        Assert.NotNull(f.Track);
        Assert.Equal("eqj", f.Track!.Frame);
        Assert.Equal(14, f.Bodies.Count); // Sun, Moon, 7 planets, Pluto, 4 Galilean moons
    }

    [Theory]
    [InlineData(2026, 0.0, 0.01)]
    [InlineData(-2499, 0.55, 0.65)] // 2500 BCE: the ecliptic has tilted ~0.6° away from J2000's
    public void Frame_carries_the_ecliptic_of_date_and_the_Sun_lies_on_it(int year, double minDeg, double maxDeg)
    {
        var svc = new AstronomyService();
        svc.SetSimulatedTime(SkyTime.FromCalendar(new CalendarDate(year, 3, 1)));
        svc.SetRate(0);
        var f = svc.BuildFrame();
        var p = f.EclipticPole!;
        double eps = 84381.406 / 3600 * Math.PI / 180;
        double fromJ2000 = Math.Acos(Math.Min(1, -p[1] * Math.Sin(eps) + p[2] * Math.Cos(eps))) * 180 / Math.PI;
        Assert.InRange(fromJ2000, minDeg, maxDeg);
        var sun = f.Bodies.Single(b => b.Id == "sun").V;
        double sunLat = Math.Asin(sun[0] * p[0] + sun[1] * p[1] + sun[2] * p[2]) * 180 / Math.PI * 3600;
        Assert.InRange(Math.Abs(sunLat), 0, 15); // ecliptic latitude of the Sun < 1" geocentric; parallax adds < 9"
    }

    [Fact]
    public void Extinction_table_has_91_altitudes_and_the_zenith_extinction()
    {
        var t = SkyScene.ExtinctionByAltitude(When, Nyc);
        Assert.Equal(92, t.Length);
        Assert.Equal(0, t[90]);
        for (int a = 1; a <= 90; a++) Assert.True(t[a - 1] >= t[a], $"not rising towards the horizon at {a}°");
        Assert.True(t[0] > t[10] && t[10] > t[30]);
        Assert.InRange(t[30], 0.2, 0.4);     // one extra air mass at 30°
        Assert.InRange(t[91], 0.2, 0.35);    // V magnitudes per air mass at the zenith, sea level
    }

    [Theory]
    [InlineData(8.0, 1, "darkest sites, keenest eyes (Bortle 1)")]
    [InlineData(7.5, 2, "truly dark site (Bortle 2)")]
    [InlineData(6.0, 5, "suburban (Bortle 5)")]
    [InlineData(4.0, 9, "inner city (Bortle 9)")]
    [InlineData(2.5, 9, "inner city, haze or bright moonlight")]
    [InlineData(7.55, 1, "darkest sites, keenest eyes (Bortle 1)")]
    [InlineData(7.54, 2, "truly dark site (Bortle 2)")]
    [InlineData(6.55, 3, "rural sky (Bortle 3)")]
    [InlineData(6.5, 4, "rural edge (Bortle 4)")]
    [InlineData(4.05, 8, "city (Bortle 8)")]
    public void Bortle_class_at_the_class_edges(double limit, int bortle, string words)
    {
        // Bortle 2001: class 1 reaches 7.6-8.0, 2 7.1-7.5, 3 6.6-7.0, 4 6.1-6.5, 5 5.6-6.0 ... 9 4.0 or brighter.
        Assert.Equal(bortle, SkyQuality.BortleClass(limit));
        Assert.Equal(words, SkyQuality.Describe(limit));
    }

    [Fact]
    public void Epoch_of_date_and_the_true_of_date_matrix_at_J2000()
    {
        var j2000 = SkyTime.FromAstro(AstroTime.FromTerrestrialTime(0));
        Assert.Equal(2000.0, SkyScene.EpochYear(j2000));
        // Precession is nothing at J2000; what is left is nutation (at most 17" in the equinox, 9" in the pole).
        var m = SkyScene.TrueOfDate(j2000);
        double[] identity = { 1, 0, 0, 0, 1, 0, 0, 0, 1 };
        for (int i = 0; i < 9; i++) Assert.InRange(Math.Abs(m[i] - identity[i]), 0, 17.2 / 206265);
        var p = Precession.Matrix(2000.0);
        for (int i = 0; i < 9; i++) Assert.Equal(identity[i], p[i], 1e-10);   // Vondrák at J2000: within 5e-12 (1 µas)
    }

    [Fact]
    public void True_of_date_is_precession_times_nutation_and_places_a_star_as_the_engine_does()
    {
        var when = SkyTime.FromAstro(AstroTime.FromTerrestrialTime((2026.9 - 2000) * 365.25));
        Assert.Equal(2026.9, SkyScene.EpochYear(when));
        var t = SkyScene.TrueOfDate(when);
        var p = Precession.Matrix(2026.9);
        // Angle between the same row of two matrices (cross-product form: TrueOfDate is rounded to 1e-9, which an
        // arccosine of the dot product would turn into arcseconds).
        static double Arcsec(double[] m, double[] n, int row)
        {
            double[] a = { m[3 * row], m[3 * row + 1], m[3 * row + 2] }, b = { n[3 * row], n[3 * row + 1], n[3 * row + 2] };
            double cx = a[1] * b[2] - a[2] * b[1], cy = a[2] * b[0] - a[0] * b[2], cz = a[0] * b[1] - a[1] * b[0];
            return Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) * 206264.806;
        }
        double pole = Arcsec(t, p, 2), equinox = Arcsec(t, p, 0);
        Assert.InRange(pole, 6, 10);        // 7.82": Δε 7.04" and Δψ sin ε 3.40"
        Assert.InRange(equinox, 0, 17.2);   // 8.55" = Δψ

        // A J2000 star through the matrix, and through the engine's own apparent place of date (aberration off).
        double raDeg = 101.2871554, decDeg = -16.7161158;    // Sirius's catalogue place
        var u = SkyScene.UnitVector(raDeg, decDeg);
        double x = t[0] * u[0] + t[1] * u[1] + t[2] * u[2], y = t[3] * u[0] + t[4] * u[1] + t[5] * u[2], z = t[6] * u[0] + t[7] * u[1] + t[8] * u[2];
        double ra = (Math.Atan2(y, x) * 180 / Math.PI + 360) % 360, dec = Math.Asin(z) * 180 / Math.PI;
        AE.DefineStar(Body.Star8, raDeg / 15, decDeg, 1000);
        var eq = AE.Equator(Body.Star8, when.Astro, new Observer(0, 0, 0), EquatorEpoch.OfDate, Aberration.None);
        Assert.InRange(StarGeometry.SepArcsec(ra, dec, eq.ra * 15, eq.dec), 0, 0.1);

        // The frame the sky view gets carries the same matrix, marked true of date.
        var svc = new AstronomyService();
        svc.SetSimulatedTime(when);
        svc.SetRate(0);
        var f = svc.BuildFrame();
        Assert.True(f.TrueOfDate);
        Assert.Equal(2026.9, f.EpochYear);
        Assert.Equal(t, f.Precession);
    }
}
