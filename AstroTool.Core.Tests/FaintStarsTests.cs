using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// AstroTool/wwwroot/data/tycho2.bin read the way sky.js reads it (<c>loadFaint</c>, <c>faintStar</c>; layout in
/// scripts/data/build_tycho.py): header line, zero byte, a 16-byte directory entry per tile (float32 RA, Dec of the
/// tile's corner; uint16 RA and Dec span in 0.01°, star count, spare), then six columns: uint16 x, y, TYC2·4 + TYC3 − 1,
/// magnitude code (V step in the low 9 bits, B−V step above), int8 proper motions as sign·c².
/// </summary>
internal sealed class Tycho2File
{
    public readonly int Tiles, Count;
    public readonly double VMin, PmK;
    private readonly float[] _ra0, _dec0;
    private readonly ushort[] _raSpan, _decSpan;
    private readonly int[] _start;
    private readonly ushort[] _x, _y, _id, _mc;
    private readonly sbyte[] _pa, _pd;
    public readonly long Length;

    private static readonly Lazy<Tycho2File> _file = new(() => new Tycho2File(File.ReadAllBytes(PathOf())));
    public static Tycho2File Instance => _file.Value;

    public static string PathOf()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "AstroTool", "wwwroot", "data", "tycho2.bin");
            if (File.Exists(p)) return p;
        }
        throw new FileNotFoundException("tycho2.bin not found above " + AppContext.BaseDirectory);
    }

    private Tycho2File(byte[] b)
    {
        Length = b.Length;
        int z = Array.IndexOf(b, (byte)0), d0 = z + 1;
        var m = Regex.Match(Encoding.ASCII.GetString(b, 0, z),
            @"^ASTROTOOL-TYCHO2 1 tiles=(\d+) stars=(\d+) vmin=([\d.]+) vstep=0\.01 bv0=-0\.50 bvstep=0\.02 pmk=([\d.]+)\n");
        if (!m.Success || (d0 & 3) != 0) throw new InvalidDataException("unexpected header");
        Tiles = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        Count = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        VMin = double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        PmK = double.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
        if (b.Length != d0 + 16 * Tiles + 10 * Count) throw new InvalidDataException("unexpected length");
        _ra0 = new float[Tiles]; _dec0 = new float[Tiles]; _raSpan = new ushort[Tiles]; _decSpan = new ushort[Tiles];
        _start = new int[Tiles + 1];
        for (int t = 0; t < Tiles; t++)
        {
            var e = b.AsSpan(d0 + 16 * t, 16);
            _ra0[t] = BinaryPrimitives.ReadSingleLittleEndian(e);
            _dec0[t] = BinaryPrimitives.ReadSingleLittleEndian(e[4..]);
            _raSpan[t] = BinaryPrimitives.ReadUInt16LittleEndian(e[8..]);
            _decSpan[t] = BinaryPrimitives.ReadUInt16LittleEndian(e[10..]);
            _start[t + 1] = _start[t] + BinaryPrimitives.ReadUInt16LittleEndian(e[12..]);
        }
        if (_start[Tiles] != Count) throw new InvalidDataException("tile counts do not add up");
        int c0 = d0 + 16 * Tiles, n = Count;
        ushort[] U16(int at) { var a = new ushort[n]; for (int k = 0; k < n; k++) a[k] = BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(at + 2 * k)); return a; }
        _x = U16(c0); _y = U16(c0 + 2 * n); _id = U16(c0 + 4 * n); _mc = U16(c0 + 6 * n);
        _pa = new sbyte[n]; _pd = new sbyte[n];
        for (int k = 0; k < n; k++) { _pa[k] = (sbyte)b[c0 + 8 * n + k]; _pd[k] = (sbyte)b[c0 + 9 * n + k]; }
    }

    public int TileStart(int t) => _start[t];

    /// <summary>Star k as sky.js hands it to .NET: TYC name and the record [RA, Dec, V, B−V (99 = none), pmRA*, pmDec].</summary>
    public (int Tyc1, int Tyc2, int Tyc3, double[] Record) Star(int k)
    {
        int t = Array.BinarySearch(_start, k);
        if (t < 0) t = ~t - 1;
        while (t + 1 < _start.Length && _start[t + 1] <= k) t++; // empty tiles share a start
        int mc = _mc[k], a = _pa[k], d = _pd[k];
        return (t + 1, _id[k] >> 2, (_id[k] & 3) + 1, new[]
        {
            (_ra0[t] + _x[k] * (double)_raSpan[t] / 6553500) % 360,
            _dec0[t] + _y[k] * (double)_decSpan[t] / 6553500,
            Math.Round(VMin * 100 + (mc & 511)) / 100,
            (mc >> 9) == 127 ? 99 : Math.Round(-50.0 + 2 * (mc >> 9)) / 100,
            (a < 0 ? -a * a : a * a) * PmK, (d < 0 ? -d * d : d * d) * PmK,
        });
    }

    public int Find(int tyc1, int tyc2, int tyc3)
    {
        int want = tyc2 * 4 + tyc3 - 1;
        for (int k = _start[tyc1 - 1]; k < _start[tyc1]; k++) if (_id[k] == want) return k;
        return -1;
    }
}

