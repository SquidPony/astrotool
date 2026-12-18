using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// The conventions fixed by the 2026-12-09 archaeo audit (docs/ARCHAEO-AUDIT.md; DECISIONS 2026-12-09 "Archaeo audit"):
/// one refraction law both ways, rise azimuths as seen, the Sightline panel's limb and lunar declinations, the
/// declinations by time, the lunar extremes and the classical arcus visionis. Expected numbers are the audit's tables.
/// </summary>
public class ArchaeoAuditTests
{
    private readonly ITestOutputHelper _out;
    public ArchaeoAuditTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);
    private static readonly GeoLocation Callanish = new(58.1975, -6.7453, 40);
    private const double Deg = Math.PI / 180;
    private static Observer Obs(GeoLocation g) => new(g.LatitudeDeg, g.LongitudeDeg, g.HeightM);

    /// <summary>Sæmundsson 1986 (Meeus 16.4), true to apparent, arcminutes → degrees.</summary>
    private static double Saemundsson(double h) => 1.02 / Math.Tan((h + 10.3 / (h + 5.11)) * Deg) / 60;

    [Fact]
    public void Refraction_for_true_is_the_exact_inverse_of_Bennett()
    {
        for (double h = -1.5; h <= 90; h += 0.05)
        {
            double r = Archaeo.RefractionFromApparent(h);
            Assert.InRange(Math.Abs(Archaeo.RefractionForTrue(h - r) - r) * 3600, 0, 0.01);
        }
        Assert.Equal(34.5, Archaeo.RefractionFromApparent(0) * 60, 0.05);
        for (double h = 0; h <= 90; h += 0.25)
            Assert.InRange(Math.Abs(Archaeo.RefractionForTrue(h) - Saemundsson(h)) * 60, 0, 0.1);
    }

    [Fact]
    public void Refraction_scales_with_pressure_and_the_standard_atmosphere_by_height()
    {
        Assert.Equal(1010, Archaeo.PressureAtHeight(0), 9);
        Assert.Equal(751, Archaeo.PressureAtHeight(2430), 0.5);
        Assert.Equal(25.6, Archaeo.RefractionFromApparent(0, 751, 10) * 60, 0.05);
    }

    [Fact]
    public void Engine_refraction_is_Saemundsson_above_minus_1_and_follows_Bennett_below()
    {
        for (double h = -1; h <= 90; h += 0.1)
        {
            Assert.Equal(Saemundsson(h), AE.RefractionAngle(Refraction.Normal, h), 12);
            Assert.Equal(Saemundsson(h), AE.RefractionAngle(Refraction.JplHor, h), 12);
        }
        // Continuous at −1°.
        Assert.InRange(Math.Abs(AE.RefractionAngle(Refraction.Normal, -1.0000001) - AE.RefractionAngle(Refraction.Normal, -1)) * 3600, 0, 0.01);
        // Below −1° the engine follows Bennett's inverse less the 0.50′ join offset, tapered by (h + 90)/89 towards the
        // nadir, so it runs 0.50′ under RefractionForTrue at −1° and 1.44′ under at −2.5° (the deferred check said
        // "within 1.2′", which holds only down to −2.2°: DECISIONS 2026-12-09 "Archaeo audit").
        double Diff(double h) => (Archaeo.RefractionForTrue(h) - AE.RefractionAngle(Refraction.Normal, h)) * 60;
        double prev = 0;
        for (double h = -1; h >= -2.5; h -= 0.01)
        {
            double d = Diff(h);
            Assert.True(d >= prev - 1e-9, $"not growing at {h}");
            prev = d;
        }
        _out.WriteLine($"at -1: {Diff(-1):F3}′, -2.2: {Diff(-2.2):F3}′, -2.5: {Diff(-2.5):F3}′");
        Assert.Equal(0.50, Diff(-1), 0.01);
        Assert.InRange(Diff(-2.2), 0, 1.25);
        Assert.Equal(1.44, Diff(-2.5), 0.01);
        // JplHor keeps the value at −1° below it (unchanged from Astronomy Engine).
        Assert.Equal(Saemundsson(-1), AE.RefractionAngle(Refraction.JplHor, -2), 12);
    }

    /// <summary>
    /// The sky view's refraction (wwwroot/js/sky.js <c>refraction</c>, with its <c>bennettInverse</c> and
    /// <c>BENNETT_JOIN</c>, run as written in Node) equals the engine's RefractionAngle(Normal) to 0.01′ from −10° to
    /// 90°, so lines and bodies over a low skyline are drawn where the Sightline panel puts them. Needs <c>node</c> on
    /// the PATH; without it the test says so and checks nothing.
    /// </summary>
    [Fact]
    public void Sky_js_refraction_equals_the_engine_from_minus_10_to_90()
    {
        string sky = null!;
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(sky = Path.Combine(d.FullName, "AstroTool", "wwwroot", "js", "sky.js"))) break;
        string src = File.ReadAllText(sky);
        int a = src.IndexOf("function bennettInverse(", StringComparison.Ordinal), b = src.IndexOf("function refract(", StringComparison.Ordinal);
        Assert.True(a > 0 && b > a, "refraction functions not found in sky.js");
        string script = "const DEG = Math.PI / 180;\n" + src[a..b]
            + "\nconst out = []; for (let i = -2000; i <= 18000; i++) out.push(refraction(i / 200)); console.log(JSON.stringify(out));\n";
        string file = Path.Combine(Path.GetTempPath(), $"astrotool-refraction-{Environment.ProcessId}.js");
        File.WriteAllText(file, script);
        string json;
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo("node", $"\"{file}\"") { RedirectStandardOutput = true, UseShellExecute = false };
            System.Diagnostics.Process p;
            try { p = System.Diagnostics.Process.Start(psi)!; }
            catch (System.ComponentModel.Win32Exception) { _out.WriteLine("node not found: nothing checked"); return; }
            json = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            Assert.Equal(0, p.ExitCode);
        }
        finally { File.Delete(file); }
        var js = System.Text.Json.JsonSerializer.Deserialize<double[]>(json)!;
        Assert.Equal(20001, js.Length);
        double worst = 0;
        for (int i = 0; i < js.Length; i++)
        {
            double h = (i - 2000) / 200.0, diff = Math.Abs(js[i] - AE.RefractionAngle(Refraction.Normal, h)) * 60;
            worst = Math.Max(worst, diff);
            Assert.True(diff <= 0.01, $"at {h}°: sky.js {js[i] * 60:F4}′, engine {AE.RefractionAngle(Refraction.Normal, h) * 60:F4}′");
        }
        _out.WriteLine($"worst difference {worst:E2}′ over {js.Length} altitudes");
    }

    [Theory]
    [InlineData("Stonehenge", 49.69, 49.25, 50.12, 40.97)]
    [InlineData("Callanish", 39.56, 38.88, 40.24, 26.20)]
    public void Rise_azimuths_as_seen_on_a_flat_horizon(string site, double centre, double upper, double lower, double majorMoon)
    {
        var where = site == "Stonehenge" ? Stonehenge : Callanish;
        var t = SkyTime.FromCalendar(new CalendarDate(2026, 6, 21));
        double eps = Archaeo.MeanObliquity(t);
        double Rise(double dec, bool moon, double limb = 0) => Archaeo.RiseAzimuth(dec, where.LatitudeDeg, null, true, moon, limb)!.Value;
        Assert.Equal(centre, Rise(eps, false), 0.01);
        Assert.Equal(upper, Rise(eps, false, Archaeo.SunSemiDiameter), 0.01);
        Assert.Equal(lower, Rise(eps, false, -Archaeo.SunSemiDiameter), 0.01);
        Assert.Equal(majorMoon, Rise(eps + Archaeo.LunarInclination, true), 0.01);
    }

    /// <summary>The engine's own sunrise (upper limb, standard refraction) on the June solstice 2026: azimuth and the Sun's declination.</summary>
    private static (double Az, double Dec) EngineSunrise(GeoLocation where)
    {
        var obs = Obs(where);
        var rise = AE.SearchRiseSet(Body.Sun, obs, Direction.Rise, SkyTime.FromCalendar(new CalendarDate(2026, 6, 21)).Astro, 1)!;
        var eq = AE.Equator(Body.Sun, rise, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(rise, obs, eq.ra, eq.dec, Refraction.None);
        return (hor.azimuth, eq.dec);
    }

    [Fact]
    public void Engine_upper_limb_sunrise_agrees_with_rise_azimuth_and_the_sightline_limbs()
    {
        foreach (var (where, upper) in new[] { (Stonehenge, 49.28), (Callanish, 38.91) })
        {
            var (az, dec) = EngineSunrise(where);
            _out.WriteLine($"{where.LatitudeDeg}: engine upper-limb sunrise az {az:F3}°, δ {dec:F3}°");
            Assert.Equal(upper, az, 0.01);
        }

        // Sightline at the engine's upper-limb sunrise azimuth, apparent altitude 0 (Stonehenge, solstice 2026).
        var (a, d) = EngineSunrise(Stonehenge);
        var t = SkyTime.FromCalendar(new CalendarDate(2026, 6, 21, 4, 0, 0));
        var r = Archaeo.Sightline(a, 0, 0, 0, Stonehenge, t);
        _out.WriteLine($"upper limb {r.Sun.UpperLimbDeg:F3}° centre {r.Sun.CentreDeg:F3}° Sun {d:F3}°");
        Assert.Equal(d, r.Sun.UpperLimbDeg, 0.02);
        Assert.Equal(0.23, r.Sun.CentreDeg - r.Sun.UpperLimbDeg, 0.01);
        Assert.True(r.Sun.LowerLimbDeg > r.Sun.CentreDeg);

        // Solar matches compare the target with the Sun's centre, and list both limb offsets.
        var sol = r.Matches.Single(m => m.Id == "sol-n");
        Assert.Equal(Archaeo.MeanObliquity(t), sol.DeclinationDeg, 9);
        Assert.Equal(sol.DeclinationDeg - r.Sun.CentreDeg, sol.OffsetDeg, 9);
        Assert.Contains("upper limb", sol.Detail);
        Assert.Contains("lower limb", sol.Detail);
    }

    [Fact]
    public void Sightline_on_the_engines_moonrise_gives_the_geocentric_and_topocentric_declinations()
    {
        // Callanish, moonrise of 7 March 2025: the Moon's centre at 0° apparent altitude (true −34.5′).
        var obs = Obs(Callanish);
        var rise = AE.SearchAltitude(Body.Moon, obs, Direction.Rise, SkyTime.FromCalendar(new CalendarDate(2025, 3, 7)).Astro, 1,
            -Archaeo.RefractionFromApparent(0))!;
        var topo = AE.Equator(Body.Moon, rise, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        var hor = AE.Horizon(rise, obs, topo.ra, topo.dec, Refraction.None);
        var g = AE.RotateVector(AE.Rotation_EQJ_EQD(rise), AE.GeoMoon(rise));
        double geoDec = Math.Asin(g.z / g.Length()) / Deg;
        _out.WriteLine($"moonrise {SkyTime.FromAstro(rise)} az {hor.azimuth:F3}° topo δ {topo.dec:F3}° geo δ {geoDec:F3}°");
        Assert.Equal(25.99, hor.azimuth, 0.02);

        var t = SkyTime.FromAstro(rise);
        var r = Archaeo.Sightline(hor.azimuth, 0, 0, 0, Callanish, t);
        _out.WriteLine($"sightline δ {r.DeclinationDeg:F3}°, Moon centre {r.Moon.CentreDeg:F3}°");
        Assert.Equal(geoDec, r.Moon.CentreDeg, 0.03);         // mean parallax 57.0′ against that night's 57.8′
        Assert.Equal(topo.dec, r.DeclinationDeg, 0.01);

        // Lunar matches: the target at its geocentric declination ε + i, offset against the Moon's centre.
        var major = r.Matches.Single(m => m.Id == "major-n");
        Assert.Equal(Archaeo.MeanObliquity(t) + Archaeo.LunarInclination, major.DeclinationDeg, 9);
        Assert.Equal(major.DeclinationDeg - r.Moon.CentreDeg, major.OffsetDeg, 9);
        Assert.StartsWith("Moon's centre", major.Kind);
        Assert.Contains("upper limb", major.Detail);
        Assert.Contains("lower limb", major.Detail);
    }

    [Fact]
    public void A_star_match_below_its_magnitude_in_degrees_is_flagged()
    {
        // Regulus (V 1.4) at Stonehenge in 2026: a sightline on its rising point at 0.5° and at 2.5° apparent altitude.
        var regulus = SkyCatalog.Star("hip:49669")!;
        var t = SkyTime.FromCalendar(new CalendarDate(2026, 3, 1));
        double dec = Curvigram.AtEpoch(t, new[] { regulus }).Stars[0].DeclinationDeg;
        foreach (var (alt, flagged) in new[] { (0.5, true), (2.5, false) })
        {
            double az = Archaeo.AzimuthAt(dec, Stonehenge.LatitudeDeg, alt - Archaeo.RefractionFromApparent(alt), true)!.Value;
            var r = Archaeo.Sightline(az, alt, 0.2, 0.05, Stonehenge, t);
            var m = r.Matches.Single(x => x.Id == regulus.Id);
            _out.WriteLine($"alt {alt}: {m.Kind} offset {m.OffsetDeg:F4}°");
            Assert.InRange(Math.Abs(m.OffsetDeg), 0, 0.001);
            Assert.Equal(flagged, m.Kind.Contains("not visible this low"));
        }
    }

    [Fact]
    public void Sightline_at_751_hPa_and_5_C_has_less_refraction_and_a_higher_declination()
    {
        var t = SkyTime.FromCalendar(new CalendarDate(2026, 6, 21));
        var std = Archaeo.Sightline(49.95, 0.6, 0, 0, Stonehenge, t);
        var thin = Archaeo.Sightline(49.95, 0.6, 0, 0, Stonehenge, t, 751, 5);
        _out.WriteLine($"refraction {thin.RefractionDeg * 60:F2}′ (standard {std.RefractionDeg * 60:F2}′), Δδ {thin.DeclinationDeg - std.DeclinationDeg:F3}°");
        Assert.Equal(21.0, thin.RefractionDeg * 60, 0.05);
        Assert.Equal(27.8, std.RefractionDeg * 60, 0.05);
        Assert.Equal(0.10, thin.DeclinationDeg - std.DeclinationDeg, 0.01);
        Assert.Equal(751, thin.PressureHPa);
        Assert.Equal(5, thin.TemperatureC);
    }

    [Theory]
    [InlineData(2026, 16.47, 16.42, -16.19, -16.25, 0.74)]
    [InlineData(-1999, 16.63, 16.84, -16.70, -16.48, 0.48)]
    public void Declinations_halfway_in_time(int year, double may, double aug, double nov, double feb, double midSolstice)
    {
        var m = Archaeo.TimeMidpoints(SkyTime.FromCalendar(new CalendarDate(year, 7, 1)));
        _out.WriteLine($"{year}: {m.MayDeg:F3} {m.AugustDeg:F3} {m.NovemberDeg:F3} {m.FebruaryDeg:F3} mid {m.SpringMidSolsticeDeg:F3}");
        Assert.Equal(may, m.MayDeg, 0.01);
        Assert.Equal(aug, m.AugustDeg, 0.01);
        Assert.Equal(nov, m.NovemberDeg, 0.01);
        Assert.Equal(feb, m.FebruaryDeg, 0.01);
        Assert.Equal(midSolstice, m.SpringMidSolsticeDeg, 0.01);
    }

    [Fact]
    public void Mid_solstice_declination_in_3000_BCE() =>
        Assert.Equal(0.27, Archaeo.TimeMidpoints(SkyTime.FromCalendar(new CalendarDate(-2999, 7, 1))).SpringMidSolsticeDeg, 0.01);
}

/// <summary>The lunar extremes of the 2025 major standstill (DECISIONS 2026-12-09 "Archaeo audit"; audit finding 7).</summary>
public class LunarExtremesTests
{
    private readonly ITestOutputHelper _out;
    public LunarExtremesTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void Major_standstill_extremes_of_March_2025_with_that_nights_parallax()
    {
        var callanish = new GeoLocation(58.1975, -6.7453, 40);
        var list = LunarExtremes.Find(SkyTime.FromCalendar(new CalendarDate(2025, 1, 1)), SkyTime.FromCalendar(new CalendarDate(2026, 1, 1)), callanish);
        foreach (var e in list.Where(e => e.Time.Ut < SkyTime.FromCalendar(new CalendarDate(2025, 4, 1)).Ut))
            _out.WriteLine($"{e.Time} {(e.North ? "N" : "S")} {e.DeclinationDeg:F3}° hp {e.ParallaxDeg:F3}° rise {e.RiseAzimuthDeg:F2}°");
        var (n, s) = LunarExtremes.Envelope(list);
        Assert.Equal(28.72, n!.DeclinationDeg, 0.01);
        Assert.Equal(-28.73, s!.DeclinationDeg, 0.01);
        var nd = AstroCalendar.FromUtDays(n.Time.Ut);
        var sd = AstroCalendar.FromUtDays(s.Time.Ut);
        Assert.Equal((3, 7), (nd.Month, nd.Day));
        Assert.Equal((3, 22), (sd.Month, sd.Day));
        Assert.All(list, e => Assert.InRange(e.ParallaxDeg, 0.90, 1.02));
        Assert.All(list, e => Assert.Equal(Archaeo.RiseAzimuth(e.DeclinationDeg, callanish.LatitudeDeg, null, true, true, 0, e.ParallaxDeg)!.Value,
            e.RiseAzimuthDeg!.Value, 9));
        Assert.Equal(25.74, n.RiseAzimuthDeg!.Value, 0.01);
    }
}

/// <summary>Heliacal rising of Sirius by the classical arcus visionis (star at true altitude 0°; audit finding 3).</summary>
public class HeliacalArcusVisionisTests
{
    private readonly ITestOutputHelper _out;
    public HeliacalArcusVisionisTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Memphis = new(29.85, 31.25, 20);
    private static readonly GeoLocation Alexandria = new(31.20, 29.92, 10);
    private static CatalogStar Sirius => SkyCatalog.Star("hip:32349")!;
    private static SkyTime JulianYear(int y) => SkyTime.FromCalendar(new CalendarDate(y, 1, 1, 0, 0, 0, CalendarKind.Julian));

    private (int Month, int Day) Rising(GeoLocation where, int year, double? av, double visAlt = 0)
    {
        var r = Heliacal.Find(Sirius, JulianYear(year), where, av, visAlt);
        var d = AstroCalendar.FromUtDays(r.Rising!.Value.Ut, CalendarKind.Julian);
        _out.WriteLine($"{year} AV {r.ArcusVisionisDeg:F1}° star at {visAlt}°: {d.Day} {d.Month} (Julian)");
        return (d.Month, d.Day);
    }

    [Theory]
    [InlineData(null, 18)]
    [InlineData(9.0, 17)]
    [InlineData(10.0, 18)]
    [InlineData(11.0, 19)]
    public void Sirius_at_Memphis_in_2000_BCE(double? av, int july)
    {
        Assert.Equal((7, july), Rising(Memphis, -1999, av));
        Assert.Equal((7, july + 1), Rising(Memphis, -1999, av, 1));   // the old variant: star at 1° true altitude
    }

    [Theory]
    [InlineData(9.0, 17)]
    [InlineData(10.0, 18)]
    [InlineData(11.0, 19)]
    public void Sirius_at_Memphis_in_2770_BCE(double av, int july) => Assert.Equal((7, july), Rising(Memphis, -2769, av));

    [Fact]
    public void Sirius_at_Memphis_in_3000_BCE_stays_in_17_to_19_July()
    {
        // The audit: 17–19 July (Julian) at Memphis through pharaonic history for AV 9°–11°.
        var (m, d) = Rising(Memphis, -2999, 10);
        Assert.Equal(7, m);
        Assert.InRange(d, 17, 19);
    }

    [Fact]
    public void Censorinus_rising_of_139_CE_at_Alexandria_with_9_degrees() =>
        Assert.Equal((7, 20), Rising(Alexandria, 139, 9));

    [Fact]
    public void Method_text_names_the_definition()
    {
        var y = JulianYear(-1999);
        var classical = Heliacal.Find(Sirius, y, Memphis);
        Assert.Equal(9.9, classical.ArcusVisionisDeg, 0.05);
        Assert.Contains("true altitude 0°", classical.Method);
        Assert.Contains("Ptolemy", classical.Method);
        var variant = Heliacal.Find(Sirius, y, Memphis, 10, 1);
        Assert.Contains("1.0° true altitude", variant.Method);
        Assert.Contains("not the classical definition", variant.Method);
    }
}
