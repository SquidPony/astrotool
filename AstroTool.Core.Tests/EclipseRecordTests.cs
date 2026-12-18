using AstroTool.Core.Sky;
using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// ΔT from what a record says (<see cref="HistoricalEclipses.Constrain"/>, <see cref="HistoricalEclipses.Intersect"/>),
/// the units records use (<see cref="ChineseTime"/>, the dip of the horizon) and the typed-place clocks
/// (<see cref="LocalTimeZones"/>). Expected values: DECISIONS.md 2026-12-10 "Eclipse tool: the typed place in the sky
/// view, ΔT from what a record says" (round 6), "ΔT lunar-ephemeris term refitted" (S12/S13 comparison), "Eclipse record
/// statements" (round 8, SMH 2016 tables S4, S12, S13) and "Source check 2". Babylon is SMH's 32.55° N 44.42° E.
/// A ΔT limit is absolute, so these numbers do not move with the lunar term.
/// </summary>
public class EclipseRecordTests(ITestOutputHelper output)
{
    private static readonly GeoLocation Babylon = new(32.55, 44.42);
    private static readonly double Walls = -HistoricalEclipses.HorizonDipDeg(12.5);   // eye 12.5 m on the walls of Babylon

    private static T Near<T>(GeoLocation site, int year, int month, int day) where T : HistoricalEclipse
    {
        var t = SkyTime.FromCalendar(new CalendarDate(year, month, day, 12));
        bool solar = typeof(T) == typeof(HistoricalSolarEclipse);
        using (DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk))
            return Assert.IsType<T>(Assert.Single(HistoricalEclipses.Find(site, t.AddDays(-2), t.AddDays(2), solar, !solar)));
    }

    private static List<DeltaTRange> Constrain(HistoricalEclipse e, EclipseRecord r, Action<double>? progress = null, CancellationToken cancel = default)
    {
        using (DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk))
            return HistoricalEclipses.Constrain(e, r, progress, cancel);
    }

    private string Text(List<DeltaTRange> rs) =>
        string.Join("; ", rs.Select(x => $"{x.FromSeconds:F1}{(x.OpenLow ? "(open)" : "")}–{x.ToSeconds:F1}{(x.OpenHigh ? "(open)" : "")}"));

    private static Observer Obs(GeoLocation g) => new(g.LatitudeDeg, g.LongitudeDeg, g.HeightM);

    // ---------------------------------------------------------------------------------------------------------------
    // 15 April 136 BCE at Babylon (round 6).
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Total_not_central_and_magnitude_for_136_BCE()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        var total = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Total, Babylon)));
        Assert.Equal(11256, total.FromSeconds, 2.0);
        Assert.Equal(12179, total.ToSeconds, 2.0);
        var w = Assert.Single(e.CentralWindows);
        Assert.Equal(w.FromSeconds, total.FromSeconds, 0.01);
        Assert.Equal(w.ToSeconds, total.ToSeconds, 0.01);

        var notCentral = Constrain(e, new EclipseRecord(RecordKind.NotCentral, Babylon));
        output.WriteLine("not central: " + Text(notCentral));
        Assert.Equal(2, notCentral.Count);
        Assert.True(notCentral[0].OpenLow && !notCentral[0].OpenHigh);
        Assert.Equal(11256, notCentral[0].ToSeconds, 2.0);
        Assert.True(notCentral[1].OpenHigh && !notCentral[1].OpenLow);
        Assert.Equal(12179, notCentral[1].FromSeconds, 2.0);

        var mag = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.MagnitudeAtLeast, Babylon, 0.9)));
        Assert.Equal(9639, mag.FromSeconds, 5.0);
        Assert.Equal(14242, mag.ToSeconds, 5.0);
    }

    [Theory]
    [InlineData(RecordContact.Begin, TimeReference.AfterSunrise, 1.6, 1.0 / 60, 12562, 12675)]
    [InlineData(RecordContact.Begin, TimeReference.AfterSunrise, 1.6, 0.25, 11784, 13473)]
    [InlineData(RecordContact.End, TimeReference.AfterSunrise, 59 * 4 / 60.0, 1.0 / 60, 12191, 12284)]   // last contact at 59 UŠ
    [InlineData(RecordContact.Maximum, TimeReference.Sundial, 8.43, 0.1, 11679, 12285)]
    [InlineData(RecordContact.Begin, TimeReference.SeasonalDay, 1.2, 0.05, 13507, 13880)]
    public void Timed_statements_for_136_BCE(RecordContact contact, TimeReference reference, double value, double tolerance, double from, double to)
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        var r = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, value, tolerance, contact, reference)));
        output.WriteLine($"{contact} {reference} {value} ± {tolerance}: {r.FromSeconds:F1}–{r.ToSeconds:F1}");
        Assert.Equal(from, r.FromSeconds, 5.0);
        Assert.Equal(to, r.ToSeconds, 5.0);
    }

    /// <summary>
    /// A range is about as wide as the allowance (2 × allowance × 3,600 s) when the contact keeps pace with the clock:
    /// within 8 % for first contact after sunrise. The time of maximum does not: at Babylon it runs 1.19 s of sundial
    /// time per second of ΔT (the five variants: 08:29.5 to 08:21.3 for −2σ…+2σ), so ± 0.1 h gives 720 / 1.19 ≈ 605 s.
    /// </summary>
    [Fact]
    public void Range_width_follows_the_allowance()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        foreach (double tol in new[] { 1.0 / 60, 0.25 })
        {
            var r = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, 1.6, tol, RecordContact.Begin, TimeReference.AfterSunrise)));
            Assert.Equal(2 * tol * 3600, r.ToSeconds - r.FromSeconds, 0.08 * 2 * tol * 3600);
        }
        double rate = -(e.Variants[4].Max!.ApparentSolarHours - e.Variants[0].Max!.ApparentSolarHours) * 3600
            / (e.Variants[4].ShiftSeconds - e.Variants[0].ShiftSeconds);
        output.WriteLine($"sundial time of maximum: {rate:F3} s per s of ΔT");
        Assert.InRange(rate, 1.15, 1.25);
        var m = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, 8.43, 0.1, RecordContact.Maximum, TimeReference.Sundial)));
        Assert.Equal(720 / rate, m.ToSeconds - m.FromSeconds, 0.02 * 720 / rate);
    }

    [Fact]
    public void Sun_altitude_and_magnitude_at_sunrise_for_136_BCE()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        var rising = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, 15, 1, RecordContact.Begin, TimeReference.SunAltitude) { Side = 1 }));
        Assert.Equal(13532, rising.FromSeconds, 5.0);
        Assert.Equal(14086, rising.ToSeconds, 5.0);
        Assert.Empty(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, 15, 1, RecordContact.Begin, TimeReference.SunAltitude) { Side = -1 }));

        // Magnitude at sunrise: nothing near the nominal ΔT (12,001 s), where the Sun is already up at first contact.
        // The ± 2 h search does reach ΔT from 18,417 s, where the eclipse comes before sunrise and the Sun rises
        // eclipsed; any magnitude-at-sunrise range lies there.
        var rose = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.RoseEclipsed, Babylon)));
        Assert.Equal(18417, rose.FromSeconds, 5.0);
        Assert.True(rose.OpenHigh);
        var atRise = Constrain(e, new EclipseRecord(RecordKind.MagnitudeAtRise, Babylon, 0.5, 0.5));
        Assert.All(atRise, r => Assert.True(r.FromSeconds >= rose.FromSeconds - 1 && r.FromSeconds - e.DeltaTSeconds > 50 * e.SigmaSeconds));
        Assert.Empty(Constrain(e, new EclipseRecord(RecordKind.MagnitudeAtSet, Babylon, 0.5, 0.5)));
    }

    /// <summary>
    /// A timed statement against the engine itself: with ΔT set inside the returned range by
    /// <see cref="DeltaT.ShiftOnThisThread"/>, the engine's first contact and sunrise at the true site are 1.6 h ± 0.25 h
    /// apart; 100 s outside the range they are not.
    /// </summary>
    [Fact]
    public void A_timed_range_agrees_with_the_engine_under_a_real_DeltaT_shift()
    {
        var e = Near<HistoricalSolarEclipse>(Babylon, -135, 4, 15);
        var r = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, 1.6, 0.25, RecordContact.Begin, TimeReference.AfterSunrise)));
        double Hours(double deltaT)
        {
            using var model = DeltaT.Use(DeltaTModel.StephensonMorrisonHohenkerk);
            using var shift = DeltaT.ShiftOnThisThread(deltaT - e.DeltaTSeconds);
            var local = AE.SearchLocalSolarEclipse(new AstroTime(e.Greatest.Ut - 2), Obs(Babylon));
            var sunrise = AE.SearchRiseSet(Body.Sun, Obs(Babylon), Direction.Rise, local.partial_begin.time.AddDays(-0.75), 0.75)!;
            return (local.partial_begin.time.ut - sunrise.ut) * 24;
        }
        foreach (double dt in new[] { r.FromSeconds + 100, (r.FromSeconds + r.ToSeconds) / 2, r.ToSeconds - 100 })
            Assert.InRange(Hours(dt), 1.6 - 0.25, 1.6 + 0.25);
        Assert.True(Math.Abs(Hours(r.FromSeconds - 100) - 1.6) > 0.25);
        Assert.True(Math.Abs(Hours(r.ToSeconds + 100) - 1.6) > 0.25);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Intersect.
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Two_sites_of_1133_intersect()
    {
        var rb = new GeoLocation(48.34, 13.37);
        var au = new GeoLocation(48.37, 10.90);
        var e = Near<HistoricalSolarEclipse>(rb, 1133, 8, 2);
        var both = Assert.Single(HistoricalEclipses.Intersect(new[]
        {
            Constrain(e, new EclipseRecord(RecordKind.Total, rb)), Constrain(e, new EclipseRecord(RecordKind.Total, au)),
        }));
        Assert.Equal(535, both.FromSeconds, 2.0);
        Assert.Equal(1157, both.ToSeconds, 2.0);
    }

    [Fact]
    public void Intersect_keeps_open_ends_only_where_they_survive()
    {
        var empty = new List<DeltaTRange>();
        var a = new List<DeltaTRange> { new(0, 100, true, false) };
        var b = new List<DeltaTRange> { new(50, 200, false, true) };
        Assert.Empty(HistoricalEclipses.Intersect(new[] { a, empty }));
        Assert.Empty(HistoricalEclipses.Intersect(new[] { empty, b }));
        Assert.Empty(HistoricalEclipses.Intersect(Array.Empty<IReadOnlyList<DeltaTRange>>()));
        Assert.Equal(new DeltaTRange(50, 100, false, false), Assert.Single(HistoricalEclipses.Intersect(new[] { a, b })));
        // a's open low end survives; b's closed high end ends it.
        var c = new List<DeltaTRange> { new(-50, 60, false, false) };
        Assert.Equal(new DeltaTRange(0, 60, true, false), Assert.Single(HistoricalEclipses.Intersect(new[] { a, c })));
        // Both start at the same value: open there only if both are; d's open high end is the one that survives.
        var d = new List<DeltaTRange> { new(0, 80, false, true) };
        Assert.Equal(new DeltaTRange(0, 80, false, true), Assert.Single(HistoricalEclipses.Intersect(new[] { a, d })));
        var f = new List<DeltaTRange> { new(0, 300, true, true) };
        var both = new List<DeltaTRange> { new(0, 200, true, true) };
        Assert.Equal(new DeltaTRange(0, 200, true, true), Assert.Single(HistoricalEclipses.Intersect(new[] { f, both })));
        // Disjoint pieces stay separate and in order.
        var g = new List<DeltaTRange> { new(150, 180, false, false), new(10, 20, false, false) };
        var h = HistoricalEclipses.Intersect(new[] { g, new List<DeltaTRange> { new(0, 1000, true, true) } });
        Assert.Equal(new[] { 10.0, 150.0 }, h.Select(x => x.FromSeconds));
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Rising and setting eclipsed (SMH 2016 tables S12, S13; flat horizon and upper limb = the round-6 numbers).
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void The_Sun_rose_or_set_eclipsed()
    {
        var set321 = Near<HistoricalSolarEclipse>(Babylon, -321, 9, 26);
        var s = Assert.Single(Constrain(set321, new EclipseRecord(RecordKind.SetEclipsed, Babylon)));
        Assert.Equal(13401, s.FromSeconds, 5.0);
        Assert.Equal(18010, s.ToSeconds, 5.0);
        Assert.Empty(Constrain(set321, new EclipseRecord(RecordKind.RoseEclipsed, Babylon)));

        var rose280 = Near<HistoricalSolarEclipse>(Babylon, -280, 1, 30);
        var r = Assert.Single(Constrain(rose280, new EclipseRecord(RecordKind.RoseEclipsed, Babylon)));
        Assert.Equal(12379, r.FromSeconds, 5.0);
        Assert.Equal(17263, r.ToSeconds, 5.0);
        Assert.Empty(Constrain(rose280, new EclipseRecord(RecordKind.SetEclipsed, Babylon)));
    }

    /// <summary>The Moon rose or set eclipsed: flat horizon and upper limb (round 6), and the walls of Babylon (eye 12.5 m, whole disc clear; round 8).</summary>
    [Theory]
    [InlineData(-694, 5, 1, RecordKind.SetEclipsed, false, double.NaN, 19920)]
    [InlineData(-694, 5, 1, RecordKind.SetEclipsed, true, double.NaN, 20057)]
    [InlineData(-189, 8, 23, RecordKind.RoseEclipsed, false, double.NaN, 13230)]
    [InlineData(-189, 8, 23, RecordKind.RoseEclipsed, true, double.NaN, 13088)]
    [InlineData(-382, 12, 23, RecordKind.SetEclipsed, false, 15698, double.NaN)]
    [InlineData(-382, 12, 23, RecordKind.SetEclipsed, true, 15847, double.NaN)]
    [InlineData(-701, 3, 20, RecordKind.SetEclipsed, true, 18460, double.NaN)]
    [InlineData(-79, 4, 11, RecordKind.SetEclipsed, true, double.NaN, 11851)]
    public void The_Moon_rose_or_set_eclipsed(int y, int m, int d, RecordKind kind, bool walls, double from, double to)
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, y, m, d);
        var rec = walls ? new EclipseRecord(kind, Babylon) { HorizonAltDeg = Walls, Limb = Limb.Lower } : new EclipseRecord(kind, Babylon);
        var rs = Constrain(e, rec);
        output.WriteLine($"{y} {kind} {(walls ? "walls" : "flat")}: {Text(rs)}");
        var r = Assert.Single(rs);
        if (double.IsNaN(from)) Assert.True(r.OpenLow, "open below");   // the Moon was up for every smaller ΔT searched
        else Assert.Equal(from, r.FromSeconds, 5.0);
        if (!double.IsNaN(to)) Assert.Equal(to, r.ToSeconds, 5.0);
        var other = kind == RecordKind.SetEclipsed ? RecordKind.RoseEclipsed : RecordKind.SetEclipsed;
        Assert.Empty(Constrain(e, walls ? rec with { Kind = other } : new EclipseRecord(other, Babylon)));
    }

    /// <summary>
    /// Lunar magnitude at moonrise or moonset (SMH 2016 table S14, "Untimed lunar eclipses: estimates of degree of
    /// obscuration at rising or setting", supplement rspa20160404supp2.zip, Table-S14.txt: Babylon, ΔT −536 18,150 s,
    /// −352 14,500 s, −189 12,200 s). S14 gives SMH's ΔT only, not the records' magnitudes; at those ΔT the tool's
    /// umbral magnitude is 0.50 at moonrise, 0.75 at moonset and 0.80 at moonset. So a statement of that magnitude
    /// ± 0.05 (flat horizon, upper limb) must return a range that holds SMH's ΔT. Its ends are this tool's (the
    /// round-8 harness numbers), pinned to 5 s. A setting statement can also match a second, far ΔT (−352: 7,634–7,740 s;
    /// −189: 6,810–7,388 s), where the Moon sets on the other side of greatest eclipse with the same magnitude.
    /// </summary>
    [Theory]
    [InlineData(-536, 4, 23, RecordKind.MagnitudeAtRise, 0.50, 18150, 17907, 18242)]
    [InlineData(-352, 11, 22, RecordKind.MagnitudeAtSet, 0.75, 14500, 14278, 14680)]
    [InlineData(-189, 2, 28, RecordKind.MagnitudeAtSet, 0.80, 12200, 11823, 12401)]
    public void Lunar_magnitude_at_rising_or_setting_holds_SMH_table_S14(int y, int m, int d, RecordKind kind, double mag,
        double smh, double from, double to)
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, y, m, d);
        var rs = Constrain(e, new EclipseRecord(kind, Babylon, mag, 0.05));
        output.WriteLine($"{y} {kind} {mag}: {Text(rs)} (SMH {smh})");
        var r = Assert.Single(rs, x => x.FromSeconds <= smh && x.ToSeconds >= smh);
        Assert.False(r.OpenLow || r.OpenHigh);
        Assert.All(rs, x => Assert.True(x == r || Math.Abs((x.FromSeconds + x.ToSeconds) / 2 - smh) > 4000));
        Assert.Equal(from, r.FromSeconds, 5.0);
        Assert.Equal(to, r.ToSeconds, 5.0);
        var other = kind == RecordKind.MagnitudeAtRise ? RecordKind.MagnitudeAtSet : RecordKind.MagnitudeAtRise;
        Assert.DoesNotContain(Constrain(e, new EclipseRecord(other, Babylon, mag, 0.05)), x => x.FromSeconds <= smh && x.ToSeconds >= smh);
    }

    /// <summary>
    /// A penumbral eclipse has no umbral contacts, so rising eclipsed is counted from P1 to P4: 27 Aug 2003 BCE at
    /// Babylon (searched ± 5.2 h, so the whole span fits). The range is P4 − P1 shortened by the Moon's own eastward
    /// motion: moonrise comes round every 360° / (15.041° − 0.549°) of rotation, so the width is (P4 − P1) × 14.49 / 15.04.
    /// </summary>
    [Fact]
    public void A_penumbral_eclipse_counts_from_P1_to_P4()
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, -2002, 8, 27);
        Assert.Equal(EclipseKind.Penumbral, e.Kind);
        var r = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.RoseEclipsed, Babylon)));
        double p1 = e.Contacts.Single(c => c.Code == "P1").OffsetMinutes, p4 = e.Contacts.Single(c => c.Code == "P4").OffsetMinutes;
        double expected = (p4 - p1) * 60 * (1 - DateReliability.MoonDegPerHour / DateReliability.RotationDegPerHour);
        output.WriteLine($"{Text(new() { r })}; P1–P4 {(p4 - p1) * 60:F0} s, expected width {expected:F0} s");
        Assert.False(r.OpenLow || r.OpenHigh);
        Assert.Equal(expected, r.ToSeconds - r.FromSeconds, 0.01 * expected);
        Assert.Empty(Constrain(e, new EclipseRecord(RecordKind.SetEclipsed, Babylon)));
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Lunar timed statements.
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Lunar_U1_after_sunset_moves_an_hour_of_DeltaT_per_hour()
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, -720, 3, 19);
        DeltaTRange At(double n) => Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, n, 0.25, RecordContact.Begin, TimeReference.AfterSunset)));
        var a = At(1.5);
        var b = At(2.0);
        output.WriteLine($"1.5 h: {a.FromSeconds:F0}–{a.ToSeconds:F0}; 2.0 h: {b.FromSeconds:F0}–{b.ToSeconds:F0}");
        Assert.Equal(1800, a.ToSeconds - a.FromSeconds, 1800 * 0.01);
        Assert.Equal(1800, b.ToSeconds - b.FromSeconds, 1800 * 0.01);
        // Half an hour later after sunset needs the Earth half an hour further turned: ΔT 1,800 s smaller.
        double moved = (b.FromSeconds + b.ToSeconds) / 2 - (a.FromSeconds + a.ToSeconds) / 2;
        Assert.Equal(-1800, moved, 1800 * 0.03);
    }

    [Fact]
    public void A_contact_the_eclipse_lacks_and_kinds_that_do_not_apply_give_no_range()
    {
        var partialLunar = Near<HistoricalLunarEclipse>(Babylon, 2023, 10, 28);
        Assert.Equal(EclipseKind.Partial, partialLunar.Kind);
        Assert.Empty(Constrain(partialLunar, new EclipseRecord(RecordKind.Timed, Babylon, 1, 1, RecordContact.CentralBegin, TimeReference.AfterSunset)));
        foreach (var kind in new[] { RecordKind.Total, RecordKind.Annular, RecordKind.Central, RecordKind.NotCentral, RecordKind.MagnitudeAtLeast, RecordKind.MagnitudeAtMost })
            Assert.Empty(Constrain(partialLunar, new EclipseRecord(kind, Babylon, 0.5)));

        var partialSolar = Near<HistoricalSolarEclipse>(Babylon, 2011, 1, 4);
        Assert.Equal(EclipseKind.Partial, partialSolar.GlobalKind);
        foreach (var kind in new[] { RecordKind.Total, RecordKind.Annular, RecordKind.Central })
            Assert.Empty(Constrain(partialSolar, new EclipseRecord(kind, Babylon)));
        Assert.NotEmpty(Constrain(partialSolar, new EclipseRecord(RecordKind.NotCentral, Babylon)));   // seen, and never central
    }

    [Fact]
    public void Cancelling_a_sweep_throws()
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, -720, 3, 19);
        using var cts = new CancellationTokenSource();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Assert.ThrowsAny<OperationCanceledException>(() =>
            Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, 11, 0, RecordContact.Begin, TimeReference.SeasonalNight), _ => cts.Cancel(), cts.Token));
        Assert.True(sw.ElapsedMilliseconds < 1000, $"{sw.ElapsedMilliseconds} ms");
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Round 8: seasonal hours, sundial and mean time, moonrise (SMH 2016 table S4, flat horizon, ± 1 min).
    // ---------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(-620, 4, 22, RecordContact.Begin, TimeReference.SeasonalNight, 11, 17795, 17915)]
    [InlineData(-382, 12, 23, RecordContact.Begin, TimeReference.SeasonalNight, 11.5, 17681, 17801)]
    [InlineData(-381, 12, 12, RecordContact.Begin, TimeReference.SeasonalNight, 3.5, 16019, 16139)]
    [InlineData(-381, 6, 18, RecordContact.Begin, TimeReference.SeasonalNight, 0.5, 16390, 16510)]
    [InlineData(-490, 4, 25, RecordContact.Maximum, TimeReference.SeasonalNight, 5.5, 13830, 13950)]
    [InlineData(-719, 3, 8, RecordContact.Maximum, TimeReference.Sundial, 0, 18952, 19071)]
    [InlineData(-522, 7, 16, RecordContact.Maximum, TimeReference.Sundial, 23, 19232, 19352)]
    [InlineData(-522, 7, 16, RecordContact.Maximum, TimeReference.MeanTime, 23, 19258, 19378)]
    [InlineData(-720, 3, 19, RecordContact.Begin, TimeReference.AfterMoonrise, 1.5, 21617, 21733)]
    public void SMH_table_S4_timings(int y, int m, int d, RecordContact contact, TimeReference reference, double value, double from, double to)
    {
        var e = Near<HistoricalLunarEclipse>(Babylon, y, m, d);
        var r = Assert.Single(Constrain(e, new EclipseRecord(RecordKind.Timed, Babylon, value, 0, contact, reference)));
        output.WriteLine($"{y}-{m}-{d} {contact} {reference} {value}: {r.FromSeconds:F1}–{r.ToSeconds:F1}");
        Assert.Equal(from, r.FromSeconds, 5.0);
        Assert.Equal(to, r.ToSeconds, 5.0);
    }

    /// <summary>Round 14: a count over ~12.5 h (a long night) is measured from the right sunset: 2010 Dec 21, U1 17.3 h after sunset at 60° N 25° E.</summary>
    [Fact]
    public void A_long_count_after_sunset_contains_the_nominal_DeltaT()
    {
        var site = new GeoLocation(60, 25);
        var e = Near<HistoricalLunarEclipse>(site, 2010, 12, 21);
        var rs = Constrain(e, new EclipseRecord(RecordKind.Timed, site, 17.3, 0.1, RecordContact.Begin, TimeReference.AfterSunset));
        output.WriteLine($"nominal {e.DeltaTSeconds:F1}: {Text(rs)}");
        Assert.Contains(rs, r => r.FromSeconds < e.DeltaTSeconds && e.DeltaTSeconds < r.ToSeconds);
    }

    // ---------------------------------------------------------------------------------------------------------------
    // Units.
    // ---------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Dip_of_the_horizon()
    {
        Assert.Equal(0.1037, HistoricalEclipses.HorizonDipDeg(12.5), 0.0001);   // 1.76′ √h
        Assert.Equal(0, HistoricalEclipses.HorizonDipDeg(0));
        Assert.Equal(0, HistoricalEclipses.HorizonDipDeg(-3));
    }

    [Fact]
    public void Chinese_double_hours_ke_and_watches()
    {
        static void Same((double, double) expected, (double, double) actual)
        {
            Assert.Equal(expected.Item1, actual.Item1, 9);
            Assert.Equal(expected.Item2, actual.Item2, 9);
        }
        // "shēn zhèng 2 kè": zhèng of shēn begins 16:00; the 2nd kè is the interval 2–3 kè, taken at 2.5 (Source check 2).
        Same((16.60, 0.12), ChineseTime.Shi(8, ShiHalf.Zheng, 2));
        Same((17.60, 0.12), ChineseTime.Shi(8, ShiHalf.Zheng, 2, song: true));   // Song count: an hour later
        Same((0, 1), ChineseTime.Shi(0, ShiHalf.Whole));                         // zǐ, 23:00–01:00
        Same((1, 1), ChineseTime.Shi(0, ShiHalf.Whole, song: true));             // Song zǐ, 0:00–2:00
        Same((23.5, 0.5), ChineseTime.Shi(0, ShiHalf.Chu));
        Assert.Equal(23, ChineseTime.ShiStart(0));
        Assert.Equal(0, ChineseTime.ShiStart(0, song: true));
        Assert.Equal(11, ChineseTime.ShiStart(6));                                // wǔ begins 11:00, noon is wǔ zhèng
        Assert.Equal(12, ChineseTime.ShiStart(6, zheng: true));
        Same((5.5, 0.5), ChineseTime.KeInterval(5));
        Assert.Equal(0.24, ChineseTime.KeHours(1), 12);
        Assert.Equal(0.25, ChineseTime.KeHours(1, 96), 12);
        Same((1.5, 0.1), ChineseTime.Watch(2, 3));
        Same((2.5, 0.5), ChineseTime.Watch(3));
        Assert.Equal("shēn zhèng 2 kè", ChineseTime.ShiText(8, ShiHalf.Zheng, 2));
        Assert.Equal("3 gēng 2 diǎn", ChineseTime.WatchText(3, 2));
    }

    [Fact]
    public void Typed_place_clock_ids()
    {
        Assert.Equal("UTC+03:00", LocalTimeZones.FixedId(3));
        Assert.Equal("UTC-05:30", LocalTimeZones.FixedId(-5.5));
        Assert.Equal("UTC+00:00", LocalTimeZones.FixedId(0));
        Assert.Equal("UTC+14:00", LocalTimeZones.FixedId(20));   // clamped
        foreach (double h in new[] { 3, -5.5, 0, 5.75, -12, 14 })
            Assert.Equal(h, LocalTimeZones.ParseFixed(LocalTimeZones.FixedId(h))!.Value, 9);
        foreach (var bad in new[] { "UTC+3", "UTC+15:00", "UTC+03:60", "GMT+03:00", "UTC 03:00", "", null })
            Assert.Null(LocalTimeZones.ParseFixed(bad));
        Assert.Equal(LocalClock.MeanSolar, LocalTimeZones.KindOf("LMT"));
        Assert.Equal(LocalClock.ApparentSolar, LocalTimeZones.KindOf("LAT"));
        Assert.Equal(LocalClock.FixedOffset, LocalTimeZones.KindOf("UTC+03:00"));
        Assert.Equal(LocalClock.Zone, LocalTimeZones.KindOf("Europe/Rome"));
        Assert.Equal(LocalClock.Zone, LocalTimeZones.KindOf(null));
        Assert.Equal(TimeSpan.FromMinutes(-330), LocalTimeZones.Create("UTC-05:30")!.BaseUtcOffset);
        Assert.Null(LocalTimeZones.Create("Europe/Rome"));
    }

    [Theory]
    [InlineData("2026-01-04T09:00:00Z", -4.9)]
    [InlineData("2026-04-14T09:00:00Z", -0.2)]
    public void Sundial_clock_is_mean_time_plus_the_equation_of_time(string utc, double eotMinutes)
    {
        // TESTS-DEFERRED Tier 2 "Eclipse record statements": at Babylon's 44.42° E the sundial clock (LAT) differs from
        // local mean time by the equation of time, and converting there and back returns the instant.
        var lat = new ObserverClock(null, Babylon.LongitudeDeg, kind: LocalClock.ApparentSolar);
        var lmt = new ObserverClock(null, Babylon.LongitudeDeg, kind: LocalClock.MeanSolar);
        var t = SkyTime.Parse(utc);
        var (hours, label) = lat.Offset(t);
        Assert.Equal("LAT", label);
        Assert.Equal("LMT", lmt.Offset(t).Label);
        Assert.Equal(eotMinutes, (hours - lmt.Offset(t).Hours) * 60, 0.1);
        Assert.Equal(t.Ut, lat.FromLocal(lat.Local(t)).Ut, 1.0 / 86400);
    }

    [Fact]
    public void Fixed_offset_clock_is_the_same_at_every_date()
    {
        var clock = new ObserverClock(LocalTimeZones.Create("UTC+03:00"), Babylon.LongitudeDeg, kind: LocalClock.FixedOffset);
        foreach (var utc in new[] { "-0135-04-15T05:27:00Z", "2026-07-01T12:00:00Z" })
        {
            var t = SkyTime.Parse(utc);
            Assert.Equal(3.0, clock.Offset(t).Hours, 9);
            Assert.Equal(t.Ut, clock.FromLocal(clock.Local(t)).Ut, 1.0 / 86400);
        }
    }
}
