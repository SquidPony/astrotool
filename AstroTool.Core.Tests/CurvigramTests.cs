using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Curvigrams of declinations and their random-orientation test (DECISIONS 2026-12-10 "Curvigrams: declination statistics
/// for a set of orientations"): the list parser, the target lines at an epoch, and skyscapeR 0.2.2's RugglesRSC example.
/// </summary>
public class CurvigramTests
{
    private readonly ITestOutputHelper _out;
    public CurvigramTests(ITestOutputHelper o) => _out = o;

    private static (List<OrientationInput> Rows, List<string> Problems) Parse(string text) =>
        Curvigram.ParseList(text, 57, 1, 0.3, 2, 0);

    [Fact]
    public void Semicolons_and_tabs_read_decimal_commas_and_commas_stay_separators()
    {
        foreach (var text in new[] { "A;112,5;0,5;1,2;0,2", "A\t112,5\t0,5\t1,2\t0,2", "A,112.5,0.5,1.2,0.2", "A;112.5;0.5;1.2;0.2" })
        {
            var (rows, problems) = Parse(text);
            Assert.Empty(problems);
            var r = Assert.Single(rows);
            Assert.Equal("A", r.Name);
            Assert.Equal(112.5, r.AzimuthDeg);
            Assert.Equal(0.5, r.AzimuthSigmaDeg);
            Assert.Equal(1.2, r.ApparentAltitudeDeg);
            Assert.Equal(0.2, r.AltitudeSigmaDeg);
            Assert.Equal(57, r.LatitudeDeg);
        }

        // A spreadsheet copy on a German or French system: tab-separated, decimal commas.
        var (sheet, p2) = Parse("Temple 1\t112,5\t0,5\t1,2\t0,2\nTemple 2\t250,25\t1\t0,75\t0,1");
        Assert.Empty(p2);
        Assert.Equal(new[] { "Temple 1", "Temple 2" }, sheet.Select(r => r.Name));
        Assert.Equal(new double?[] { 112.5, 250.25 }, sheet.Select(r => r.AzimuthDeg));
        Assert.Equal(new[] { 1.2, 0.75 }, sheet.Select(r => r.ApparentAltitudeDeg));
    }

    [Fact]
    public void A_bad_row_is_named_and_the_rest_still_load()
    {
        var (rows, problems) = Parse("# comment\nA;112,5;0,5;1,2;0,2\nB;abc;1;2\nC;-17,5\nD;100;1;95\nE;-30,1;1,5");
        Assert.Equal(new[] { "A", "C", "E" }, rows.Select(r => r.Name));
        Assert.Equal(2, problems.Count);
        Assert.StartsWith("Line 3: ", problems[0]);
        Assert.StartsWith("Line 5: ", problems[1]);       // altitude 95° is out of range
        // Declination rows: name, δ [, ± δ]; the default ± δ and the null horizon altitude when not given.
        var c = rows[1];
        Assert.True(c.IsDirect);
        Assert.Equal(-17.5, c.DeclinationDeg);
        Assert.Equal(2, c.DeclinationSigmaDeg);
        Assert.Equal(1.5, rows[2].DeclinationSigmaDeg);
    }

    [Fact]
    public void The_field_logs_own_CSV_pastes_back_with_the_same_rows_and_declinations()
    {
        var t = SkyTime.FromUtc(new DateTime(2026, 6, 21, 12, 0, 0, DateTimeKind.Utc));
        var stonehenge = new GeoLocation(51.1789, -1.8262, 100);
        var callanish = new GeoLocation(58.1975, -6.7453, 40);
        var log = new[]
        {
            Measurements.Reduce(t, stonehenge, "Stonehenge, \"Heel\" stone", 49.95, 0.6, 0.5, 0.2, "manual", "axis"),
            Measurements.Reduce(t, callanish, "Callanish", 180.5, 0.62, 0.5, 0.1, "compass", "", 990, 5),
            Measurements.Reduce(t, callanish, "Callanish E row", 88.2, 1.4, 1, 0.3, "compass"),
        };
        var (rows, problems) = Curvigram.ParseList(Measurements.ToCsv(log), 0, 9, 9, 9, 0);
        Assert.Empty(problems);
        Assert.Equal(log.Select(m => m.Site), rows.Select(r => r.Name));
        for (int i = 0; i < log.Length; i++)
        {
            var (m, r) = (log[i], rows[i]);
            Assert.False(r.IsDirect);
            Assert.Equal(m.LatitudeDeg, r.LatitudeDeg, 6);
            Assert.Equal(m.AzimuthErrDeg, r.AzimuthSigmaDeg, 3);
            Assert.Equal(m.AltitudeErrDeg, r.AltitudeSigmaDeg, 3);
            Assert.Equal(m.PressureHPa, r.PressureHPa, 0);
            Assert.Equal(m.DeclinationDeg, Curvigram.Reduce(r).DeclinationDeg, 3);   // CSV keeps 3 decimals of az and alt
        }
    }

    [Theory]
    [InlineData(2026, 23.44, 0.74, 28.58, 27.68)]
    [InlineData(-2499, 23.97, 0.38, 29.12, 28.21)]
    public void Target_lines_at_latitude_57_on_a_level_horizon(int year, double solstice, double midSpring, double majorGeo, double majorSeen)
    {
        var e = Curvigram.AtEpoch(SkyTime.FromCalendar(new CalendarDate(year, 7, 1)), Array.Empty<CatalogStar>());
        var lines = Curvigram.Lines(e, 57, 0, DiscLimb.Centre);
        double D(string id) => lines.Single(l => l.Id == id).DeclinationDeg;
        foreach (var l in lines) _out.WriteLine($"{l.Id}: {l.DeclinationDeg:F3} (centre {l.CentreDeg:F3})");
        Assert.Equal(solstice, D("sol-n"), 0.01);
        Assert.Equal(midSpring, D("mid-spring"), 0.01);
        Assert.Equal(majorGeo, D("major-n-geo"), 0.01);
        Assert.Equal(majorSeen, D("major-n"), 0.01);
        Assert.Equal(-solstice, lines.Single(l => l.Id == "sol-s").CentreDeg, 0.01);
    }

    // skyscapeR 0.2.2 data(RugglesRSC): the 37 recumbent stone circle declinations of Ruggles 1999, read from the
    // package's data file (data/RugglesRSC.rda) in round 11.
    private static readonly double[] RugglesRsc =
    {
        -19.4, -31.6, -29.4, -30.8, -32.2, -32.2, -31.6, -24.8, -31.2, -31.8, -29.0, -31.0, -30.8, -30.2, -26.8, -32.6, -27.8,
        -24.2, -30.8, -29.4, -31.0, -28.4, -16.8, -16.2, -27.8, -28.8, -17.0, -25.0, -32.6, -32.4, -33.6, -30.4, -29.6, -28.6,
        -31.0, -33.6, -24.8,
    };

    [Fact]
    public void Ruggles_recumbent_stone_circles_reproduce_the_skyscapeR_vignette()
    {
        // As pasted in the card: "name, dec" rows, ± δ 2, latitude 57, level horizon 0° for the random azimuths.
        var text = string.Join("\n", RugglesRsc.Select((d, i) => FormattableString.Invariant($"RSC {i + 1}, {d}")));
        var (inputs, problems) = Curvigram.ParseList(text, 57, 1, 0.3, 2, 0);
        Assert.Empty(problems);
        Assert.Equal(37, inputs.Count);
        Assert.All(inputs, r => { Assert.True(r.IsDirect); Assert.Equal(2, r.DeclinationSigmaDeg); });

        // The curve is the plain sum of N(δ, 2) densities (kernels cut at 5σ: −19.4° is 5.3σ from −30°, 1.6e-7 left out).
        var cv = Curvigram.Curve(inputs);
        int k = Array.FindIndex(cv.X, x => Math.Abs(x + 30.0) < 1e-6);
        double exact = RugglesRsc.Sum(d => Math.Exp(-0.5 * Math.Pow((-30.0 - d) / 2, 2)) / (2 * Math.Sqrt(2 * Math.PI)));
        Assert.Equal(exact, cv.Observed[k], 1e-6);

        // skyscapeR 0.2.2 vignette (2000 simulations): p 0, z-score maxima −30.11° (10.34σ) and −17.00° (1.09σ).
        // Ours, seed 1: p = 1/2001, −30.03° (10.68σ), −17.01° (1.11σ). Tolerances: peak places 0.15°, z within the
        // spread of seeds (seed 2 gives 10.36σ) plus Monte Carlo noise.
        var r = Curvigram.Test(inputs, new CurvigramOptions(2000, 1));
        foreach (var p in r.Peaks) _out.WriteLine($"peak {p.DeclinationDeg:F3}° z {p.Z:F3}");
        _out.WriteLine($"p {r.GlobalP:G4}");
        Assert.Equal(1.0 / 2001, r.GlobalP, 12);
        var main = r.Peaks.MaxBy(p => p.Z);
        Assert.Equal(-30.11, main.DeclinationDeg, 0.15);
        Assert.InRange(main.Z, 10.0, 11.0);
        var second = Assert.Single(r.Peaks, p => Math.Abs(p.DeclinationDeg + 17.0) < 0.5);
        Assert.Equal(-17.00, second.DeclinationDeg, 0.15);
        Assert.InRange(second.Z, 0.9, 1.3);
        Assert.Contains(r.Clusters, c => c.Excess && c.StartDeg < -30.1 && c.EndDeg > -30.1 && c.PValue <= 0.001);

        // Reproducible: the same seed gives the same answer whatever the threads did.
        var again = Curvigram.Test(inputs, new CurvigramOptions(2000, 1));
        Assert.Equal(r.Z!, again.Z!);
        Assert.Equal(r.Peaks, again.Peaks);
    }

    [Fact]
    public void Horizon_point_declination_inverts_the_sightline_reduction()
    {
        // A Moon at the mean major standstill limit seen with its centre on a 1° horizon at 57° N: the declination of
        // that horizon point, reduced back with the parallax, gives the geocentric declination again.
        double dec = 28.6, lat = 57, alt = 1.0;
        double hp = Curvigram.HorizonPointDeclination(dec, lat, alt, 0, Archaeo.LunarParallax)!.Value;
        double az = Archaeo.AzimuthAt(hp, lat, alt - Archaeo.RefractionFromApparent(alt), true)!.Value;
        double hTrue = alt - Archaeo.RefractionFromApparent(alt);
        double hGeo = hTrue + Math.Asin(Math.Sin(Archaeo.LunarParallax * Math.PI / 180) * Math.Cos(hTrue * Math.PI / 180)) * 180 / Math.PI;
        Assert.Equal(dec, Archaeo.DeclinationOf(az, hGeo, lat), 4);
        Assert.Null(Curvigram.HorizonPointDeclination(40, 57, 0, 0, 0));      // circumpolar at 57° N: never on the horizon
    }
}