/// <summary>The faint-star file (Tycho-2 to V 10) and the records the sky view hands to .NET (<see cref="FaintStars"/>).</summary>
public class FaintStarsTests
{
    private readonly ITestOutputHelper _out;
    public FaintStarsTests(ITestOutputHelper o) => _out = o;

    [Fact]
    public void File_has_the_expected_size_and_counts()
    {
        var f = Tycho2File.Instance;
        // 314,330 stars at first, 314,300 once the bright stars were restored, 314,246 once 54 Miras moved to stars.csv.
        Assert.Equal(9_537, f.Tiles);
        Assert.Equal(314_246, f.Count);
        Assert.Equal(3_295_792, f.Length);
    }

    [Fact]
    public void No_faint_star_is_brighter_than_6_6_or_fainter_than_10_and_each_tile_runs_brightest_first()
    {
        var f = Tycho2File.Instance;
        double min = 99, max = 0;
        for (int t = 0; t < f.Tiles; t++)
            for (int k = f.TileStart(t), prev = -1; k < f.TileStart(t + 1); k++)
            {
                double v = f.Star(k).Record[2];
                min = Math.Min(min, v); max = Math.Max(max, v);
                int code = (int)Math.Round(v * 100);
                Assert.True(code >= prev, $"tile {t + 1} not brightest first at {k}");
                prev = code;
            }
        _out.WriteLine($"V {min:F2} to {max:F2}");
        Assert.True(min >= 6.6, $"brightest faint star V {min}");
        Assert.True(max <= 10.0, $"faintest V {max}");
    }

    [Fact]
    public void Nothing_is_drawn_twice_between_stars_csv_and_tycho2_bin()
    {
        var f = Tycho2File.Instance;
        var stars = SkyCatalog.Stars;
        var listedTyc = stars.Where(s => !s.HasHip).Select(s => s.TychoName!).ToHashSet();
        var grid = new StarGeometry.Grid(3);
        foreach (var s in stars) grid.Add(s.RaDeg, s.DecDeg);
        var twice = new List<string>();
        int nearFainter = 0;
        for (int k = 0; k < f.Count; k++)
        {
            var (t1, t2, t3, r) = f.Star(k);
            string name = $"TYC {t1}-{t2}-{t3}";
            if (listedTyc.Contains(name)) twice.Add(name + " (same TYC name)");
            foreach (var (i, sep) in grid.Near(r[0], r[1], 3))
            {
                // A component whose light the list's V already holds: a listed star as bright or brighter within 3".
                if (stars[i].VMag <= r[2]) twice.Add($"{name} V {r[2]} {sep:F1}\" from {stars[i].Id} V {stars[i].VMag}");
                else nearFainter++;
            }
        }
        _out.WriteLine($"{nearFainter} faint-file stars lie within 3\" of a fainter listed star");
        Assert.True(twice.Count == 0, string.Join("; ", twice.Take(20)));
        // A wide companion that shares a listed star's HIP number but is a star of its own stays in the file.
        int k1Cam = f.Find(3732, 1027, 1);
        Assert.True(k1Cam >= 0, "TYC 3732-1027-1 (1 Cam B) missing");
        Assert.Equal(6.81, f.Star(k1Cam).Record[2]);
        Assert.NotNull(SkyCatalog.Star("hip:21148"));
    }

