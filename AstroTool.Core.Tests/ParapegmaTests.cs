using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

public class ParapegmaTests
{
    private readonly ITestOutputHelper _out;
    public ParapegmaTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Memphis = new(29.85, 31.25, 20);
    private static readonly GeoLocation Athens = new(37.97, 23.72, 100);
    private static ParapegmaStar Star(int hip) => Parapegma.StarByHip(hip)!;

    private static CalendarDate Julian(StarPhaseEvent e, GeoLocation where) =>
        DayCount.Date(Parapegma.LocalJdn(e.Time, where), CalendarKind.Julian);

    private void Dump(ParapegmaResult r)
    {
        foreach (var row in r.Rows)
            _out.WriteLine($"{row.SignDay,-14} {row.Julian.Day,2}/{row.Julian.Month,-2} {row.Egyptian.Greek,-16} "
                + (row.Event is { } e
                    ? $"{e.Star.Name} {e.PhaseText} Sun {e.SunAltDeg:F1} AV {e.ArcusVisionisDeg:F1} ±1°: {e.AvMinus}/{e.AvPlus} ΔT: {e.DeltaTMinus}/{e.DeltaTPlus}"
                    : row.Anchor));
        foreach (var n in r.Notes) _out.WriteLine("note: " + n);
    }

    [Fact]
    public void Every_parapegma_star_is_in_the_catalogue() =>
        Assert.All(Parapegma.Stars, s => Assert.NotNull(s.Star));

    [Fact]
    public void Morning_rising_of_Sirius_matches_the_heliacal_engine_at_Memphis_2000_BCE()
    {
        // The existing heliacal tests put it on 18 July (Julian) with the default AV 9.9° (HeliacalArcusVisionisTests).
        var r = Parapegma.Build(-1999, Memphis, [Star(32349)], new ParapegmaOptions { DeltaTSpread = false });
        Dump(r);
        var mr = r.Events.Single(e => e.Phase == StarPhase.MorningRising);
        var d = Julian(mr, Memphis);
        Assert.Equal((7, 18), (d.Month, d.Day));
        var classical = Heliacal.Find(Sirius, SkyTime.FromCalendar(new CalendarDate(-1999, 1, 1, 0, 0, 0, CalendarKind.Julian)), Memphis);
        Assert.Equal(Parapegma.LocalJdn(classical.Rising!.Value, Memphis), Parapegma.LocalJdn(mr.Time, Memphis));
        // Evening setting: Heliacal.Find's "setting" is the day before the first unseen evening, ours the last seen one.
        // The parapegma year runs from the June solstice, so its evening setting (May) is in the next Julian year.
        var es = r.Events.Single(e => e.Phase == StarPhase.EveningSetting);
        var next = Heliacal.Find(Sirius, SkyTime.FromCalendar(new CalendarDate(-1998, 1, 1, 0, 0, 0, CalendarKind.Julian)), Memphis);
        Assert.InRange(Parapegma.LocalJdn(es.Time, Memphis) - Parapegma.LocalJdn(next.Setting!.Value, Memphis), -1, 1);
    }

    private static CatalogStar Sirius => SkyCatalog.Star("hip:32349")!;

    [Fact]
    public void Phases_come_in_the_classical_order_with_anchors_and_sign_days()
    {
        var r = Parapegma.Build(-429, Athens, [Star(32349), Star(69673)], new ParapegmaOptions { DeltaTSpread = false });
        Dump(r);
        Assert.Equal(4, r.Rows.Count(x => x.Anchor != null));
        var first = r.Rows[0];
        Assert.Equal("June solstice", first.Anchor);
        Assert.Equal((3, 1), (first.Sign, first.DayInSign)); // Cancer 1
        double T(int hip, StarPhase p)
        {
            var ev = r.Events.Where(e => e.Star.Hip == hip).ToList();
            Assert.Equal(4, ev.Count);
            double mr = ev.Single(e => e.Phase == StarPhase.MorningRising).Time.Ut;
            return ((ev.Single(e => e.Phase == p).Time.Ut - mr) % 365.25 + 365.25) % 365.25;
        }
        // A southern star (Sirius): from the morning rising, morning setting, evening rising, evening setting, then some
        // weeks unseen around conjunction with the Sun.
        Assert.True(T(32349, StarPhase.MorningSetting) < T(32349, StarPhase.EveningRising));
        Assert.True(T(32349, StarPhase.EveningRising) < T(32349, StarPhase.EveningSetting));
        Assert.InRange(T(32349, StarPhase.EveningSetting), 250, 345);
        // A northern star (Arcturus) is never lost: it is seen rising in the morning before its last evening setting, and
        // the order is morning rising, evening setting, evening rising, morning setting.
        Assert.True(T(69673, StarPhase.EveningSetting) < T(69673, StarPhase.EveningRising));
        Assert.True(T(69673, StarPhase.EveningRising) < T(69673, StarPhase.MorningSetting));
        Assert.InRange(T(69673, StarPhase.EveningSetting), 10, 90);
        // Sign days run 1–32 and the Sun's longitude agrees with the sign.
        Assert.All(r.Rows, x =>
        {
            Assert.InRange(x.DayInSign, 1, 32);
            Assert.Equal(x.Sign, (int)Math.Floor(((x.SunLongitudeDeg + 1e-6) % 360 + 360) % 360 / 30) % 12);
        });
    }

