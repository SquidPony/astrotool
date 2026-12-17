using System.Diagnostics;
using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// The medicine-wheel tool against the numbers Eddy (1974, Science 184: 1035–1043) published for the Big Horn wheel:
/// his Table 1 declinations, his azimuth differences and his Aldebaran dating (A.D. 1500–1900, most probably 1700).
/// Reading notes: docs/research/medicine-wheels.md.
/// </summary>
public class MedicineWheelTests
{
    private readonly ITestOutputHelper _out;
    public MedicineWheelTests(ITestOutputHelper o) => _out = o;

    private static MedicineWheelSite Wheel => MedicineWheelData.Bighorn;

    [Fact]
    public void Data_cites_a_source_for_every_line_and_cairn()
    {
        foreach (var l in Wheel.Alignments)
        {
            Assert.False(string.IsNullOrWhiteSpace(l.Source));
            Assert.False(string.IsNullOrWhiteSpace(l.ClaimedBy));
            if (l.ClaimTarget is { } id && id.StartsWith("hip:")) Assert.NotNull(SkyCatalog.Star(id));
        }
        foreach (var k in Wheel.SourceKeys) Assert.NotNull(MedicineWheelData.Source(k));
        Assert.Equal(6, Wheel.Cairns.Count);
    }

    [Fact]
    public void Cairn_positions_reproduce_Eddys_line_azimuths()
    {
        // Eddy's Table 1 lines through O are the reverse of Table 2's cairn azimuths; FA and FB must follow from the positions.
        foreach (var l in Wheel.Alignments.Where(l => !l.Derived))
        {
            double az = MedicineWheels.AzimuthBetween(Wheel, l.From, l.To);
            _out.WriteLine($"{l.Id}: published {l.AzimuthDeg:F1}°, from cairn positions {az:F1}°");
            Assert.InRange(Math.Abs(MedicineWheels.Wrap180(az - l.AzimuthDeg)), 0, 0.6);
        }
        Assert.InRange(MedicineWheels.AzimuthBetween(Wheel, "F", "D"), 142.5, 143.3);
    }

    [Fact]
    public void Declinations_match_Eddys_Table_1()
    {
        // Eddy reduced with "measured horizon dip angle and calculated refraction" (p. 1037). With Bennett's refraction
        // at the site's pressure (about 710 hPa at 2940 m) the published dip angles reproduce his column within 0.3°.
        var lines = MedicineWheels.Reduce(Wheel, MedicineWheels.JuneSolstice(1972), WheelHorizonMode.Published);
        foreach (var r in lines.Where(r => r.Line.PublishedDecDeg != null))
        {
            double d = r.DeclinationDeg - r.Line.PublishedDecDeg!.Value;
            _out.WriteLine($"{r.Line.Id}: Eddy {r.Line.PublishedDecDeg:+0.0;-0.0}°, here {r.DeclinationDeg:+0.00;-0.00}° ({d:+0.00;-0.00}); range {r.MinDeg:F2}…{r.MaxDeg:F2}");
            Assert.InRange(d, -0.35, 0.35);
        }
    }

    [Fact]
    public void Solstice_and_star_offsets_at_1972_agree_with_Eddy()
    {
        // Eddy Table 1, "declination difference" (epoch 1972): EO 0.2, CO 2.1, FO (Sirius) 1.0, FA (Aldebaran) 0.1,
        // FB (Rigel) 1.5, EB (Aldebaran) 2.4. Our star declinations are of date (1972), his rounded to 0.1°.
        var expected = new Dictionary<string, double> { ["EO"] = 0.2, ["CO"] = 2.1, ["FO"] = 1.0, ["FA"] = 0.1, ["FB"] = 1.5, ["EB"] = 2.4 };
        var lines = MedicineWheels.Reduce(Wheel, MedicineWheels.JuneSolstice(1972), WheelHorizonMode.Published);
        foreach (var (id, want) in expected)
        {
            var r = lines.First(x => x.Line.Id == id);
            var target = r.Line.ClaimTarget!.StartsWith("hip:") ? r.Line.ClaimTarget : "sun";
            var m = r.Targets.First(t => t.Target.Id == target);
            // Eddy compared star declination with the line's (no limb); for the Sun, the line's plain declination with ε.
            double off = m.Target.IsSun ? m.TargetDecDeg - r.DeclinationDeg : m.OffsetDeg;
            _out.WriteLine($"{id}: |Δδ| Eddy {want:F1}°, here {Math.Abs(off):F2}° · az diff here {m.AzimuthDiffDeg:+0.0;-0.0}° (target {m.AzimuthDeg:F1}°)");
            Assert.InRange(Math.Abs(off), want - 0.4, want + 0.4);
        }
    }

