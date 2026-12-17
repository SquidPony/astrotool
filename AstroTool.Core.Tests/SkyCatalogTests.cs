using System.Globalization;
using System.Runtime.InteropServices;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Angles between catalogue places, and a grid that finds close pairs among many stars.</summary>
internal static class StarGeometry
{
    public static double[] Unit(double raDeg, double decDeg)
    {
        double ra = raDeg * Math.PI / 180, dec = decDeg * Math.PI / 180;
        return new[] { Math.Cos(dec) * Math.Cos(ra), Math.Cos(dec) * Math.Sin(ra), Math.Sin(dec) };
    }

    /// <summary>Separation in arcseconds (atan2 form: exact for tiny and large angles alike).</summary>
    public static double SepArcsec(double ra1, double dec1, double ra2, double dec2)
    {
        var a = Unit(ra1, dec1);
        var b = Unit(ra2, dec2);
        double cx = a[1] * b[2] - a[2] * b[1], cy = a[2] * b[0] - a[0] * b[2], cz = a[0] * b[1] - a[1] * b[0];
        double dot = a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        return Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), dot) * 180 / Math.PI * 3600;
    }

    /// <summary>
    /// Places hashed into cubes of side <paramref name="radiusArcsec"/> on the unit sphere: every pair closer than that lies
    /// in the same or a neighbouring cube.
    /// </summary>
    public sealed class Grid
    {
        private readonly double _cell;
        private readonly Dictionary<(long, long, long), List<int>> _cells = new();
        private readonly List<(double Ra, double Dec)> _places = new();

        public Grid(double radiusArcsec) => _cell = radiusArcsec / 3600 * Math.PI / 180;

        private (long, long, long) Key(double[] v) =>
            ((long)Math.Floor(v[0] / _cell), (long)Math.Floor(v[1] / _cell), (long)Math.Floor(v[2] / _cell));

        public void Add(double raDeg, double decDeg)
        {
            var k = Key(Unit(raDeg, decDeg));
            if (!_cells.TryGetValue(k, out var list)) _cells[k] = list = new List<int>();
            list.Add(_places.Count);
            _places.Add((raDeg, decDeg));
        }

        /// <summary>Indices (in the order added) of the places within <paramref name="radiusArcsec"/> of a place.</summary>
        public IEnumerable<(int Index, double SepArcsec)> Near(double raDeg, double decDeg, double radiusArcsec)
        {
            var (x, y, z) = Key(Unit(raDeg, decDeg));
            for (long i = x - 1; i <= x + 1; i++)
                for (long j = y - 1; j <= y + 1; j++)
                    for (long k = z - 1; k <= z + 1; k++)
                    {
                        if (!_cells.TryGetValue((i, j, k), out var list)) continue;
                        foreach (int n in list)
                        {
                            double s = SepArcsec(raDeg, decDeg, _places[n].Ra, _places[n].Dec);
                            if (s < radiusArcsec) yield return (n, s);
                        }
                    }
        }
    }
}

/// <summary>
/// The main star list (stars.csv, embedded): its size and order, the two-step start-up read, the row parser, the
/// restored bright stars, the binary-star motions and the variable-star column (DECISIONS.md 2026-12-10: "Missing
/// bright stars restored", "Radial velocities", "Binary stars", "Castor and Porrima", "Mira variables").
/// </summary>
public class SkyCatalogTests
{
    private readonly ITestOutputHelper _out;
    public SkyCatalogTests(ITestOutputHelper o) => _out = o;

    private static CatalogStar Hip(int hip) => SkyCatalog.Star("hip:" + hip.ToString(CultureInfo.InvariantCulture))!;

    [Fact]
    public void Catalogue_has_41205_rows_brightest_first_with_unique_ids_all_brighter_than_V8()
    {
        var stars = SkyCatalog.Stars;
        Assert.Equal(41_205, stars.Count);
        for (int i = 1; i < stars.Count; i++) Assert.True(stars[i - 1].VMag <= stars[i].VMag, $"row {i} out of order");
        Assert.Equal(stars.Count, stars.Select(s => s.Hip).Distinct().Count());
        Assert.All(stars, s => Assert.True(s.VMag < 8.0, $"{s.Id} V {s.VMag}"));
        // Names come from the bright list only (the file's header: "names (V < 6.6 only)").
        Assert.All(stars.Where(s => s.ProperName.Length > 0), s => Assert.True(s.VMag < SkyCatalog.BrightLimit, $"{s.ProperName} V {s.VMag}"));
    }

