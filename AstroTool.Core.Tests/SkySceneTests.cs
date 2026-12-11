using Xunit;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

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
}
