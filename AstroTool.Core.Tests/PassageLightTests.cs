using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Tools › Passage and light-box illumination (DECISIONS 2026-12-18 "Passage illumination (W38)").</summary>
public class PassageLightTests
{
    private readonly ITestOutputHelper _out;
    public PassageLightTests(ITestOutputHelper o) => _out = o;

    private const double Deg = Math.PI / 180;
    private static readonly GeoLocation Greenwich = new(51.4769, 0);
    private static readonly ObserverClock GwClock = new(null, 0, CalendarKind.Auto, LocalClock.MeanSolar);

    [Fact]
    public void Passage_dimensions_give_the_hand_computed_edges()
    {
        // 10 m to a 1 m × 1 m doorway on a level floor, the target a point on the floor at the back.
        var p = new PassageDimensions(135, 10, 0, 0, 1, 1, 0, 0, 0);
        var w = PassageLight.Edges(p);
        Assert.Equal(135 - Math.Atan(0.05) / Deg, w.AzLeftDeg, 9);   // 132.1376°
        Assert.Equal(135 + Math.Atan(0.05) / Deg, w.AzRightDeg, 9);
        Assert.Equal(0, w.AltLowDeg, 9);
        Assert.Equal(Math.Atan(0.1) / Deg, w.AltHighDeg, 9);         // 5.7106°
        // Floor rising 1 m towards the target over the 10 m, a 1 m × 0.4 m target patch centred 0.2 m above the floor.
        var q = new PassageDimensions(135, 10, Math.Atan(0.1) / Deg, 0, 1, 1, 0.2, 1, 0.4);
        var v = PassageLight.Edges(q);
        // z_b = 0 − 10·0.1 − 0.2 = −1.2; low = atan((−1.2 − 0.2)/10), high = atan((−0.2 + 0.2)/10) = 0.
        Assert.Equal(Math.Atan(-0.14) / Deg, v.AltLowDeg, 9);
        Assert.Equal(0, v.AltHighDeg, 9);
        Assert.Equal(135 + Math.Atan(0.1) / Deg, v.AzRightDeg, 9);
        // ±: the axis moves every azimuth edge one for one; the length's ± scales the angles (∂atan(c/D)/∂D = −c/(D²+c²)).
        var err = new PassageDimensions(0.5, 0.1, 0, 0, 0, 0, 0, 0, 0);
        var (_, e) = PassageLight.FromPassage(p, err);
        Assert.Equal(0.5 + 0.1 * 0.5 / (100 + 0.25) / Deg, e.AzLeftDeg, 6);
        Assert.Equal(0, e.AltLowDeg, 9);
        Assert.Equal(0.1 * 1 / (100 + 1) / Deg, e.AltHighDeg, 6);
    }

    [Fact]
    public void Disc_fraction_and_criteria_at_the_edges()
    {
        const double sd = 0.2666, alt = 30, az = 150;
        double cos = Math.Cos(alt * Deg);
        double R = Archaeo.RefractionForTrue(alt);
        var inside = new LightWindow(140, 160, 20, 40);
        var all = PassageLight.DiscState(alt, az, sd, inside, null, 1010, DiscCriterion.WholeDisc);
        Assert.True(all.Lit); Assert.Equal(1, all.Fraction);
        // Left edge through the centre: half the disc.
        var half = new LightWindow(az, 160, 20, 40);
        var h = PassageLight.DiscState(alt, az, sd, half, null, 1010, DiscCriterion.AnyPart);
        Assert.True(h.Lit); Assert.InRange(h.Fraction, 0.46, 0.54);
        Assert.False(PassageLight.DiscState(alt, az, sd, half, null, 1010, DiscCriterion.WholeDisc).Lit);
        // Lower edge through the apparent centre: half again (refraction lifts the centre by R).
        var below = new LightWindow(140, 160, alt + R, 40);
        Assert.InRange(PassageLight.DiscState(alt, az, sd, below, null, 1010, DiscCriterion.AnyPart).Fraction, 0.46, 0.54);
        // Only the rim inside the window: lit by "any part" (first gleam), not by centre, and a tiny fraction.
        var rim = new LightWindow(az + 0.9 * sd / cos, 160, 20, 40);
        var g = PassageLight.DiscState(alt, az, sd, rim, null, 1010, DiscCriterion.AnyPart);
        Assert.True(g.Lit); Assert.InRange(g.Fraction, 0, 0.08);
        Assert.False(PassageLight.DiscState(alt, az, sd, rim, null, 1010, DiscCriterion.Centre).Lit);
        // Just clear of the window: dark.
        var clear = new LightWindow(az + 1.05 * sd / cos, 160, 20, 40);
        Assert.False(PassageLight.DiscState(alt, az, sd, clear, null, 1010, DiscCriterion.AnyPart).Lit);
        // Skyline above the lower half of the disc: half of it in the light.
        var sky = new HorizonProfile(new[] { (0.0, alt + R), (120.0, alt + R), (240.0, alt + R) });
        Assert.InRange(PassageLight.DiscState(alt, az, sd, inside, sky, 1010, DiscCriterion.AnyPart).Fraction, 0.46, 0.54);
    }

