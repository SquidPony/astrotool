using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// The Venus cycle (<see cref="VenusCycle"/>): synodic cycles in the Dresden-table order, intervals, the 8-year return and
/// the horizon extremes. Sources and the harness values: DECISIONS.md "2026-12-21 Venus cycle card (W39)".
/// </summary>
public class VenusCycleTests
{
    private readonly ITestOutputHelper _out;
    public VenusCycleTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Copan = new(14.84, -89.14, 600);
    private static readonly GeoLocation Athens = new(37.97, 23.72, 100);
    private static readonly PlanetPhenomenaOptions Arcus = new() { Rule = PlanetVisibilityRule.ArcusVisionis };

    private static VenusCycleResult Run(GeoLocation where, int year, int cycles, bool dt = false) =>
        VenusCycle.Compute(new VenusCycleRequest(where, year, CalendarKind.Auto, cycles, Arcus, null, dt));

    private void Dump(VenusCycleResult r)
    {
        foreach (var c in r.Cycles)
        {
            string D(VenusStation? s) => s == null ? "—" : $"{DayCount.Date(s.LocalJdn).Year}-{DayCount.Date(s.LocalJdn).Month:00}-{DayCount.Date(s.LocalJdn).Day:00} {MayaCalendar.FromJdn(s.LocalJdn).Tzolkin}";
            _out.WriteLine($"{c.Index}: Γ {D(c.MorningFirst)} ({c.MorningDays}) Σ {D(c.MorningLast)} ({c.SuperiorGapDays}) Ξ {D(c.EveningFirst)} ({c.EveningDays}) Ω {D(c.EveningLast)} ({c.InferiorGapDays}) syn {c.SynodicDays}"
                + $" | eve N {c.Evening.North?.AzimuthDeg:F2} S {c.Evening.South?.AzimuthDeg:F2} morn N {c.Morning.North?.AzimuthDeg:F2} S {c.Morning.South?.AzimuthDeg:F2}");
        }
        _out.WriteLine($"means: {r.MeanMorningDays:F1} / {r.MeanSuperiorGapDays:F1} / {r.MeanEveningDays:F1} / {r.MeanInferiorGapDays:F1}; synodic {r.MeanSynodicDays:F2}, conj {r.MeanConjunctionSynodicDays:F2}");
    }

    [Fact]
    public void Copan_750_is_gapless_and_has_the_textbook_shape()
    {
        var r = Run(Copan, 750, 10);
        Dump(r);
        Assert.Null(r.Note);
        Assert.Equal(10, r.Cycles.Count);
        Assert.Equal(0, r.MissingStations);
        foreach (var c in r.Cycles)
        {
            Assert.True(c.Complete, $"cycle {c.Index}");
            Assert.True(c.MorningFirst!.Event.Time < c.MorningLast!.Event.Time && c.MorningLast.Event.Time < c.EveningFirst!.Event.Time
                && c.EveningFirst.Event.Time < c.EveningLast!.Event.Time && c.EveningLast.Event.Time < c.NextMorningFirst!.Event.Time);
            Assert.True(c.InferiorGapDays >= 0 && c.SuperiorGapDays > 0);
            Assert.NotNull(c.Evening.North); Assert.NotNull(c.Evening.South); Assert.NotNull(c.Morning.North); Assert.NotNull(c.Morning.South);
        }
        // Gapless: each cycle's closing rising is the next cycle's opening one.
        for (int i = 0; i + 1 < r.Cycles.Count; i++) Assert.Same(r.Cycles[i].NextMorningFirst!.Event, r.Cycles[i + 1].MorningFirst!.Event);
        // The first rising is on or after 1 Jan 750 (Julian) and within one synodic period of it.
        double first = r.Cycles[0].MorningFirst!.Event.Time.Ut - VenusCycle.YearStart(750, CalendarKind.Auto, Copan).Ut;
        Assert.InRange(first, 0, 590);

        // Textbook means 263 / 50 / 263 / 8 days; Ptolemy's 5° arcus visionis makes the gaps shorter than the textbook's, so broad ranges.
        Assert.InRange(r.MeanMorningDays!.Value, 240, 290);
        Assert.InRange(r.MeanSuperiorGapDays!.Value, 25, 80);
        Assert.InRange(r.MeanEveningDays!.Value, 240, 290);
        Assert.InRange(r.MeanInferiorGapDays!.Value, 0, 20);
        Assert.InRange(r.MeanSynodicDays!.Value, 581.5, 586.5);
        Assert.InRange(r.MeanConjunctionSynodicDays!.Value, 583.0, 584.8);
    }

