using System.Globalization;
using AstroTool.Core.Sky;
using Xunit;
using Xunit.Abstractions;

namespace AstroTool.Core.Tests;

/// <summary>
/// The date-range warning (DECISIONS.md 2026-12-10 "Date-range warning and the ΔT uncertainty shown to the user",
/// "Source check of from-memory values", and the DE441 fit to 9999 BCE – 9999 CE).
/// </summary>
public class DateReliabilityTests(ITestOutputHelper output)
{
    private const DeltaTModel Smh = DeltaTModel.StephensonMorrisonHohenkerk;

    [Theory]
    [InlineData(2026, DateReliabilityLevel.Ok)]
    [InlineData(0, DateReliabilityLevel.Ok)]
    [InlineData(-1000, DateReliabilityLevel.Ok)]
    [InlineData(-1100, DateReliabilityLevel.Ok)]
    [InlineData(-1150, DateReliabilityLevel.Caution)]   // the caution starts about 1130 BCE (σ crosses 900 s)
    [InlineData(-1500, DateReliabilityLevel.Caution)]
    [InlineData(-3000, DateReliabilityLevel.Caution)]
    [InlineData(-9500, DateReliabilityLevel.Caution)]
    [InlineData(-9998, DateReliabilityLevel.Caution)]   // 9999 BCE: still inside the DE441 fit
    [InlineData(-9999, DateReliabilityLevel.Outside)]
    [InlineData(2600, DateReliabilityLevel.Ok)]
    [InlineData(2700, DateReliabilityLevel.Caution)]
    [InlineData(3000, DateReliabilityLevel.Caution)]
    [InlineData(9999, DateReliabilityLevel.Caution)]
    [InlineData(10000, DateReliabilityLevel.Outside)]
    public void Levels_by_year(int year, DateReliabilityLevel level) =>
        Assert.Equal(level, DateReliability.Describe(year, Smh).Level);

    [Fact]
    public void The_caution_starts_once_on_each_side()
    {
        // σ crosses 900 s once going back (near 1130 BCE) and once going forward (2600–2700 CE).
        int firstOkBack = Enumerable.Range(0, 3000).Select(k => -k).First(y => DateReliability.Describe(y, Smh).Level != DateReliabilityLevel.Ok);
        int firstForward = Enumerable.Range(2000, 2000).First(y => DateReliability.Describe(y, Smh).Level != DateReliabilityLevel.Ok);
        output.WriteLine($"caution from {firstOkBack} and {firstForward}");
        Assert.InRange(firstOkBack, -1140, -1125);
        Assert.InRange(firstForward, 2600, 2700);
        Assert.All(Enumerable.Range(-9998, 9998 + firstOkBack + 1), y => Assert.NotEqual(DateReliabilityLevel.Ok, DateReliability.Describe(y, Smh).Level));
    }

    [Fact]
    public void An_instant_is_rated_by_the_calendar_year_shown()
    {
        // 9999 BCE is astronomical −9998, the first year of the fit; 10000 BCE is outside.
        var lastInside = SkyTime.FromCalendar(new CalendarDate(-9998, 1, 1, 0, 0, 1));
        var firstOutside = SkyTime.FromCalendar(new CalendarDate(-9999, 12, 31, 23, 59, 0));
        Assert.Equal(DateReliabilityLevel.Caution, DateReliability.Describe(lastInside, Smh).Level);
        Assert.Equal(DateReliabilityLevel.Outside, DateReliability.Describe(firstOutside, Smh).Level);
        Assert.Equal(DateReliabilityLevel.Ok, DateReliability.Describe(SkyTime.FromUtc(new DateTime(2026, 12, 11, 0, 0, 0, DateTimeKind.Utc)), Smh).Level);
    }

    [Fact]
    public void Edges_of_the_fit_quote_the_eras_accuracy()
    {
        var first = DateReliability.Describe(-9998, Smh);
        Assert.Contains(first.Details, d => d.Contains("Moon 2.4′") && d.Contains("Jupiter and Saturn 4.8′"));
        var late = DateReliability.Describe(9000, Smh);
        Assert.Contains(late.Details, d => d.Contains("Moon 0.4′") && d.Contains("Jupiter and Saturn 1.5′"));
        Assert.Equal("9999 BCE – 9999 CE", DateReliability.SpanText);
        Assert.Contains("before 9999 BCE", DateReliability.Describe(-9999, Smh).Message);
        Assert.Contains("10000 CE is after 9999 CE", DateReliability.Describe(10000, Smh).Message);
    }