    [Fact]
    public void Arcus_visionis_and_DeltaT_spread_go_the_right_way()
    {
        var r = Parapegma.Build(-429, Athens, [Star(32349), Star(17702)]);
        Dump(r);
        Assert.True(r.DeltaTSigmaSeconds > 0);
        foreach (var e in r.Events)
        {
            Assert.NotNull(e.AvMinus);
            Assert.NotNull(e.AvPlus);
            if (e.Phase is StarPhase.MorningRising or StarPhase.MorningSetting)
            {
                Assert.InRange(e.AvPlus!.Value, 0, 4);   // a stricter criterion: seen later
                Assert.InRange(e.AvMinus!.Value, -4, 0);
            }
            else
            {
                Assert.InRange(e.AvPlus!.Value, -4, 0);  // last seen earlier
                Assert.InRange(e.AvMinus!.Value, 0, 4);
            }
            // ΔT σ is about an hour at 430 BCE: at most a day for star phases.
            Assert.InRange(e.DeltaTMinus!.Value, -1, 1);
            Assert.InRange(e.DeltaTPlus!.Value, -1, 1);
        }
    }

    /// <summary>
    /// Hannah 2018 (arXiv:1801.05851) computes the visible phases of Euktemon's stars for Athens, 430 BCE, on a flat
    /// horizon by Neugebauer's method, with stated Sun depressions. Run with the same depressions, the engine should land
    /// within a few days (his dates are "ca.", his positions from Voyager 4.5, Neugebauer's method uses approximations).
    /// </summary>
    [Fact]
    public void Agrees_with_Hannahs_computed_dates_for_Athens_430_BCE()
    {
        var rows = new List<string>();
        int worst = 0;
        foreach (var t in ParapegmaTexts.Euktemon)
        {
            var o = new ParapegmaOptions { ArcusVisionisDeg = t.ModernSunDepressionDeg, OppositeReductionDeg = 0, DeltaTSpread = false };
            var r = Parapegma.Build(t.DaysFromSolstice < 0 ? -430 : -429, Athens, [Star(t.Hip)], o);
            var c = ParapegmaTexts.Compare(r, [t]).Single();
            Assert.NotNull(c.Computed);
            var d = Julian(c.Computed!, Athens);
            int diff = (int)(DayCount.Jdn(new CalendarDate(d.Year, d.Month, d.Day, 0, 0, 0, CalendarKind.Julian))
                             - DayCount.Jdn(new CalendarDate(d.Year, t.ModernMonth!.Value, t.ModernDay!.Value, 0, 0, 0, CalendarKind.Julian)));
            rows.Add($"{t.StarLabel} {Parapegma.PhaseName(t.Phase)} AV {t.ModernSunDepressionDeg}: ours {d.Day}/{d.Month}, Hannah {t.ModernText}: {diff:+0;-0;0}");
            worst = Math.Max(worst, Math.Abs(diff));
        }
        rows.ForEach(_out.WriteLine);
        Assert.InRange(worst, 0, 3);
    }

    [Fact]
    public void Comparison_with_Euktemon_matches_every_bundled_entry()
    {
        var r = Parapegma.Build(-429, Athens, Parapegma.Stars.Where(s => ParapegmaTexts.Euktemon.Any(e => e.Hip == s.Hip)),
            new ParapegmaOptions { DeltaTSpread = false });
        var cmp = ParapegmaTexts.Compare(r, ParapegmaTexts.Euktemon);
        foreach (var c in cmp)
            _out.WriteLine($"{c.Entry.Text} {c.Entry.StarLabel} {Parapegma.PhaseName(c.Entry.Phase)}: text {c.Entry.DaysFromSolstice:+0;-0}, computed {c.ComputedDaysFromSolstice:+0;-0}, Δ {c.Difference:+0;-0;0}, Julian Δ {c.JulianDifference:+0;-0;0}");
        Assert.All(cmp, c => Assert.NotNull(c.Computed));
        // The text runs early against a strict visible phase (Hannah's point): no entry is more than a month off.
        Assert.All(cmp, c => Assert.InRange(c.Difference!.Value, -15, 30));
        // Days from the solstice and the Julian equivalents tell the same story at Euktemon's epoch (solstice ~28 June).
        Assert.All(cmp, c => Assert.InRange(c.Difference!.Value - c.JulianDifference!.Value, -2, 2));
    }