    [Theory]
    [InlineData(1, 13, 1, 1.12558, 2.26739, 8.51, 1.54)]
    [InlineData(4745, 785, 1, 74.54917, -5.25168, 9.48, 0.12)]
    public void Spot_values_and_the_record_handed_to_dotnet(int t1, int t2, int t3, double ra, double dec, double v, double bv)
    {
        var f = Tycho2File.Instance;
        int k = f.Find(t1, t2, t3);
        Assert.True(k >= 0);
        var (_, _, _, r) = f.Star(k);
        Assert.InRange(StarGeometry.SepArcsec(r[0], r[1], ra, dec), 0, 0.2);
        Assert.Equal(v, r[2], 0.005);
        Assert.Equal(bv, r[3], 0.011);

        string id = FaintStars.IdOf(t1, t2, t3);
        var star = FaintStars.Remember(id, r)!;
        Assert.Same(star, FaintStars.Find(id));
        Assert.Equal($"TYC {t1}-{t2}-{t3}", star.Name);
        Assert.Equal((r[0], r[1], r[2], (double?)r[3], r[4], r[5]), (star.RaDeg, star.DecDeg, star.VMag, star.BV, star.PmRaMas, star.PmDecMas));
        Assert.Equal((star.RaDeg, star.DecDeg), star.PositionAt(0));
    }

