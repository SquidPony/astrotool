using System.Text.Json;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// North type on typed azimuths (feature-gaps 2026-12 item 8): the IGRF field synthesis against closed-form fields of
/// single Gauss coefficients, the coefficient-file reader and its time interpolation, and the conversion to true north.
/// The IGRF-14 declinations against NOAA's calculator wait for the coefficient file (TESTS-DEFERRED 2026-12-18).
/// </summary>
public class NorthReferenceTests
{
    private readonly ITestOutputHelper _out;
    public NorthReferenceTests(ITestOutputHelper o) => _out = o;

    private const double D = Math.PI / 180;

    // ------------------------------------------------------------------ field synthesis

    private static (double[] G, double[] H) One(int n, int m, double g, double h = 0, int nmax = 2)
    {
        int size = IgrfModel.Index(nmax, nmax) + 1;
        var G = new double[size]; var H = new double[size];
        G[IgrfModel.Index(n, m)] = g; H[IgrfModel.Index(n, m)] = h;
        return (G, H);
    }

    // V = a Σ (a/r)^(n+1) (g cos mφ + h sin mφ) P_n^m(cos θ); X = −B_θ = (1/r)∂V/∂θ, Y = B_φ = −(1/(r sin θ))∂V/∂φ,
    // Z = −B_r = ∂V/∂r. At r = a, with Schmidt P10 = cos θ, P11 = sin θ, P21 = √3 sin θ cos θ, P22 = (√3/2) sin² θ:
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void Single_coefficient_fields_match_the_closed_forms(int n, int m)
    {
        double th = 60 * D, ph = 30 * D, s = Math.Sin(th), c = Math.Cos(th), g = 1000, r3 = Math.Sqrt(3);
        var (G, H) = One(n, m, g);
        var (x, y, z) = IgrfModel.Synthesise(G, H, 2, IgrfModel.ReferenceRadiusKm, th, ph);
        (double X, double Y, double Z) expected = (n, m) switch
        {
            (1, 0) => (-g * s, 0, -2 * g * c),
            (1, 1) => (g * Math.Cos(ph) * c, g * Math.Sin(ph), -2 * g * Math.Cos(ph) * s),
            (2, 1) => (g * Math.Cos(ph) * r3 * (c * c - s * s), g * Math.Sin(ph) * r3 * c, -3 * g * Math.Cos(ph) * r3 * s * c),
            _ => (g * Math.Cos(2 * ph) * r3 * s * c, g * Math.Sin(2 * ph) * r3 * s, -3 * g * Math.Cos(2 * ph) * r3 / 2 * s * s),
        };
        _out.WriteLine($"{x:F6} {y:F6} {z:F6} vs {expected}");
        Assert.Equal(expected.X, x, 1e-9);
        Assert.Equal(expected.Y, y, 1e-9);
        Assert.Equal(expected.Z, z, 1e-9);
    }

    [Fact]
    public void Field_falls_off_as_the_cube_of_distance_for_a_dipole()
    {
        var (G, H) = One(1, 0, -30000);
        var near = IgrfModel.Synthesise(G, H, 2, IgrfModel.ReferenceRadiusKm, 1, 0);
        var far = IgrfModel.Synthesise(G, H, 2, 2 * IgrfModel.ReferenceRadiusKm, 1, 0);
        Assert.Equal(near.X / 8, far.X, 1e-9);
        Assert.Equal(near.Z / 8, far.Z, 1e-9);
    }

    // ------------------------------------------------------------------ coefficient file

    private const string Tiny = """
        # a two-epoch, degree-1 file in the IAGA layout (test data, not the IGRF)
        c/s deg ord IGRF IGRF SV
        g/h n m 1900.0 1905.0 1905-10
        g  1  0 -31000 -30000  10
        g  1  1  -2000  -2000   0
        h  1  1   5000   5000   0
        """;

    [Fact]
    public void Reads_the_IAGA_layout_and_interpolates_then_extrapolates()
    {
        var m = IgrfModel.Parse(Tiny, "tiny");
        Assert.Equal(1, m.MaxDegree);
        Assert.Equal(1900, m.FirstYear);
        Assert.Equal(1910, m.LastYear);
        Assert.Null(m.Field(0, 0, 0, 1899.9));
        Assert.Null(m.Field(0, 0, 0, 1910.1));
        // On the equator at longitude 0 (geodetic = geocentric, θ = 90°): X = −g10, Y = −h11, scaled by (a/r)³ alike,
        // so D = atan2(−h11, −g10).
        Assert.Equal(Math.Atan2(-5000, 30500) / D, m.Field(0, 0, 0, 1902.5)!.Value.DeclinationDeg, 1e-9);
        Assert.Equal(Math.Atan2(-5000, 29980) / D, m.Field(0, 0, 0, 1907)!.Value.DeclinationDeg, 1e-9);
        // The (a/r)³ factor: r is WGS84's equatorial radius.
        Assert.Equal(30500 * Math.Pow(6371.2 / 6378.137, 3), m.Field(0, 0, 0, 1902.5)!.Value.NorthNt, 1e-6);
        Assert.Throws<FormatException>(() => IgrfModel.Parse("g 1 0 5", "bad"));
    }

