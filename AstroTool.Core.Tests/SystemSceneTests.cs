using CosineKitty;
using Xunit;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

public class SystemSceneTests
{
    private const double AuKm = 149_597_870.7;
    private static readonly SkyTime Now = SkyTime.Parse("2026-12-04T03:00:00Z");
    private static readonly SkyTime BronzeAge = SkyTime.Parse("-002499-06-21T12:00:00Z");

    private static double Lon(double[] p) { double d = Math.Atan2(p[1], p[0]) * 180 / Math.PI; return d < 0 ? d + 360 : d; }
    private static double Len(double[] p) => Math.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]);
    private static double[] Sample(double[] pts, int i) => new[] { pts[i * 3], pts[i * 3 + 1], pts[i * 3 + 2] };

    [Fact]
    public void Equinox_of_date_is_the_x_axis_at_J2000_and_62_degrees_east_of_it_in_2500_BCE()
    {
        var j2000 = SystemScene.EquinoxOfDate(SkyTime.Parse("2000-01-01T12:00:00Z"));
        Assert.InRange(j2000[0], 0.999999, 1.000001);
        Assert.InRange(j2000[1], -2e-4, 2e-4);   // nutation in longitude, up to ~17"

        // Accumulated general precession over 45 centuries: 5028.796" T + 1.105" T^2 = 62.2 degrees.
        var old = SystemScene.EquinoxOfDate(BronzeAge);
        Assert.InRange(Lon(old), 61.9, 62.6);
        Assert.InRange(old[2], -0.01, 0.01);     // the ecliptic of date is within half a degree of J2000's
        Assert.InRange(Len(old), 0.99999, 1.00001);
    }

    [Fact]
    public void Planet_orbits_carry_perihelion_aphelion_and_ascending_node_matching_published_elements()
    {
        var orbits = SystemScene.Orbits(Now).ToDictionary(o => o.Id);

        var earth = orbits["earth"];
        Assert.InRange(Len(earth.Peri!), 0.9828, 0.9838);
        Assert.InRange(Len(earth.Apo!), 1.0162, 1.0172);
        Assert.InRange(Lon(earth.Peri!), 100.5, 105.5);
        Assert.Null(earth.Node);

        var mars = orbits["mars"];
        Assert.InRange(Len(mars.Peri!), 1.380, 1.383);
        Assert.InRange(Len(mars.Apo!), 1.665, 1.667);
        Assert.InRange(Lon(mars.Peri!), 335.0, 337.0);
        Assert.InRange(Lon(mars.Node!), 49.0, 50.0);
        Assert.InRange(mars.Node![2], -1e-6, 1e-6);

        var mercury = orbits["mercury"];
        Assert.InRange(Len(mercury.Peri!), 0.3070, 0.3080);
        Assert.InRange(Lon(mercury.Peri!), 77.0, 78.0);
        Assert.InRange(Lon(mercury.Node!), 47.8, 48.8);

        Assert.InRange(Lon(orbits["jupiter"].Node!), 100.0, 101.0);
        Assert.InRange(Lon(orbits["saturn"].Node!), 113.2, 114.2);
    }

    [Fact]
    public void Satellite_orbits_are_planet_relative_and_pass_through_the_moons_current_positions()
    {
        var bodies = SystemScene.Bodies(Now).ToDictionary(b => b.Id);
        var moons = SystemScene.MoonOrbits(Now).ToDictionary(o => o.Id);
        var expectedKm = new Dictionary<string, (string Parent, double Km, double Tol)>
        {
            ["moon"] = ("earth", 384_400, 0.075),       // 356,400 to 406,700 km
            ["io"] = ("jupiter", 421_800, 0.015), ["europa"] = ("jupiter", 671_100, 0.02),
            ["ganymede"] = ("jupiter", 1_070_400, 0.015), ["callisto"] = ("jupiter", 1_882_700, 0.02),
        };
        Assert.Equal(expectedKm.Count, moons.Count);
        foreach (var (id, (parent, km, tol)) in expectedKm)
        {
            var o = moons[id];
            Assert.Equal(parent, o.Parent);
            int n = o.Pts.Length / 3;
            for (int i = 0; i < n; i++)
                Assert.InRange(Len(Sample(o.Pts, i)) * AuKm, km * (1 - tol), km * (1 + tol));
            var mid = Sample(o.Pts, n / 2);
            for (int k = 0; k < 3; k++)
                Assert.InRange(mid[k] - (bodies[id].P[k] - bodies[parent].P[k]), -3e-7, 3e-7);
        }
    }

    [Fact]
    public void Pluto_outside_the_engine_table_does_not_depend_on_what_was_asked_before()
    {
        // Pluto comes from the DE441 series from 9999 BCE to 9999 CE; beyond it the engine's integrator crawls outward
        // from the series' end state in 146-day steps and remembers them. (Until 2026-12-10 the crawl started at the
        // stock table's ends, years 0 and 4000, and these instants were just before year 0.) The far side of the
        // series' start is left to PlutoDeepTimeTests.ReadyCheckReportsTheCrawlWithoutDoingIt, so this uses the end.
        const double end = 2_921_926.95;
        var near = AstroTime.FromTerrestrialTime(end + 146 * 300.5);
        var first = AE.HelioVector(Body.Pluto, near);
        var far = AE.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(end + 146 * 2000.25));
        var again = AE.HelioVector(Body.Pluto, near);
        Assert.Equal(first.x, again.x); Assert.Equal(first.y, again.y); Assert.Equal(first.z, again.z);
        Assert.InRange(far.Length(), 29.5, 49.6);

        var inside = AE.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(end - 0.5));
        var outside = AE.HelioVector(Body.Pluto, AstroTime.FromTerrestrialTime(end + 0.5));
        Assert.InRange(Math.Sqrt(Math.Pow(inside.x - outside.x, 2) + Math.Pow(inside.y - outside.y, 2) + Math.Pow(inside.z - outside.z, 2)), 0, 0.01);   // Pluto moves ~0.003 AU a day
    }

    [Fact]
    public void Bronze_age_frame_has_every_orbit_including_Pluto()
    {
        var orbits = SystemScene.Orbits(BronzeAge).ToDictionary(o => o.Id);
        var pluto = orbits["pluto"];
        int n = pluto.Pts.Length / 3;
        for (int i = 0; i < n; i++) Assert.InRange(Len(Sample(pluto.Pts, i)), 29.5, 49.6);
        Assert.InRange(Len(pluto.Peri!), 29.5, 29.9);
        var bodies = SystemScene.Bodies(BronzeAge).ToDictionary(b => b.Id);
        var mid = Sample(pluto.Pts, n / 2);
        for (int k = 0; k < 3; k++) Assert.InRange(mid[k] - bodies["pluto"].P[k], -1e-6, 1e-6);
        Assert.InRange(Len(orbits["earth"].Peri!), 0.980, 0.985);   // e was ~0.019 then

        // The ecliptic of 2500 BCE is tilted about 0.6 degrees to that of J2000, so the Earth's orbit leaves the plane.
        var earth = orbits["earth"].Pts;
        double zMax = Enumerable.Range(0, earth.Length / 3).Max(i => Math.Abs(earth[i * 3 + 2]));
        Assert.InRange(zMax, 0.006, 0.014);
    }
}