    [Fact]
    public void Bright_stars_are_exactly_the_first_rows_of_the_whole_list()
    {
        var bright = SkyCatalog.BrightStars;
        var stars = SkyCatalog.Stars;
        Assert.Equal(9_901, bright.Count);
        for (int i = 0; i < bright.Count; i++) Assert.Same(stars[i], bright[i]);
        Assert.All(bright, s => Assert.True(s.VMag < 6.6));
        Assert.True(stars[bright.Count].VMag >= 6.6);
    }

    [Fact]
    public void Two_threads_touching_the_lists_at_once_get_the_same_lists()
    {
        var results = new (IReadOnlyList<CatalogStar> Stars, IReadOnlyList<CatalogStar> Bright)[8];
        using var go = new ManualResetEventSlim();
        var threads = Enumerable.Range(0, results.Length).Select(i => new Thread(() =>
        {
            go.Wait();
            if (i % 2 == 0) results[i] = (SkyCatalog.Stars, SkyCatalog.BrightStars);
            else { var bright = SkyCatalog.BrightStars; results[i] = (SkyCatalog.Stars, bright); } // the other order
        })).ToList();
        threads.ForEach(t => t.Start());
        go.Set();
        threads.ForEach(t => t.Join());
        Assert.All(results, r => { Assert.Same(results[0].Stars, r.Stars); Assert.Same(results[0].Bright, r.Bright); });
        Assert.Same(results[0].Stars[0], results[0].Bright[0]);
    }