    [Fact]
    public void An_axial_dipole_has_no_declination_anywhere_and_dips_north()
    {
        var m = IgrfModel.Parse(Tiny.Replace("-2000  -2000", "0  0").Replace("5000   5000", "0   0"), "axial");
        foreach (var (lat, lon) in new[] { (51.18, -1.83), (-33.9, 151.2), (78.2, 15.6), (0.0, 120.0) })
        {
            var f = m.Field(lat, lon, 100, 1903)!.Value;
            Assert.Equal(0, f.DeclinationDeg, 1e-9);
            Assert.Equal(Math.Sign(lat), Math.Sign(Math.Round(f.InclinationDeg, 6)));
        }
    }

    [Fact]
    public void Bundled_IGRF_when_present_spans_1900_to_2030_to_degree_13()
    {
        var m = IgrfModel.Bundled;
        _out.WriteLine(m == null ? "no IGRF-14 coefficients in this build" : $"{m.Name} {m.FirstYear}–{m.LastYear} n ≤ {m.MaxDegree}");
        if (m == null) return; // fetched with scripts/fetch-igrf14.ps1 once the owner agrees
        Assert.Equal(1900, m.FirstYear);
        Assert.Equal(2030, m.LastYear);
        Assert.Equal(13, m.MaxDegree);
    }

    // ------------------------------------------------------------------ conversion to true north

    private static readonly GeoLocation Cahokia = new(38.66, -90.06, 130);

    [Fact]
    public void True_north_passes_through()
    {
        var c = NorthTypes.Convert(NorthTypes.True, 365.5, Cahokia);
        Assert.True(c.Ok);
        Assert.Null(c.Reference);
        Assert.Equal(5.5, c.TrueAzimuthDeg, 1e-12);
    }

    [Fact]
    public void Magnetic_with_a_stated_declination()
    {
        var c = NorthTypes.Convert(NorthTypes.Magnetic, 95.0, Cahokia, new DateTime(1923, 5, 1), statedDeclinationDeg: -13.25, statedDeclinationErrDeg: 0.25);
        Assert.True(c.Ok);
        Assert.Equal(81.75, c.TrueAzimuthDeg, 1e-12);
        Assert.Equal("1923-05-01", c.Reference!.ReadingDate);
        Assert.Equal(95.0, c.Reference.OriginalAzimuthDeg);
        Assert.Equal(Math.Sqrt(0.3 * 0.3 + 0.25 * 0.25), NorthTypes.CombinedErr(0.3, c.Reference), 1e-12);
        _out.WriteLine(NorthTypes.Describe(c.Reference));
    }

    [Fact]
    public void Magnetic_from_a_model_uses_its_declination_and_refuses_outside_its_years()
    {
        var m = IgrfModel.Parse(Tiny, "tiny");
        var site = new GeoLocation(0, 0, 0);
        var c = NorthTypes.Convert(NorthTypes.Magnetic, 10, site, new DateTime(1902, 7, 2), igrf: m);
        Assert.True(c.Ok, c.Error);
        double d = m.Field(0, 0, 0, NorthTypes.DecimalYear(new DateTime(1902, 7, 2)))!.Value.DeclinationDeg;
        Assert.Equal(10 + d, c.TrueAzimuthDeg, 1e-9);
        Assert.Equal(1.0, c.Reference!.CorrectionErrDeg); // before 1945: the working figure
        Assert.Contains("not definitive", c.Warning);
        var late = NorthTypes.Convert(NorthTypes.Magnetic, 10, site, new DateTime(1950, 1, 1), igrf: m);
        Assert.False(late.Ok);
        Assert.Contains("covers 1900 to 1910", late.Error);
        Assert.False(NorthTypes.Convert(NorthTypes.Magnetic, 10, site, null, igrf: m).Ok); // no date
        if (IgrfModel.Bundled == null)
            Assert.Contains("no IGRF coefficients", NorthTypes.Convert(NorthTypes.Magnetic, 10, site, new DateTime(1990, 1, 1)).Error);
    }