    [Fact]
    public void Eight_year_return_is_within_a_couple_of_days_of_2920()
    {
        var r = Run(Athens, -500, 10);
        Dump(r);
        Assert.Equal(0, r.MissingStations);
        // Over 8 cycles the synodic periods average about 583.9 days (inferior conjunctions, instants).
        double mean8 = (r.Cycles[8].InferiorConjunction.Ut - r.Cycles[0].InferiorConjunction.Ut) / 8;
        _out.WriteLine($"mean of 8 synodic periods (conjunctions) {mean8:F3}");
        Assert.InRange(mean8, 583.4, 584.4);
        // Five synodic periods: 2919.6 days; each station within a couple of days of it (visibility days scatter a day or so more).
        foreach (var ret in VenusCycle.Returns(r))
        {
            _out.WriteLine($"{ret.Kind} ×{ret.Periods}: {ret.Days} d, vague-year drift {ret.VagueYearDrift}, calendar {ret.CalendarYearDays} → {ret.CalendarDrift}");
            Assert.InRange(ret.Days, 2920 * ret.Periods - 4, 2920 * ret.Periods + 3);
        }
        var range = VenusCycle.EightYearRange(r);
        Assert.NotNull(range);
        _out.WriteLine($"8-year range {range!.Value.Min}–{range.Value.Max} over {range.Value.Count}");
        Assert.InRange(range.Value.Min, 2916, 2923);
        Assert.InRange(range.Value.Max, 2916, 2923);
        for (int i = 0; i + 5 < r.Cycles.Count; i++)
            Assert.InRange(r.Cycles[i + 5].InferiorConjunction.Ut - r.Cycles[i].InferiorConjunction.Ut, 2918.5, 2920.7);
    }

    [Fact]
    public void Northernmost_evening_setting_repeats_after_eight_years()
    {
        var r = Run(Copan, 750, 15);
        Dump(r);
        // The northernmost evening setting of each 8-year block falls in the same place of the 5-cycle pattern,
        // about 2920 days and well under a degree apart.
        var blocks = Enumerable.Range(0, 3).Select(b => r.Cycles.Skip(5 * b).Take(5).ToList()).ToList();
        var ext = blocks.Select(b => VenusCycle.SpanExtremes(b).EveningNorth!).ToList();
        var idx = blocks.Select((b, i) => b.FindIndex(c => ReferenceEquals(c.Evening.North, ext[i]))).ToList();
        for (int i = 0; i < 3; i++) _out.WriteLine($"block {i}: cycle {5 * i + idx[i] + 1}, az {ext[i].AzimuthDeg:F2}, dec {ext[i].DecDeg:F2}, {DayCount.Date(ext[i].LocalJdn)}");
        Assert.Equal(idx[0], idx[1]);
        Assert.Equal(idx[1], idx[2]);
        for (int i = 0; i + 1 < 3; i++)
        {
            Assert.InRange(ext[i + 1].LocalJdn - ext[i].LocalJdn, 2910, 2930);
            Assert.InRange(Math.Abs(ext[i + 1].AzimuthDeg - ext[i].AzimuthDeg), 0, 1.0);
        }
        // At 15° N an extreme evening Venus sets well north of the solstice Sun (about 23.5° / cos 15° ≈ 24.4° north of west).
        Assert.InRange(ext[0].AmplitudeDeg, 24, 32);
        Assert.InRange(ext[0].DecDeg, 23, 28);
        // Southern evening and the morning extremes mirror it roughly.
        var all = VenusCycle.SpanExtremes(r.Cycles);
        Assert.True(all.EveningSouth!.AmplitudeDeg < -20 && all.MorningNorth!.AmplitudeDeg > 20 && all.MorningSouth!.AmplitudeDeg < -20);
    }

    [Fact]
    public void Delta_t_shifts_and_csv()
    {
        var r = Run(Copan, 750, 5, dt: true);
        Assert.True(r.DeltaTSigmaSeconds > 0);
        int withShift = r.Cycles.SelectMany(c => c.Stations).Count(s => s!.ShiftMinus != null && s.ShiftPlus != null);
        Assert.True(withShift >= 18, $"{withShift} of 20 stations matched under ΔT ± σ");
        foreach (var s in r.Cycles.SelectMany(c => c.Stations)) Assert.InRange(Math.Abs(s!.ShiftMinus ?? 0) + Math.Abs(s.ShiftPlus ?? 0), 0, 4);
        string csv = VenusCycle.ToCsv(r, "Copán", MayaCalendar.Gmt);
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var header = lines.First(l => !l.StartsWith('#'));
        Assert.Equal(string.Join(",", VenusCycle.Columns), header);
        var rows = lines.Where(l => !l.StartsWith('#')).Skip(1).ToList();
        Assert.Equal(5 * 8, rows.Count);
        Assert.All(rows, row => Assert.Equal(VenusCycle.Columns.Count, row.Split(',').Length));
        Assert.Contains("9.", rows[0]); // a Long Count of the 8th century CE (bak'tun 9)
        _out.WriteLine(csv);
    }
}
