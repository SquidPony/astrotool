using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// The Babylonian Saros scheme (<see cref="SarosScheme"/>) against Brack-Bernsen &amp; Steele 2005 table 1 (fixture) and
/// Steele 2000 (AHES 54) table 3 and text. DECISIONS.md, "Babylonian Saros scheme; compare a text's values (Opus round 11)".
/// </summary>
public class SarosSchemeTests
{
    private readonly ITestOutputHelper _out;
    public SarosSchemeTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Babylon = BabylonianCalendar.Babylon;
    private static readonly string[] Mon = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
    private static SarosSchemePhase Phase(string key) => SarosScheme.Phases.First(p => p.Key == key);

    /// <summary>UT of local noon at Babylon on a Julian date.</summary>
    private static double Noon(int y, int m, int d) =>
        AstroCalendar.UtDays(new CalendarDate(y, m, d, 12, 0, 0, CalendarKind.Julian)) - Babylon.LongitudeDeg / 360;
    /// <summary>Lunation of the full moon on a Julian date (the new moon before it).</summary>
    private static long KLunar(int y, int m, int d) => BabylonianCalendar.LunationOf(Noon(y, m, d) - 14.765);
    private static long KLunar(string date)
    {
        var f = date.Split(' ');
        return KLunar(int.Parse(f[0]), Array.IndexOf(Mon, f[1]) + 1, int.Parse(f[2]));
    }

    [Fact]
    public void Offsets_and_group_starts()
    {
        var o = SarosScheme.Offsets;
        Assert.Equal(38, o.Count);
        Assert.Equal(new[] { 0, 6, 12, 18, 24, 30, 36, 42 }, o.Take(8));
        Assert.Equal(47, o[8]);
        Assert.Equal(83, o[15 - 1]);
        Assert.Equal(88, o[16 - 1]);
        Assert.Equal(130, o[23 - 1]);
        Assert.Equal(135, o[24 - 1]);
        Assert.Equal(171, o[30 - 1]);
        Assert.Equal(176, o[31 - 1]);
        Assert.Equal(218, o[37]);
        Assert.Equal(223, o[37] + 5);
        Assert.Equal(new[] { 1, 9, 16, 24, 31 }, SarosScheme.GroupStarts);
        for (int r = 2; r <= 38; r++)
            Assert.Equal(SarosScheme.GroupStarts.Contains(r) ? 5 : 6, o[r - 1] - o[r - 2]);
    }

