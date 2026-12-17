using CosineKitty;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Schaefer's physical heliacal model: sanity checks and validation cases. Each case, its source and the agreement are
/// recorded in docs/research/heliacal-visibility.md.
/// </summary>
public class HeliacalVisibilityTests
{
    private readonly ITestOutputHelper _out;
    public HeliacalVisibilityTests(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Memphis = new(29.85, 31.25, 20);
    private static readonly GeoLocation Elephantine = new(24.09, 32.89, 100);
    private static readonly GeoLocation Alexandria = new(31.20, 29.92, 10);
    private static CatalogStar Sirius => SkyCatalog.Star("hip:32349")!;
    private static SkyTime JulianYear(int y) => SkyTime.FromCalendar(new CalendarDate(y, 1, 1, 0, 0, 0, CalendarKind.Julian));
    private static CalendarDate Jul(SkyTime t) => AstroCalendar.FromUtDays(t.Ut, CalendarKind.Julian);
    private static double JulianDayOfYear(SkyTime t, int year) => t.Ut - JulianYear(year).Ut;

    private void Log(string what, HeliacalEvent? e)
    {
        if (e == null) { _out.WriteLine($"{what}: none"); return; }
        var m = e.Moment;
        var d = Jul(m.Time);
        _out.WriteLine($"{what}: {d.Day:00}/{d.Month:00} {AstroCalendar.YearText(d.Year)} (Julian) {m.Time} · alt {m.ObjectAltDeg:F1}° sun {m.SunAltDeg:F1}° " +
                       $"sky {m.SkyMagPerArcsec2:F1} mag/″² Δm {m.ExtinctionMag:F2} eye {m.ObjectMagAtEye:F2} limit {m.LimitingMagAtEye:F2} · AV {e.ArcusVisionisDeg:F1}° k {m.ZenithExtinction:F2}");
    }

    [Fact]
    public void Dark_sky_zenith_limit_is_a_naked_eye_seven()
    {
        // Plausibility, not validation: a young-ish observer under a moonless dark sky should reach about magnitude 6.5–7
        // (Schaefer 1993 discusses typical naked-eye limits of 6–7 with the same threshold law).
        var parts = new ExtinctionParts(0.2, 0, 0, 0);
        var sky = SchaeferVisibility.Sky(parts, 90, -40, 120);
        var th = SchaeferVisibility.Threshold(0, 0.5, SchaeferVisibility.ExtinctionMag(parts, 90), sky.Total, new VisibilityConditions());
        _out.WriteLine($"sky {sky.Total:F0} nL = {SchaeferVisibility.NlToMagPerArcsec2(sky.Total):F2} mag/″², NELM {th.Margin:F2}, scotopic {th.Scotopic}");
        Assert.InRange(SchaeferVisibility.NlToMagPerArcsec2(sky.Total), 21.0, 22.2);
        Assert.InRange(th.Margin, 6.4, 7.4);
        Assert.True(th.Scotopic);

        // Older eyes and poorer acuity see less (Schaefer 1993: pupil shrinks with age; threshold ∝ 1/SN²).
        var old = SchaeferVisibility.Threshold(0, 0.5, 0.2, sky.Total, new VisibilityConditions { ObserverAgeYears = 70 });
        var blurry = SchaeferVisibility.Threshold(0, 0.5, 0.2, sky.Total, new VisibilityConditions { Snellen = 0.5 });
        Assert.InRange(th.Margin - old.Margin, 0.2, 1.0);
        Assert.InRange(th.Margin - blurry.Margin, 1.4, 1.6); // 5 log10(2) = 1.5 mag
    }

    [Fact]
    public void Extinction_from_weather_responds_to_height_and_humidity()
    {
        var sea = SchaeferVisibility.Extinction(0, 30, 120, 15, 40);
        var high = SchaeferVisibility.Extinction(2500, 30, 120, 15, 40);
        var humid = SchaeferVisibility.Extinction(0, 30, 120, 30, 80);
        _out.WriteLine($"sea {sea.Total:F3} (R {sea.Rayleigh:F3} A {sea.Aerosol:F3} O {sea.Ozone:F3} W {sea.Water:F3}); 2500 m {high.Total:F3}; humid {humid.Total:F3}");
        Assert.InRange(sea.Rayleigh, 0.105, 0.108);          // 0.1066 at sea level, V band
        Assert.InRange(sea.Total, 0.22, 0.45);               // ordinary low-site values
        Assert.True(high.Total < sea.Total - 0.1);
        Assert.True(humid.Total > sea.Total + 0.1);
        // Air mass at the horizon stays finite, and low altitudes cost many magnitudes.
        Assert.InRange(SchaeferVisibility.ExtinctionMag(sea, 90), sea.Total * 0.99, sea.Total * 1.01);
        Assert.InRange(SchaeferVisibility.ExtinctionMag(sea, 0) / sea.Total, 25, 60);
    }

    [Fact]
    public void Sirius_in_Egypt_2000_BCE_needs_an_arcus_visionis_of_9_to_11_degrees()
    {
        // Validation: Gautschy (2011, ZÄS 138) finds from Egyptian Sothic dates a mean arcus visionis for Sirius of about
        // 10°, plausibly 9°–11° with transparency; Schaefer (2000, JHA 31:149) argued for about 11° (as summarised by
        // de Jong 2006). The physical model over k = 0.20–0.35 should land in that band and between the matching
        // arcus-visionis dates.
        var y0 = JulianYear(-1999);
        foreach (var k in new[] { 0.20, 0.35 })
        {
            var r = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), y0, Memphis, new VisibilityConditions { ExtinctionV = k });
            Log($"Memphis k={k}", r.Rising);
            Log($"Memphis k={k} setting", r.Setting);
            Assert.NotNull(r.Rising);
            double av = r.Rising!.ArcusVisionisDeg!.Value;
            Assert.InRange(av, 8.5, 11.5);
            // Consistency: the classical method fed the same arcus visionis (star at true altitude 0) gives the same morning.
            var classical = Heliacal.Find(Sirius, y0, Memphis, av, 0).Rising!.Value;
            _out.WriteLine($"classical AV {av:F1}: {Jul(classical).Day:00}/{Jul(classical).Month:00}");
            Assert.InRange(r.Rising.Moment.Time.Ut - classical.Ut, -1.5, 1.5);
            Assert.Equal(7, Jul(r.Rising.Moment.Time).Month);
            // The day before: not seen, and the per-day record says by how much.
            var before = r.Mornings.Last(d => d.SunEvent < r.Rising.Moment.Time.AddDays(-0.5));
            Assert.False(before.Visible);
            Assert.True(before.Best == null || before.Best.Margin < 0);
            Assert.True(r.Rising.Moment.Margin >= 0);
        }
    }

    [Fact]
    public void Sirius_rises_about_a_week_earlier_at_Elephantine_than_at_Memphis()
    {
        // Validation (secondary): the rising "observed at Cairo about 8 days after it is seen at Aswan" (Wikipedia,
        // Sothic cycle); roughly a day per degree of latitude in the Egyptology literature.
        var y0 = JulianYear(-1999);
        var c = new VisibilityConditions { ExtinctionV = 0.25 };
        var m = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), y0, Memphis, c).Rising!;
        var e = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), y0, Elephantine, c).Rising!;
        Log("Memphis", m);
        Log("Elephantine", e);
        double days = Math.Round(m.Moment.Time.Ut - e.Moment.Time.Ut);
        _out.WriteLine($"difference {days} days");
        Assert.InRange(days, 5, 9);
    }

    [Fact]
    public void Censorinus_heliacal_rising_of_139_CE()
    {
        // Validation: Censorinus (De die natali 21.10) puts a heliacal rising of Sirius on the Egyptian New Year of
        // 139 CE; astronomical computation gives 20 July 139 (Julian). Alexandria, k = 0.20–0.30.
        foreach (var k in new[] { 0.20, 0.30 })
        {
            var r = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), JulianYear(139), Alexandria, new VisibilityConditions { ExtinctionV = k });
            Log($"139 CE Alexandria k={k}", r.Rising);
            var d = Jul(r.Rising!.Moment.Time);
            Assert.Equal(7, d.Month);
            Assert.InRange(d.Day, 19, 23);
        }
    }

    [Fact]
    public void Planet_arcus_visionis_against_Ptolemy_and_Schoch()
    {
        // Validation: Ptolemy (Almagest XIII.7, Toomer 1984) and Schoch (1924, from Babylonian records) arcus visionis
        // values, as tabulated by Belokrylov, Belokrylov and Nickiforov (2011, Bulg. Astron. J. 16, Table 1):
        // Jupiter 10 (Schoch 7.4–9.3), Saturn 11 (10.5–13), Mars 11.5 (14.2–15.5), Venus 5 (5.2–5.8).
        // Alexandria, k = 0.20 (a clear sky, the value used there). Modern dates stand in for the ancient ones: the
        // arcus visionis is a property of the sky and the planet's brightness, not of the epoch.
        var c = new VisibilityConditions { ExtinctionV = 0.20 };
        HeliacalEvent First(Body b, int year) =>
            HeliacalPhysical.Find(HeliacalTarget.Of(b), SkyTime.FromCalendar(new CalendarDate(year, 1, 1)), Alexandria, c).Rising!;
        var jupiter = First(Body.Jupiter, 2025);
        var saturn = First(Body.Saturn, 2026);
        var mars = First(Body.Mars, 2026);
        var venus = HeliacalPhysical.Find(HeliacalTarget.Of(Body.Venus), SkyTime.FromCalendar(new CalendarDate(2026, 1, 1)), Alexandria, c);
        Log("Jupiter first morning", jupiter);
        Log("Saturn first morning", saturn);
        Log("Mars first morning", mars);
        foreach (var e in venus.Events) Log("Venus " + e.Kind, e);

        Assert.InRange(jupiter.ArcusVisionisDeg!.Value, 8.5, 11.5);  // Ptolemy 10
        Assert.InRange(saturn.ArcusVisionisDeg!.Value, 10.5, 14.5);  // Schoch 10.5–13, Ptolemy 11
        Assert.InRange(mars.ArcusVisionisDeg!.Value, 13.0, 15.5);    // Schoch 14.2–15.5 (Ptolemy 11.5)
        // Known deviation: the model wants 6.5–8.5° for Venus near inferior conjunction, 1.5–3° more than Ptolemy and
        // Schoch (documented in the research note).
        var vRise = venus.Rising!;
        Assert.InRange(vRise.ArcusVisionisDeg!.Value, 6.0, 9.0);
        // Inferior conjunction 2026 Oct 24: first morning sighting a few days later.
        Assert.InRange(vRise.Moment.Time.Ut, SkyTime.FromCalendar(new CalendarDate(2026, 10, 25)).Ut, SkyTime.FromCalendar(new CalendarDate(2026, 11, 5)).Ut);
    }

    [Fact]
    public void A_raised_skyline_and_poorer_eyes_delay_the_rising()
    {
        var y0 = JulianYear(-1999);
        var flat = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), y0, Memphis, new VisibilityConditions { ExtinctionV = 0.25 }).Rising!;
        // A 7° ridge to the east-south-east, where Sirius rises (azimuth ~110°); on a flat horizon it is first seen ~4° up.
        var ridge = HorizonProfile.Parse("0,0\n80,0\n90,7\n140,7\n150,0\n359,0");
        var hilly = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), y0, Memphis, new VisibilityConditions { ExtinctionV = 0.25, Horizon = ridge }).Rising!;
        var older = HeliacalPhysical.Find(HeliacalTarget.Of(Sirius), y0, Memphis, new VisibilityConditions { ExtinctionV = 0.25, ObserverAgeYears = 75, Snellen = 0.7 }).Rising!;
        Log("flat", flat);
        Log("ridge", hilly);
        Log("older eyes", older);
        Assert.True(hilly.Moment.ObjectAltDeg >= 7);
        Assert.InRange(hilly.Moment.Time.Ut - flat.Moment.Time.Ut, 1.5, 8);
        Assert.InRange(older.Moment.Time.Ut - flat.Moment.Time.Ut, 0.5, 6);
    }
}