    /// <summary>
    /// A slot on the meridian whose top edge is the apparent noon altitude of a Sun at δ = −23.0°: lit only on the days
    /// round the December solstice when the noon Sun is lower. By hand, δ ≈ −ε cos Δλ, so δ &lt; −23.0° while
    /// cos Δλ &gt; 23.0/23.44 (Δλ &lt; 11.1°), about ±10.9 days at the Sun's 1.02° a day in December: 21–23 days.
    /// </summary>
    [Fact]
    public void Meridian_slot_admits_the_sun_only_round_the_solstice()
    {
        double noon = 90 - Greenwich.LatitudeDeg - 23.0;
        double high = noon + Archaeo.RefractionForTrue(noon);
        var w = new LightWindow(179.5, 180.5, 0, high);
        var q = new PassageLightRequest(Greenwich, GwClock, null, w, default, 2000, PassageSpan.DecemberSolstice, 30,
            Criterion: DiscCriterion.Centre, WithDeltaT: false);
        var r = PassageLight.Compute(q);
        var lit = r.Days.Where(d => d.Nominal.Lit).ToList();
        foreach (var d in lit) _out.WriteLine($"{d.Nominal.Date.Month}-{d.Nominal.Date.Day} {d.Nominal.Minutes:0.0} min");
        Assert.InRange(lit.Count, 21, 23);
        // Contiguous and centred on the solstice (21 December 2000).
        Assert.Equal(lit.Count - 1, (int)Math.Round(lit[^1].Nominal.Midnight - lit[0].Nominal.Midnight));
        double centre = (lit[0].Nominal.Midnight.Ut + lit[^1].Nominal.Midnight.Ut) / 2;
        Assert.InRange(centre - r.Solstices[0].Time.Ut, -1.5, 1.5);
        // Each day: the centre crosses the 1° slot in about 4 minutes (1° / (15°/h · cos δ) · …): 3–6 min.
        Assert.All(lit, d => Assert.InRange(d.Nominal.Minutes, 3, 6));
    }

    [Fact]
    public void Skyline_blocks_the_light()
    {
        double noon = 90 - Greenwich.LatitudeDeg - 23.44;
        var w = new LightWindow(179, 181, 0, 30);
        var open = PassageLight.Compute(new PassageLightRequest(Greenwich, GwClock, null, w, default, 2000, PassageSpan.DecemberSolstice, 2, WithDeltaT: false));
        Assert.Equal(5, open.LitDays);
        var hill = new HorizonProfile(new[] { (0.0, 0.0), (170.0, 0.0), (175.0, noon + 3), (185.0, noon + 3), (190.0, 0.0) });
        var shut = PassageLight.Compute(new PassageLightRequest(Greenwich, GwClock, hill, w, default, 2000, PassageSpan.DecemberSolstice, 2, WithDeltaT: false));
        Assert.Equal(0, shut.LitDays);
    }