    [Fact]
    public void Bundled_entries_are_consistent_with_Kallippos_sign_lengths()
    {
        // Taurus 32, Gemini 32, Cancer 31, Leo 31 days (Hannah 2018); Cancer 1 = 28 June.
        int Days(string signDay)
        {
            var p = signDay.Split(' ');
            int d = int.Parse(p[1]);
            return p[0] switch { "Taurus" => d - 1 - 32 - 32, "Gemini" => d - 1 - 32, "Cancer" => d - 1, "Leo" => d - 1 + 31, _ => int.MinValue };
        }
        foreach (var e in ParapegmaTexts.Euktemon.Where(e => !e.Text.Contains('(')))
        {
            Assert.Equal(Days(e.Text), e.DaysFromSolstice);
            var jdn = DayCount.Jdn(-429, 6, 28, CalendarKind.Julian) + e.DaysFromSolstice;
            var j = DayCount.Date(jdn, CalendarKind.Julian);
            Assert.Equal((e.JulianMonth, e.JulianDay), (j.Month, j.Day));
        }
    }

    [Fact]
    public void Pasted_values_are_read()
    {
        var (entries, errors) = ParapegmaTexts.Parse("""
            # star; phase; date
            Sirius; MR; Cancer 27
            Arcturus; morning setting; 26 May
            hip:17702; mr; -52
            Pleiades; ES; Jul 40
            Nobody; MR; Leo 1
            Spica; sideways; Leo 1
            """);
        Assert.Equal(3, entries.Count);
        Assert.Equal(3, errors.Count);
        Assert.Equal((32349, StarPhase.MorningRising, 26), (entries[0].Hip, entries[0].Phase, entries[0].DaysFromSolstice));
        Assert.Equal((69673, StarPhase.MorningSetting, -33), (entries[1].Hip, entries[1].Phase, entries[1].DaysFromSolstice));
        Assert.Equal((5, 26), (entries[1].JulianMonth, entries[1].JulianDay));
        Assert.Equal((17702, -52), (entries[2].Hip, entries[2].DaysFromSolstice));
        Assert.Equal((5, 7), (entries[2].JulianMonth, entries[2].JulianDay));
    }

    [Fact]
    public void Physical_model_check_lands_near_the_arcus_visionis_dates_for_Sirius()
    {
        // Sirius at Memphis, 2000 BCE: the physical model at k = 0.25 implies an arcus visionis of about 9°–11°
        // (HeliacalVisibilityTests), close to the by-magnitude 9.9°.
        var r = Parapegma.Build(-1999, Memphis, [Star(32349)], new ParapegmaOptions { DeltaTSpread = false });
        var check = Parapegma.PhysicalCheck(r, Star(32349), new VisibilityConditions { ExtinctionV = 0.25 });
        foreach (var c in check) _out.WriteLine($"{c.Phase}: implied AV {c.ImpliedAvDeg:F1}, {c.DaysFromArcus:+0;-0;0} days from the AV date");
        var mr = check.Single(c => c.Phase == StarPhase.MorningRising);
        Assert.NotNull(mr.Arcus);
        Assert.InRange(mr.DaysFromArcus!.Value, -2, 2);
        Assert.Contains(check, c => c.Phase == StarPhase.EveningSetting);
    }

    [Fact]
    public void All_stars_have_four_phases_at_Athens_430_BCE()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var plain = Parapegma.Build(-429, Athens, options: new ParapegmaOptions { DeltaTSpread = false });
        long tPlain = sw.ElapsedMilliseconds;
        sw.Restart();
        var r = Parapegma.Build(-429, Athens);
        _out.WriteLine($"20 stars: {tPlain} ms plain, {sw.ElapsedMilliseconds} ms with the ΔT spread");
        Dump(r);
        Assert.Empty(r.Notes);
        Assert.Equal(Parapegma.Stars.Count * 4, r.Events.Count());
        Assert.Equal(plain.Events.Select(e => (e.Star.Hip, e.Phase, Parapegma.LocalJdn(e.Time, Athens))),
            r.Events.Select(e => (e.Star.Hip, e.Phase, Parapegma.LocalJdn(e.Time, Athens))));
    }
}