    /// <summary>
    /// 1,000 random stars of the file against their own Tycho-2 rows (Fixtures/tycho2/sample-1000.tsv: VizieR I/259, the
    /// rows build_tycho.py read). Position within 0.2″ of the J2000 mean position RAmdeg/DEmdeg (stars with none, pflag X:
    /// the observed RA/Dec(ICRS); supplement-1 stars: their 1991.25 place carried to J2000 by their proper motion, the
    /// build's rule). V within 0.005 of VT − 0.090 (BT − VT) and B−V within 0.01 of 0.850 (BT − VT) (ReadMe note 7), except
    /// colours outside the file's −0.50 … 2.02, which sit on that edge; no BT (or a supplement Hp magnitude): V = VT, no
    /// colour. Proper motion within 6 % or 1 mas/yr where the quantisation allows that (see the comment below).
    /// </summary>
    [Fact]
    public void Unpacked_stars_match_their_Tycho_2_rows()
    {
        var f = Tycho2File.Instance;
        var lines = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "tycho2", "sample-1000.tsv"))
            .Where(l => !l.StartsWith('#')).ToList();
        var h = lines[0].Split('\t').Select((c, i) => (c, i)).ToDictionary(x => x.c, x => x.i);
        int n = 0, clamped = 0, noColour = 0;
        double worstPos = 0, worstV = 0, worstBv = 0;
        foreach (var line in lines.Skip(1))
        {
            var c = line.Split('\t');
            string S(string col) => c[h[col]];
            double? D(string col) => S(col) is { Length: > 0 } s ? double.Parse(s, CultureInfo.InvariantCulture) : null;
            int t1 = int.Parse(S("TYC1"), CultureInfo.InvariantCulture), t2 = int.Parse(S("TYC2"), CultureInfo.InvariantCulture),
                t3 = int.Parse(S("TYC3"), CultureInfo.InvariantCulture);
            string name = $"TYC {t1}-{t2}-{t3}";
            int k = f.Find(t1, t2, t3);
            Assert.True(k >= 0, name + " not in the file");
            var r = f.Star(k).Record;
            bool suppl = S("src") == "suppl", noMean = !suppl && (S("pflag") == "X" || D("RAmdeg") == null);

            double ra, dec, pmRa = D("pmRA") ?? 0, pmDec = D("pmDE") ?? 0;
            if (suppl)
            {
                const double years = 2000 - 1991.25;
                dec = D("DE(ICRS)")!.Value + pmDec * years / 3.6e6;
                ra = D("RA(ICRS)")!.Value + pmRa * years / 3.6e6 / Math.Cos(dec * Math.PI / 180);
            }
            else if (noMean) { ra = D("RA(ICRS)")!.Value; dec = D("DE(ICRS)")!.Value; pmRa = pmDec = 0; }
            else { ra = D("RAmdeg")!.Value; dec = D("DEmdeg")!.Value; }
            double sep = StarGeometry.SepArcsec(r[0], r[1], ra, dec);
            worstPos = Math.Max(worstPos, sep);
            Assert.True(sep <= 0.2, $"{name}: {sep:F3}\" from the catalogue");

            double vt = D("VTmag")!.Value;
            double? bt = D("BTmag");
            if (bt == null || suppl && S("mflag") == "H")
            {
                Assert.Equal(vt, r[2], 0.005 + 1e-9);
                Assert.Equal(99, r[3]);
                noColour++;
            }
            else
            {
                double v = vt - 0.090 * (bt.Value - vt), bv = 0.850 * (bt.Value - vt);
                worstV = Math.Max(worstV, Math.Abs(r[2] - v));
                Assert.True(Math.Abs(r[2] - v) <= 0.005 + 1e-9, $"{name}: V {r[2]} against {v:F4}");
                if (bv < -0.50 || bv > 2.02) { Assert.Equal(Math.Clamp(bv, -0.50, 2.02), r[3], 0.01 + 1e-9); clamped++; }
                else
                {
                    worstBv = Math.Max(worstBv, Math.Abs(r[3] - bv));
                    Assert.True(Math.Abs(r[3] - bv) <= 0.01 + 1e-9, $"{name}: B−V {r[3]} against {bv:F4}");
                }
            }

            // Proper motion is stored as sign · c² · 0.25 mas/yr (c = 0 … 127), so a value is off by at most half a step,
            // 0.25 (|c| + 0.25) mas/yr: under 1 mas/yr up to c = 3 and under 6 % from c = 17 (72 mas/yr) on. Between them
            // a step is wider than either figure of the check (up to 21 %, 1.06 to 4.06 mas/yr), so the half-step is
            // what is asserted there.
            foreach (var (got, want) in new[] { (r[4], pmRa), (r[5], pmDec) })
            {
                double code = Math.Sqrt(Math.Abs(want) / 0.25), halfStep = 0.25 * (Math.Round(code) + 0.25) + 1e-9;
                Assert.True(Math.Abs(got - want) <= Math.Max(Math.Max(0.06 * Math.Abs(want), 1), halfStep),
                    $"{name}: proper motion {got} against {want}");
            }
            n++;
        }
        _out.WriteLine($"{n} stars; worst position {worstPos:F3}\", V {worstV:F4}, B−V {worstBv:F4}; {clamped} colours clamped, {noColour} without colour");
        Assert.Equal(1000, n);
    }

    [Theory]
    [InlineData("tyc:1-13-1", 1, 13, 1)]
    [InlineData("TYC 1-13-1", 1, 13, 1)]
    [InlineData("tyc1-13-1", 1, 13, 1)]
    [InlineData("TYC 1 13 1", 1, 13, 1)]
    [InlineData("  TYC 9537-12121-4 ", 9537, 12121, 4)]
    public void Tycho_names_parse_as_typed(string text, int t1, int t2, int t3)
    {
        Assert.True(FaintStars.TryParse(text, out int a, out int b, out int c));
        Assert.Equal((t1, t2, t3), (a, b, c));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("HIP 1-13-1")]
    [InlineData("TYC 1-13")]
    [InlineData("TYC 1-13-1x")]
    [InlineData("TYC 9538-1-1")]   // regions end at 9537
    [InlineData("TYC 1-12122-1")]  // running numbers end at 12121
    [InlineData("TYC 1-13-5")]     // components 1 to 4
    [InlineData("TYC 0-13-1")]
    [InlineData("TYC 123456-1-1")]
    public void Malformed_Tycho_names_are_refused(string? text) => Assert.False(FaintStars.TryParse(text, out _, out _, out _));

    [Fact]
    public void Remember_refuses_malformed_records_and_keeps_good_ones()
    {
        double[] ok = { 359.99999, -45, 9.1, 99, 1.5, -2.5 };
        Assert.Null(FaintStars.Remember("tyc:2-3-1", new double[] { 1, 2, 3 }));               // too short
        Assert.Null(FaintStars.Remember("tyc:2-3-1", new[] { double.NaN, 0, 9, 0.5, 0, 0 }));  // not finite
        Assert.Null(FaintStars.Remember("tyc:2-3-1", new double[] { 400, 0, 9, 0.5, 0, 0 }));  // RA out of range
        Assert.Null(FaintStars.Remember("tyc:2-3-1", new double[] { 10, 91, 9, 0.5, 0, 0 }));  // Dec out of range
        Assert.Null(FaintStars.Remember("TYC 2-3-1", ok));                                      // not an id
        Assert.Null(FaintStars.Remember("tyc:02-3-1", ok));                                     // not the canonical id
        Assert.Null(FaintStars.Find("tyc:2-3-1"));
        var s = FaintStars.Remember("tyc:2-3-1", ok)!;
        Assert.Null(s.BV);                    // 99 = no colour
        Assert.Equal("TYC 2-3-1", s.Name);
        Assert.Same(s, FaintStars.Find("tyc:2-3-1"));
        Assert.True(FaintStars.IsId("tyc:2-3-1"));
        Assert.False(FaintStars.IsId("hip:1"));
    }
}