    [Fact]
    public void Rotation_and_Moon_follow_sigma()
    {
        var d = DateReliability.Describe(-3000, Smh);
        double h = d.DeltaTSigmaSeconds / 3600;
        Assert.Equal(h * 15.041, d.RotationDeg, 9);
        Assert.Equal(h * 0.549, d.MoonDeg, 9);
        output.WriteLine($"−3000: σ {d.DeltaTSigmaSeconds:F0} s, rotation {d.RotationDeg:F2}°, Moon {d.MoonDeg:F3}°");
        Assert.InRange(d.DeltaTSigmaSeconds, 8970, 8985);   // Huber at 3001 BCE (mid-year)
        Assert.InRange(d.RotationDeg, 37.4, 37.6);
        Assert.InRange(d.MoonDeg, 1.36, 1.38);
    }

    [Fact]
    public void Years_print_as_BCE_and_numbers_are_invariant_under_a_comma_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var d = DateReliability.Describe(-3000, Smh);
            Assert.Contains("3001 BCE", d.Message);
            Assert.Equal("ΔT ± 2.5 h", d.Badge);
            string all = d.Message + string.Join(" ", d.Details);
            Assert.Contains("2.5 h", all);
            Assert.DoesNotContain("2,5", all);
            Assert.Contains("0.2′", all);          // Moon's accuracy for the era
            Assert.Contains("± 37°", all);         // rotation, whole degrees from 10° up
            Assert.Contains("± 1.4°", all);        // the Moon's place
            Assert.Contains("2.6 Moon widths", all);
            Assert.Equal("2.3 h", DateReliability.Span(8400));
            Assert.Equal("0.05 s", DateReliability.Span(0.05));
        }
        finally { CultureInfo.CurrentCulture = saved; }
    }

    [Fact]
    public void Half_a_day_or_more_gives_no_time_of_day_and_no_rotation()
    {
        var far = DateReliability.Describe(-7000, Smh);
        Assert.True(far.DeltaTSigmaSeconds >= 12 * 3600);
        Assert.Contains(far.Details, x => x.Contains("time of day") && x.Contains("not known"));
        Assert.DoesNotContain(far.Details, x => x.Contains("Earth turns"));
        var nearer = DateReliability.Describe(-5000, Smh);   // 7.1 h
        Assert.True(nearer.DeltaTSigmaSeconds < 12 * 3600);
        Assert.Contains(nearer.Details, x => x.Contains("Earth turns"));
        Assert.DoesNotContain(nearer.Details, x => x.Contains("not known"));
    }

    [Fact]
    public void No_Pluto_caveat_while_it_is_null()
    {
        Assert.Null(DateReliability.PlutoCaveat);
        foreach (int y in new[] { -9000, -3000, 0, 1, 2026 })
            Assert.DoesNotContain(DateReliability.Describe(y, Smh).Details, x => x.Contains("Pluto"));
    }

    [Fact]
    public void Ok_dates_have_no_badge_or_message_but_details()
    {
        var d = DateReliability.Describe(2026, Smh);
        Assert.Equal(DateReliabilityLevel.Ok, d.Level);
        Assert.Equal("", d.Badge);
        Assert.Equal("", d.Message);
        Assert.NotEmpty(d.Details);
        Assert.Contains(d.Details, x => x.Contains("worst case against JPL's DE441"));
    }

    [Fact]
    public void Not_a_number_does_not_throw()
    {
        var d = DateReliability.Describe(new SkyTime(double.NaN));
        Assert.NotNull(d);
        Assert.NotNull(DateReliability.Describe(new SkyTime(double.NaN), DeltaTModel.EspenakMeeus));
    }

    [Theory]
    [InlineData(0.05, "0.05 s")]
    [InlineData(40, "40 s")]
    [InlineData(1500, "25 min")]
    [InlineData(8400, "2.3 h")]
    [InlineData(100000, "1.2 days")]
    [InlineData(double.NaN, "?")]
    public void Span_text(double seconds, string text) => Assert.Equal(text, DateReliability.Span(seconds));
}