    [Fact]
    public void Early_phase_reproduces_Brack_Bernsen_and_Steele_table_1()
    {
        // 912 cells: 910 in the printed column and row (2 year slips in the table), 901 with our full moon on the
        // printed Babylon local date (5 within 7 min of midnight, 4 slips of the table, 2 the year slips).
        var early = Phase("early");
        int n = 0, cellOk = 0, dateOk = 0;
        foreach (var line in File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "babylonian", "bbs2005-table1.txt")))
        {
            if (line.StartsWith('#') || line.Trim().Length == 0) continue;
            var f = line.Split(' ');
            int col = int.Parse(f[0]), row = int.Parse(f[1]), y = int.Parse(f[2]), m = Array.IndexOf(Mon, f[3]) + 1, d = int.Parse(f[4]);
            n++;
            var (c, r) = SarosScheme.Locate(early, KLunar(y, m, d));
            if (c == col && r == row) cellOk++;
            else _out.WriteLine($"col {col} row {row} {y} {f[3]} {d}: located col {c} row {r}");
            long kc = SarosScheme.RowOneLunation(early, col) + SarosScheme.Offsets[row - 1];
            var syz = SarosScheme.Syzygy(kc, false)!.Value;
            var od = AstroCalendar.FromUtDays(syz.Ut + Babylon.LongitudeDeg / 360, CalendarKind.Julian);
            if ((od.Year, od.Month, od.Day) == (y, m, d)) dateOk++;
        }
        _out.WriteLine($"{n} cells: same cell {cellOk}, same date {dateOk}");
        Assert.Equal(912, n);
        Assert.Equal(910, cellOk);
        Assert.Equal(901, dateOk);
    }

    // Steele 2000: "between −746 and −340 the scheme correctly predicts every eclipse that was visible". Ours over −746 …
    // −255 (harness, one run): 1,037 possibilities, 10 umbral eclipses on none of them, 4 seen at Babylon (−339 Sep 29,
    // −321 Oct 11, −285 Nov 2, −281 Feb 25). In four spans here (the whole run is 30 s in Debug); a * marks one seen.
    [Theory]
    [InlineData(-746, -624, "−743 May 31")]
    [InlineData(-623, -502, "")]
    [InlineData(-501, -379, "")]
    [InlineData(-378, -255, "−357 Sep 19,−339 Sep 29*,−321 Oct 11*,−303 Oct 21,−285 Nov 2*,−281 Feb 25*,−267 Nov 12,−263 Mar 7,−256 Oct 12")]
    public void Early_phase_misses_ten_umbral_eclipses_four_of_them_seen(int from, int to, string missed)
    {
        var rows = SarosScheme.Run(Phase("early"), Babylon, new BabylonianCalendar(), from, to);
        var s = SarosScheme.Summarise(rows, false);
        var ours = rows.Where(r => !r.InScheme && r.RealEclipse).Select(r => SarosScheme.JulianDateText(r.Syzygy) + (r.SeenHere ? "*" : "")).ToList();
        _out.WriteLine($"{from}…{to}: {s.Possibilities} possibilities, {s.WithEclipse} with an eclipse, {s.SeenHere} seen; missed {s.Missed} ({s.MissedSeen} seen): {string.Join(",", ours)}");
        Assert.Equal(missed.Length == 0 ? Array.Empty<string>() : missed.Split(','), ours);
        Assert.Equal(ours.Count, s.Missed);
        Assert.Equal(ours.Count(x => x.EndsWith('*')), s.MissedSeen);
    }

    [Fact]
    public void Saros_Canon_phase_gives_Steele_table_3()
    {
        // Steele 2000 table 3, Saros Canon column (−422 to −404). Its first date, "−422 Jul 20", cannot be (7 months before
        // −421 Feb 13, which it marks "5 months"): ours is −422 Sep 17.
        string[] canon =
        {
            "-421 Feb 13", "-421 Aug 8", "-420 Feb 2", "-420 Jul 28", "-419 Jan 21", "-419 Jul 17", "-418 Jan 10", "-418 Jun 8",
            "-418 Dec 1", "-417 May 28", "-417 Nov 21", "-416 May 16", "-416 Nov 9", "-415 May 5", "-415 Oct 30", "-414 Mar 26",
            "-414 Sep 19", "-413 Mar 16", "-413 Sep 8", "-412 Mar 4", "-412 Aug 28", "-411 Feb 22", "-411 Aug 17", "-410 Jan 12",
            "-410 Jul 8", "-409 Jan 1", "-409 Jun 28", "-409 Dec 22", "-408 Jun 16", "-408 Dec 10", "-407 May 7", "-407 Oct 31",
            "-406 Apr 26", "-406 Oct 21", "-405 Apr 15", "-405 Oct 10", "-404 Apr 4",
        };
        string[] fiveMonths = { "-421 Feb 13", "-418 Jun 8", "-414 Mar 26", "-410 Jan 12", "-407 May 7" };
        var ph = Phase("canon");
        long first = KLunar(canon[0]);
        var listed = new List<long>();
        for (long k = first - 8; k <= KLunar(canon[^1]); k++)
            if (SarosScheme.Locate(ph, k).Row != null) listed.Add(k);
        // The possibility before −421 Feb 13 (5 months earlier): −422 Sep 17.
        Assert.Equal("−422 Sep 17", SarosScheme.JulianDateText(SarosScheme.Syzygy(first - 5, false)!.Value));
        Assert.Equal(first - 5, listed[0]);
        // Same lunations as the table; same printed date for all but −412 Aug 28, whose full moon falls 2 min before
        // Babylon midnight in ours (−412 Aug 27 23:58 LMT; one of the five midnight cases of the table-1 check).
        Assert.Equal(canon.Select(KLunar), listed.Skip(1));
        var ours = listed.Skip(1).Select(k => SarosScheme.JulianDateText(SarosScheme.Syzygy(k, false)!.Value).Replace("−", "-")).ToList();
        var differ = canon.Zip(ours).Where(p => p.First != p.Second).ToList();
        Assert.Equal(new[] { ("-412 Aug 28", "-412 Aug 27") }, differ);
        var mid = SarosScheme.Syzygy(KLunar("-412 Aug 28"), false)!.Value;
        double local = mid.Ut + Babylon.LongitudeDeg / 360 + 0.5; // days from local midnight
        Assert.InRange((local - Math.Round(local)) * 1440, -10, 10);
        foreach (var d in fiveMonths)
        {
            var (_, row) = SarosScheme.Locate(ph, KLunar(d));
            Assert.Contains(row!.Value, SarosScheme.GroupStarts);
        }
        // Early-scheme possibilities that the Canon does not list.
        Assert.Null(SarosScheme.Locate(ph, KLunar(-422, 8, 19)).Row);
        Assert.Null(SarosScheme.Locate(ph, KLunar(-408, 11, 11)).Row);
        Assert.NotNull(SarosScheme.Locate(Phase("early"), KLunar(-422, 8, 19)).Row);
        Assert.NotNull(SarosScheme.Locate(Phase("early"), KLunar(-408, 11, 11)).Row);
    }

    [Fact]
    public void Inferred_c250_phase()
    {
        var ph = Phase("revised250");
        var (_, a) = SarosScheme.Locate(ph, KLunar(-248, 4, 19));
        var (_, b) = SarosScheme.Locate(ph, KLunar(-245, 9, 11));
        Assert.Equal(31, a);
        Assert.Contains(31, SarosScheme.GroupStarts);
        Assert.Equal(38, b);
        Assert.Null(SarosScheme.Locate(Phase("early"), KLunar(-245, 9, 11)).Row);
        var rows = SarosScheme.Run(ph, Babylon, new BabylonianCalendar(), -278, -195);
        var s = SarosScheme.Summarise(rows, false);
        _out.WriteLine($"−278 … −195: missed {s.Missed}, seen {s.MissedSeen}");
        Assert.Equal(0, s.MissedSeen);
    }

    [Theory]
    [InlineData("early", -748, 3, 13)]
    [InlineData("canon", -416, 5, 1)]
    [InlineData("revised250", -264, 3, 3)]
    public void SolarFrom_puts_row_1_at_the_new_moon_before_lunar_row_35_of_the_cycle_before(string key, int y, int m, int d)
    {
        var lunar = Phase(key);
        var solar = SarosScheme.SolarFrom(lunar);
        Assert.True(solar.Solar);
        Assert.Equal(1, solar.Row);
        Assert.Equal((y, m, d), (solar.Year, solar.Month, solar.Day));
        // The new moon of solar row 1 begins the lunation whose full moon is lunar row 35 of the cycle before.
        long kSolar = SarosScheme.AnchorLunation(solar);
        long kLunar35 = SarosScheme.RowOneLunation(lunar, lunar.Column ?? 0) + SarosScheme.Offsets[34] - SarosScheme.Months;
        Assert.Equal(kLunar35, kSolar);
        Assert.Equal(lunar.Column, solar.Column);
        // Its Julian date is the Babylon local date of that true new moon, and AnchorLunation round-trips it.
        var nm = SarosScheme.Syzygy(kSolar, true)!.Value;
        var od = AstroCalendar.FromUtDays(nm.Ut + Babylon.LongitudeDeg / 360, CalendarKind.Julian);
        Assert.Equal((y, m, d), (od.Year, od.Month, od.Day));
        // Solar cycles carry the lunar cycle numbers: solar cycle c opens before lunar cycle c.
        var (cs, rs) = SarosScheme.Locate(solar, kSolar + SarosScheme.Months);
        var (cl, _) = SarosScheme.Locate(lunar, kLunar35 + SarosScheme.Months + (SarosScheme.Months - SarosScheme.Offsets[34]));
        Assert.Equal(1, rs);
        Assert.Equal(cl, cs);
    }
}