    [Fact]
    public void Aldebaran_solstice_separation_rate_matches_Eddy_but_not_his_zero_point()
    {
        // Eddy (pp. 1040–1041): on 21 June Aldebaran "now" (1972) rises about 9° before the Sun; 11° (± 1° ≈ ± 200 years)
        // put the FA line in A.D. 1500–1900, most probably 1700. Here, with the FA horizon (−0.6°, refraction at 710 hPa),
        // the Sun stands only about 6.8° below Aldebaran's horizon at the 1972 solstice (a hand reduction with the spherical
        // formulas gives the same), so 11° falls near A.D. 1200, not 1700. The rate agrees with Eddy's (0.5°–0.6° per
        // century). The discrepancy is recorded in docs/research/medicine-wheels.md as an open question.
        var sw = Stopwatch.StartNew();
        var rows = MedicineWheels.Scan(Wheel, 1000, 2000, 50, WheelHorizonMode.Published,
            stars: new[] { MedicineWheels.Target("hip:21421")! });
        foreach (var r in rows)
        {
            var h = r.Heliacal[0];
            _out.WriteLine($"{r.Year}: Sun {h.SolsticeSeparationDeg:F2}° below Aldebaran's horizon at the solstice; heliacal rising (AV 11°) {h.DaysAfterSolstice:+0;-0} d from the solstice, az {h.RisingAzimuthDeg:F1}°");
        }
        var (year, from, to) = MedicineWheels.DateBySeparation(rows, "hip:21421");
        _out.WriteLine($"11° at {year:F0}; 10°–12°: {from:F0}–{to:F0}; scan {sw.ElapsedMilliseconds} ms");
        double s1000 = rows.First(r => r.Year == 1000).Heliacal[0].SolsticeSeparationDeg;
        double s1950 = rows.First(r => r.Year == 1950).Heliacal[0].SolsticeSeparationDeg;
        Assert.InRange(s1950, 6.0, 7.5);
        Assert.InRange((s1000 - s1950) / 9.5, 0.45, 0.75); // degrees per century; Eddy's ±1° ≈ ±200 years
        Assert.NotNull(year);
        Assert.InRange(year!.Value, 1000, 1400);
    }

    [Fact]
    public void Heliacal_order_is_Aldebaran_Rigel_Sirius_about_a_month_apart()
    {
        // Eddy p. 1040: Rigel rose heliacally almost exactly one lunar month after Aldebaran (at the solstice), Sirius
        // about another month later. Checked at A.D. 1700 with his 11° arcus visionis.
        var res = new[] { "hip:21421", "hip:24436", "hip:32349" }
            .Select(id => MedicineWheels.HeliacalAt(Wheel, MedicineWheels.Target(id)!, 1700, WheelHorizonMode.Published)).ToList();
        foreach (var h in res) _out.WriteLine($"{h.Target.Name}: {h.DaysAfterSolstice:+0.0;-0.0} d from the solstice, horizon {h.HorizonAltDeg:+0.0;-0.0}°, az {h.RisingAzimuthDeg:F1}°");
        Assert.All(res, h => Assert.NotNull(h.DaysAfterSolstice));
        Assert.InRange(res[0].DaysAfterSolstice!.Value, -8, 8);
        double r1 = res[1].DaysAfterSolstice!.Value - res[0].DaysAfterSolstice!.Value;
        double r2 = res[2].DaysAfterSolstice!.Value - res[1].DaysAfterSolstice!.Value;
        Assert.InRange(r1, 20, 36);
        Assert.InRange(r2, 20, 40);
    }

    [Fact]
    public void Pole_and_zenith_stars_follow_precession()
    {
        double lat = Wheel.LatitudeDeg;
        var pole = MedicineWheels.PoleStars(lat, new[] { -2800, 2000 }, 4.0, 5);
        Assert.Contains(pole, r => r.Year == -2800 && r.Star.ProperName.StartsWith("Thub") && r.PolarDistanceDeg < 1);
        Assert.Contains(pole, r => r.Year == 2000 && r.Star.ProperName.StartsWith("Polar") && r.PolarDistanceDeg < 1);
        var polaris = pole.First(r => r.Year == 2000 && r.Star.ProperName.StartsWith("Polar"));
        Assert.InRange(polaris.WestElongationAzDeg!.Value, 358.5, 359.5);

        var zen = MedicineWheels.ZenithStars(lat, new[] { 1000, 2000 }, 1.0, 3);
        foreach (var z in zen) _out.WriteLine($"{z.Year}: {z.Star.DisplayName} δ {z.DeclinationDeg:F2}°, z {z.ZenithDistanceDeg:+0.00;-0.00}°");
        // Capella (δ ≈ +46.0° in 2000) passes about 1.2° north of the zenith at 44.8° N today.
        var cap = zen.First(z => z.Year == 2000 && z.Star.Hip == 24608);
        Assert.InRange(cap.ZenithDistanceDeg, -1.5, -0.9);
    }

    [Fact]
    public void Curvigram_text_parses_back()
    {
        var text = MedicineWheels.CurvigramText(Wheel, WheelHorizonMode.Published, null);
        var (rows, problems) = Curvigram.ParseList(text, 0, 1, 0.2, 0.5, 0);
        Assert.Empty(problems);
        Assert.Equal(Wheel.Alignments.Count, rows.Count);
        Assert.All(rows, r => Assert.Equal(Wheel.LatitudeDeg, r.LatitudeDeg, 3));
        Assert.Contains(rows, r => r.Name.EndsWith("FA") && Math.Abs(r.AzimuthDeg!.Value - 65) < 1e-9 && Math.Abs(r.ApparentAltitudeDeg + 0.6) < 1e-9);
    }
}