    /// <summary>An independent reading of the embedded file: a plain quote-aware splitter, no shortcuts.</summary>
    private static List<CatalogStar> ReadFileIndependently()
    {
        using var stream = typeof(SkyCatalog).Assembly.GetManifestResourceStream("AstroTool.Core.Data.stars.csv")!;
        using var reader = new StreamReader(stream);
        var list = new List<CatalogStar>();
        bool header = true;
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#') continue;
            if (header) { header = false; continue; }
            var c = new List<string>();
            var sb = new System.Text.StringBuilder();
            bool q = false;
            foreach (char ch in line)
            {
                if (ch == '"') q = !q;
                else if (ch == ',' && !q) { c.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            c.Add(sb.ToString());
            double D(int i) => double.Parse(c[i], CultureInfo.InvariantCulture);
            list.Add(new CatalogStar(int.Parse(c[0], CultureInfo.InvariantCulture), D(1), D(2), D(3), D(4), D(5), D(6),
                c[7].Length == 0 ? null : D(7), c[8], c[9].Length == 0 ? 0 : int.Parse(c[9], CultureInfo.InvariantCulture),
                c[10], c[11], c[12], c[13], c.Count > 14 && c[14].Length > 0 ? D(14) : null, c.Count > 15 ? c[15] : ""));
        }
        return list;
    }

    [Fact]
    public void Every_row_reads_field_for_field_as_a_plain_csv_reader_reads_it()
    {
        var expected = ReadFileIndependently();
        var stars = SkyCatalog.Stars;
        Assert.Equal(expected.Count, stars.Count);
        for (int i = 0; i < stars.Count; i++) Assert.Equal(expected[i], stars[i]); // records: every field compared
    }

    [Theory]
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,K0III,123,,,,Ori", null, "")]               // 14 cells (oldest layout)
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,K0III,123,,,,Ori,", null, "")]              // 15 cells, empty rv
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,K0III,123,,,,Ori,12.5", 12.5, "")]          // 15 cells, rv
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,K0III,123,,,,Ori,-3,X Ori;M;5;9;V;300;8.1", -3.0, "X Ori;M;5;9;V;300;8.1")]
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,\"K0,III\",123,,,,Ori", null, "")]          // quoted: general splitter
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,\"K0,III\",123,,,,Ori,", null, "")]
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,\"K0,III\",123,,,,Ori,12.5", 12.5, "")]
    [InlineData("7,10.5,-20.25,1.5,-2.5,3.0,5.5,0.5,\"K0,III\",123,,,,Ori,-3,X Ori;M;5;9;V;300;8.1", -3.0, "X Ori;M;5;9;V;300;8.1")]
    public void Row_parser_takes_old_and_new_layouts_quoted_or_not(string row, double? rv, string variability)
    {
        var s = SkyCatalog.ParseStarRow(row);
        Assert.Equal((7, 10.5, -20.25, 1.5, -2.5, 3.0, 5.5, 0.5, 123, "Ori"),
            (s.Hip, s.RaDeg, s.DecDeg, s.PmRaMas, s.PmDecMas, s.ParallaxMas, s.VMag, s.BV!.Value, s.Hd, s.ConstellationAbbr));
        Assert.Equal(row.Contains('"') ? "K0,III" : "K0III", s.SpectralType);
        Assert.Equal(rv, s.RadialVelocityKms);
        Assert.Equal(variability, s.Variability);
    }

    [Fact]
    public void Catalogue_parts_unpack_to_the_whole_catalogue()
    {
        foreach (var when in new[] { SkyTime.FromCalendar(new CalendarDate(2026, 6, 1)), SkyTime.FromCalendar(new CalendarDate(1, 6, 1)),
                     SkyTime.FromCalendar(new CalendarDate(-2999, 6, 1)) })
        {
            var whole = SkyScene.BuildCatalog(when);
            double epoch = SkyScene.CatalogEpoch(when);
            Assert.Equal(whole.Epoch, epoch);
            var head = SkyScene.BuildCatalogHead(epoch);
            var rest = SkyScene.BuildCatalogRest(epoch);
            Assert.Equal((0, SkyCatalog.BrightStars.Count, false), (head.Start, head.Count, head.Last));
            Assert.Equal((head.Count, whole.Ra.Length - head.Count, true), (rest.Start, rest.Count, rest.Last));
            foreach (var part in new[] { head, rest })
            {
                Assert.Equal(epoch, part.Epoch);
                Assert.Equal(part.Count * SceneCatalogPart.BytesPerStar, part.Stars.Length);
                var f = MemoryMarshal.Cast<byte, float>(part.Stars.AsSpan(0, part.Count * 16));
                var hip = MemoryMarshal.Cast<byte, int>(part.Stars.AsSpan(part.Count * 16));
                for (int i = 0; i < part.Count; i++)
                {
                    int k = part.Start + i;
                    Assert.Equal(whole.Ra[k], f[i]);
                    Assert.Equal(whole.Dec[k], f[part.Count + i]);
                    Assert.Equal(whole.Mag[k], f[2 * part.Count + i]);
                    Assert.Equal(whole.Bv[k], f[3 * part.Count + i]);
                    Assert.Equal(whole.Hip[k], hip[i]);
                }
            }
            // Names carry indices into the whole list, so the two parts' names together are the whole catalogue's.
            var names = head.Names.Concat(rest.Names).Select(n => ((int)n[0], (string)n[1])).ToList();
            Assert.Equal(whole.Names.Select(n => ((int)n[0], (string)n[1])), names);
            Assert.All(rest.Names, n => Assert.True((int)n[0] >= rest.Start));
            Assert.Null(head.Deep);
            Assert.Null(rest.Deep);

            var deep = SkyScene.BuildCatalogDeep(epoch);
            Assert.Equal(0, deep.Count);
            Assert.Empty(deep.Stars);
            Assert.Empty(deep.Names);
            Assert.Equal(whole.Deep.Count, deep.Deep!.Count);
            for (int i = 0; i < whole.Deep.Count; i++) Assert.Equal(whole.Deep[i], deep.Deep[i]);
        }
    }

    [Fact]
    public void Restored_unsolved_Hipparcos_entries_xi_UMa_and_xi_Sco()
    {
        var xiUma = Hip(55203);
        Assert.Equal(169.5455, xiUma.RaDeg, 0.00005);
        Assert.Equal(31.5292, xiUma.DecDeg, 0.00005);
        Assert.Equal((3.79, -453.7, -591.4, "Alula Australis"), (xiUma.VMag, xiUma.PmRaMas, xiUma.PmDecMas, xiUma.ProperName));
        var xiSco = Hip(78727);
        Assert.Equal(4.16, xiSco.VMag);
        Assert.Equal("", xiSco.ProperName);
        Assert.Equal("ξ Sco", xiSco.Designation);
        Assert.Equal("ξ Sco", xiSco.DisplayName);
        Assert.Single(SkyCatalog.Stars, s => s.ProperName == "Grafias"); // ζ² Sco keeps it; ξ Sco had it twice
    }

    [Fact]
    public void Stars_Hipparcos_never_observed_are_listed_under_their_Tycho_name()
    {
        int id = CatalogStar.PackTycho(8140, 6534, 1);
        Assert.Equal(1_533_489_176, id);
        var gamma1Vel = Hip(id);
        Assert.False(gamma1Vel.HasHip);
        Assert.Equal("TYC 8140-6534-1", gamma1Vel.TychoName);
        Assert.Equal("γ1 Vel", gamma1Vel.DisplayName);
        Assert.Equal("TYC 8140-6534-1 · HD 68243", gamma1Vel.CatalogueIds);

        var sirius = Hip(32349);
        Assert.True(sirius.HasHip);
        Assert.Null(sirius.TychoName);
        Assert.Equal("HIP 32349 · HD 48915", sirius.CatalogueIds);

        // No designation and no Hipparcos number: the HD number (the star beside Acrux), else the Tycho-2 name.
        Assert.Equal("HD 108250", SkyCatalog.Stars.Single(s => !s.HasHip && s.Hd == 108250).DisplayName);
        var noHd = Hip(CatalogStar.PackTycho(8745, 250, 1));
        Assert.Equal(0, noHd.Hd);
        Assert.Equal("TYC 8745-250-1", noHd.DisplayName);
        Assert.Equal("TYC 8745-250-1", noHd.CatalogueIds);

        var svc = new AstronomyService();
        Assert.Equal(gamma1Vel.Id, svc.Search("HD 68243")[0].Id);
        Assert.Equal(gamma1Vel.Id, svc.Search("TYC 8140-6534-1")[0].Id);
    }

    [Fact]
    public void Search_takes_spelled_out_Greek_letters()
    {
        // Tier 2 check 2026-12-11: "xi UMa" found nothing, only "ξ UMa" did.
        var svc = new AstronomyService();
        Assert.Equal("hip:55203", svc.Search("xi UMa")[0].Id);
        Assert.Equal("hip:55203", svc.Search("XI uma")[0].Id);
        Assert.Equal("hip:32349", svc.Search("alpha CMa")[0].Id);
        Assert.Equal("hip:32349", svc.Search("alf CMa")[0].Id);
        Assert.Equal(Hip(CatalogStar.PackTycho(8140, 6534, 1)).Id, svc.Search("gamma1 Vel")[0].Id);
        Assert.Equal("ξ UMa", AstronomyService.WithGreekLetter("xi UMa"));
        Assert.Equal("γ2 Vel", AstronomyService.WithGreekLetter("gamma2 Vel"));
        Assert.Null(AstronomyService.WithGreekLetter("Xihe"));
        Assert.Null(AstronomyService.WithGreekLetter("Mira"));
        Assert.Equal("mars", svc.Search("mars")[0].Id); // ordinary names unchanged
    }

    [Fact]
    public void No_star_is_listed_twice_and_close_pairs_keep_their_separation()
    {
        var stars = SkyCatalog.Stars;
        var grid = new StarGeometry.Grid(3);
        foreach (var s in stars) grid.Add(s.RaDeg, s.DecDeg);
        var close = new List<string>();
        for (int i = 0; i < stars.Count; i++)
            foreach (var (j, sep) in grid.Near(stars[i].RaDeg, stars[i].DecDeg, 3))
                if (j > i) close.Add($"{stars[i].Id} {stars[j].Id} {sep:F2}\"");
        Assert.True(close.Count == 0, "stars within 3\": " + string.Join(", ", close));

        var mizarA = Hip(65378);
        var mizarB = SkyCatalog.Stars.Single(s => !s.HasHip && s.Hd == 116657);
        Assert.Equal((2.23, 3.95), (mizarA.VMag, mizarB.VMag));
        Assert.Equal(14.4, StarGeometry.SepArcsec(mizarA.RaDeg, mizarA.DecDeg, mizarB.RaDeg, mizarB.DecDeg), 0.05);
        var gamma2Vel = Hip(39953);
        var gamma1Vel = Hip(CatalogStar.PackTycho(8140, 6534, 1));
        Assert.Equal(41, StarGeometry.SepArcsec(gamma2Vel.RaDeg, gamma2Vel.DecDeg, gamma1Vel.RaDeg, gamma1Vel.DecDeg), 0.5);
    }

    [Fact]
    public void Radial_velocities_from_Pulkovo_and_the_Bright_Star_Catalogue()
    {
        Assert.Equal(-7.7, Hip(32349).RadialVelocityKms);   // Sirius: Bond et al. 2017 system velocity (was -5.5)
        Assert.Equal(-5.2, Hip(69673).RadialVelocityKms);   // Arcturus
        Assert.Equal(1.0, Hip(65474).RadialVelocityKms);    // Spica, from the Bright Star Catalogue (whole km/s)
        var faintWithout = SkyCatalog.Stars.Last(s => s.VMag >= 7.9 && s.RadialVelocityKms is null);
        Assert.Null(faintWithout.RadialVelocityKms);
        int withRv = SkyCatalog.Stars.Count(s => s.RadialVelocityKms is not null);
        _out.WriteLine($"{withRv} stars have a radial velocity");
        Assert.Equal(23_521, withRv); // 23,431 of the 41,095 rows (DECISIONS); the 110 rows added since bring 90 more
    }

    [Fact]
    public void Centre_of_mass_motions_of_alpha_Cen_Sirius_Procyon_and_61_Cyg()
    {
        foreach (int hip in new[] { 71683, 71681 }) // Kervella et al. 2016
            Assert.Equal((-3619.90, 693.80, 747.17, (double?)-22.39),
                (Hip(hip).PmRaMas, Hip(hip).PmDecMas, Hip(hip).ParallaxMas, Hip(hip).RadialVelocityKms));
        Assert.Equal((-544.25, -1202.31, (double?)-7.7), (Hip(32349).PmRaMas, Hip(32349).PmDecMas, Hip(32349).RadialVelocityKms));
        Assert.Equal((-710.29, -1022.90), (Hip(37279).PmRaMas, Hip(37279).PmDecMas));
        foreach (int hip in new[] { 104214, 104217 })
            Assert.Equal((4134.48, 3203.90, 286.00, (double?)-65.2),
                (Hip(hip).PmRaMas, Hip(hip).PmDecMas, Hip(hip).ParallaxMas, Hip(hip).RadialVelocityKms));
    }

    [Theory]
    [InlineData(36850, -172.93, -98.17, -191.45, -145.19, 4.2)]   // Castor
    [InlineData(61941, -568.48, 10.17, -614.76, 61.34, 5.7)]      // Porrima
    public void Castor_and_Porrima_move_with_their_centre_of_mass(int hip, double pmRa, double pmDec,
        double hipparcosPmRa, double hipparcosPmDec, double shiftArcmin)
    {
        var s = Hip(hip);
        Assert.Equal((pmRa, pmDec), (s.PmRaMas, s.PmDecMas));
        var (ra, dec) = s.PositionAt(-5000);
        var (ra0, dec0) = StarMotion.Propagate(s.RaDeg, s.DecDeg, hipparcosPmRa, hipparcosPmDec, s.ParallaxMas, s.RadialVelocityKms ?? 0, -5000);
        double shift = StarGeometry.SepArcsec(ra, dec, ra0, dec0) / 60;
        _out.WriteLine($"HIP {hip}: {shift:F2}' from the Hipparcos-motion place at 3000 BCE");
        Assert.Equal(shiftArcmin, shift, 0.05);
    }

    [Fact]
    public void Variable_star_column_of_Mira()
    {
        var mira = Hip(10826);
        Assert.Equal(2.0, mira.VMag);
        Assert.Equal(6.47, mira.HipparcosVMag);
        Assert.Equal("ο Cet", mira.VariableName);
        Assert.Equal("ο Cet: Mira type (GCVS M), V 2.0 to 10.1, period 332 days", mira.VariabilityText);
        Assert.Null(Hip(32349).HipparcosVMag);   // Sirius: not a variable
        Assert.Null(Hip(32349).VariabilityText);
    }

    [Fact]
    public void A_quoted_row_reads_its_variable_star_cell_through_the_general_splitter()
    {
        var chiCyg = Hip(97629); // spectral type "S7,1e:" is quoted in the file
        Assert.Equal("S7,1e:", chiCyg.SpectralType);
        Assert.Equal("χ Cyg", chiCyg.VariableName);
        Assert.Equal((3.3, (double?)7.91), (chiCyg.VMag, chiCyg.HipparcosVMag));
        Assert.Equal("χ Cyg", chiCyg.DisplayName);
        Assert.StartsWith("χ Cyg: Mira type (GCVS M), V 3.3 to 14.2, period 408 days", chiCyg.VariabilityText);
    }

    [Fact]
    public void R_Leo_has_its_variable_star_name_and_search_finds_it()
    {
        var rLeo = Hip(48036);
        Assert.Equal("R Leo", rLeo.DisplayName);
        Assert.Equal(4.4, rLeo.VMag);
        var svc = new AstronomyService();
        Assert.Equal(rLeo.Id, svc.Search("R Leo")[0].Id);
        Assert.Equal("hip:10826", svc.Search("Mira")[0].Id);
    }
}