    [Fact]
    public void Magnetic_refused_in_the_blackout_zone()
    {
        // A field of 1000 nT horizontal at the equator: under NOAA's 2000 nT limit.
        var weak = IgrfModel.Parse(Tiny.Replace("-31000 -30000", "-1000 -1000").Replace("-2000  -2000", "0  0").Replace("5000   5000", "0   0"), "weak");
        var c = NorthTypes.Convert(NorthTypes.Magnetic, 10, new GeoLocation(0, 0), new DateTime(1903, 1, 1), igrf: weak);
        Assert.False(c.Ok);
        Assert.Contains("blackout", c.Error);
    }

    [Fact]
    public void Grid_bearings_get_the_convergence_at_the_site()
    {
        // The OS worked-example point (TransverseMercatorTests): grid north lies east of true north there.
        var site = new GeoLocation(52 + 39 / 60.0 + 27.2531 / 3600, 1 + 43 / 60.0 + 4.5177 / 3600);
        double gamma = TransverseMercator.Convergence(TransverseMercator.NationalGrid, site.LatitudeDeg, site.LongitudeDeg)!.Value;
        var c = NorthTypes.Convert(NorthTypes.Osgb, 120, site);
        Assert.True(c.Ok);
        Assert.Null(c.Warning);
        Assert.Equal(120 + gamma, c.TrueAzimuthDeg, 1e-12);
        Assert.Equal(0, c.Reference!.CorrectionErrDeg);
        Assert.Equal(0.4, NorthTypes.CombinedErr(0.4, c.Reference), 1e-12);
        _out.WriteLine(NorthTypes.Describe(c.Reference));

        // UTM at Cahokia: zone 15 from the position, east of its central meridian (93° W).
        var u = NorthTypes.Convert(NorthTypes.Utm, 90, Cahokia);
        Assert.Contains("UTM zone 15N", u.Reference!.Model);
        Assert.True(u.Reference.CorrectionDeg > 1.8 && u.Reference.CorrectionDeg < 1.9);
        // A plan in the neighbouring zone 16 (an easy mistake): the convergence flips sign and the app warns.
        var u16 = NorthTypes.Convert(NorthTypes.Utm, 90, Cahokia, utmZone: 16);
        Assert.True(u16.Reference!.CorrectionDeg < 0);
        Assert.Null(u16.Warning); // 2.94° from zone 16's meridian: still inside the usual band
        Assert.NotNull(NorthTypes.Convert(NorthTypes.Itm, 90, new GeoLocation(51.18, -1.83)).Warning); // Irish grid used in Wiltshire
        Assert.NotNull(NorthTypes.Convert(NorthTypes.Osgb, 90, new GeoLocation(53.6947, -6.4755)).Warning); // OS grid at Newgrange
        Assert.Null(NorthTypes.Convert(NorthTypes.Osgb, 90, new GeoLocation(55.30, -5.79)).Warning); // Mull of Kintyre
        Assert.Null(NorthTypes.Convert(NorthTypes.Osgb, 90, new GeoLocation(58.1977, -6.7448)).Warning); // Callanish, Lewis
        Assert.False(NorthTypes.Convert(NorthTypes.Itm, 90, Cahokia).Ok); // 82° from its central meridian
    }

    [Fact]
    public void North_reference_is_saved_with_the_method_and_read_back()
    {
        var c = NorthTypes.Convert(NorthTypes.Utm, 90, Cahokia);
        var method = SightlineMethods.ForTyped(SightlineMethods.Map, "USGS plan 1960", SightlineMethods.PositionTyped, null, null, "1.23.0") with { North = c.Reference };
        var m = Measurements.Reduce(new SkyTime(9000), Cahokia, "Cahokia", c.TrueAzimuthDeg, 0.5, NorthTypes.CombinedErr(0.5, c.Reference), 0.1, "manual", "", null, null, method);
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var json = JsonSerializer.Serialize(m, web);
        Assert.Contains("\"north\":{\"type\":\"utm\"", json);
        var back = JsonSerializer.Deserialize<Measurement>(json, web)!;
        Assert.Equal(m.Method, back.Method);
        Assert.Null(SightlineMethods.Check(back.Method!));
        Assert.Contains("typed against utm grid north", SightlineMethods.Summary(back.Method));
        string csv = Measurements.ToCsv(new[] { m });
        Assert.Contains(",utm,90.000,", csv);
    }
}