    /// <summary>
    /// Newgrange plausibility (approximate window; see DECISIONS 2026-12-18 "Passage illumination (W38)"): at the
    /// December solstice of 3200 BCE the beam should arrive within minutes of sunrise and last on the order of
    /// 15–20 minutes (O'Kelly 1982: 17 minutes today).
    /// </summary>
    [Fact]
    public void Newgrange_is_lit_for_about_17_minutes_at_the_solstice_of_3200_BCE()
    {
        var (where, clock, sky, w, e) = NewgrangeApprox();
        var r = PassageLight.Compute(new PassageLightRequest(where, clock, sky, w, e, -3199, PassageSpan.DecemberSolstice, 10));
        var sol = r.Solstices.Single().Time;
        foreach (var d in r.Days)
        {
            var n = d.Nominal;
            _out.WriteLine($"{n.Date.Month}-{n.Date.Day} {(n.First is { } f ? clock.Local(f).Hour + ":" + clock.Local(f).Minute.ToString("00") : "--")} " +
                $"{PassageLight.MinutesText(d)} min frac {n.MaxFraction:0.00} ΔT shift {d.StartShiftMinusSec:0.#}/{d.StartShiftPlusSec:0.#} s");
        }
        _out.WriteLine($"ΔT {r.DeltaTSeconds:0} ± {r.DeltaTSigmaSeconds:0} s; lit {r.LitDays} ({r.LitDaysNarrow}–{r.LitDaysWide})");
        var day = r.Days.MinBy(d => Math.Abs(d.Nominal.Midnight.Ut + 0.5 - sol.Ut))!;
        Assert.True(day.Nominal.Lit);
        Assert.InRange(day.Nominal.Minutes, 15, 20);
        Assert.Single(day.Nominal.Intervals);
        Assert.InRange(day.Nominal.MaxFraction, 0.99, 1);
        // Within ±3 days of the solstice too, and the input ± brackets the nominal duration.
        Assert.All(r.Days.Where(d => Math.Abs(d.Nominal.Midnight.Ut - day.Nominal.Midnight.Ut) <= 3.1), d => Assert.True(d.Nominal.Lit));
        Assert.All(r.Days, d => Assert.True(d.NarrowMinutes <= d.Nominal.Minutes + 1e-9 && d.Nominal.Minutes <= d.WideMinutes + 1e-9));
        // Local mean time: the beam enters in the hour after sunrise (8:30–9:30 local mean time at that date).
        var first = clock.Local(day.Nominal.First!.Value);
        Assert.InRange(first.Hour + first.Minute / 60.0, 8.5, 9.5);
        // ΔT ± σ hardly moves the times (the Earth's rotation sets them; only the Sun's 0.04″ per second of ΔT does).
        Assert.True(r.DeltaTSigmaSeconds > 100);
        Assert.InRange(Math.Abs(day.StartShiftMinusSec!.Value), 0, 120);
    }

    /// <summary>The approximate Newgrange window (DECISIONS 2026-12-18 W38): az 136.1°–138.9° (±0.2°), apparent
    /// altitude 0.9°–3.2° (±0.2°), over a skyline at 0.85° to the south-east.</summary>
    internal static (GeoLocation, ObserverClock, HorizonProfile, LightWindow, EdgeErrors) NewgrangeApprox() =>
        (new GeoLocation(53.6947, -6.4755, 60), new ObserverClock(null, -6.4755, CalendarKind.Auto, LocalClock.MeanSolar),
         new HorizonProfile(new[] { (0.0, 0.85), (120.0, 0.85), (240.0, 0.85) }),
         new LightWindow(136.1, 138.9, 0.9, 3.2), EdgeErrors.Same(0.2, 0.2));

    [Fact]
    public void Moon_crosses_a_meridian_slot_on_most_days()
    {
        var w = new LightWindow(178, 182, 0, 89);
        var r = PassageLight.Compute(new PassageLightRequest(Greenwich, GwClock, null, w, default, 2006, PassageSpan.WholeYear,
            Body: PassageBody.Moon, WithDeltaT: false));
        _out.WriteLine($"Moon lit on {r.LitDays} of {r.Days.Count} days");
        // A transit every 24 h 50 min: about 353 transit days in 365; at a major standstill (2006) some are below 0°.
        Assert.InRange(r.LitDays, 330, 356);
        Assert.Equal(365, r.Days.Count);
    }
}
