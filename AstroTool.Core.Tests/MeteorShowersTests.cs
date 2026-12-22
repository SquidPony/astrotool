using AstroTool.Core.Sky;
using CosineKitty;
using Xunit;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Tests;

/// <summary>
/// Meteor shower peaks from the solar longitude. References: the IMO 2026 Meteor Shower Calendar (J. Rendtel, ed., IMO
/// INFO(3-25)) converts its own λ☉ (J2000) to UT for 2026: Lyrids λ 32.32 on April 22 19h40m, Perseids λ 140.0–140.1 on
/// August 13 02h–04h, Leonids λ 235.27 on November 17 23h45m, Geminids λ 262.2 on December 14 14h. The app finds those
/// instants with its own Sun ephemeris; they should agree to well under an hour (the Sun moves 0.01° in 15 min).
/// </summary>
public class MeteorShowersTests
{
    private static readonly GeoLocation Greenwich = new(51.4769, -0.0005, 46);
    private static SkyTime Utc(int y, int m, int d, int h = 0, int min = 0) => new DateTime(y, m, d, h, min, 0, DateTimeKind.Utc);
    private static MeteorShower Shower(string code) => MeteorShowers.All.Single(s => s.Code == code);

    [Theory]
    [InlineData("LYR", 2026, 4, 22, 19, 40)]
    [InlineData("PER", 2026, 8, 13, 2, 0)]
    [InlineData("LEO", 2026, 11, 17, 23, 45)]
    [InlineData("GEM", 2026, 12, 14, 14, 0)]
    public void Peak_from_solar_longitude_matches_the_IMO_2026_times(string code, int y, int m, int d, int h, int min)
    {
        var peak = MeteorShowers.PeakTime(Shower(code), y)!.Value;
        Assert.InRange((peak - Utc(y, m, d, h, min)) * 24, -1.0, 1.0);
        Assert.InRange(MeteorShowers.SolarLongitudeJ2000(peak), Shower(code).PeakSolarLongitude - 1e-5, Shower(code).PeakSolarLongitude + 1e-5);
    }

    [Theory]
    [InlineData(2024)]
    [InlineData(2025)]
    [InlineData(2027)]
    public void Perseids_peak_on_12_or_13_August_and_Geminids_on_13_or_14_December(int year)
    {
        var per = MeteorShowers.PeakTime(Shower("PER"), year)!.Value.Utc!.Value;
        Assert.Equal(8, per.Month);
        Assert.InRange(per.Day, 12, 13);
        var gem = MeteorShowers.PeakTime(Shower("GEM"), year)!.Value.Utc!.Value;
        Assert.Equal(12, gem.Month);
        Assert.InRange(gem.Day, 13, 14);
    }

    [Fact]
    public void Solar_longitude_is_on_the_J2000_ecliptic()
    {
        // At the 2026 March equinox the Sun's longitude of date is 0; on the J2000 ecliptic it is short of 360° by the
        // precession since 2000 (50.29″ a year × 26.2 years = 0.366°), give or take nutation (under 0.005°).
        var eq = SkyTime.FromAstro(AE.Seasons(2026).mar_equinox);
        Assert.InRange(MeteorShowers.SolarLongitudeJ2000(eq), 360 - 0.366 - 0.01, 360 - 0.366 + 0.01);
    }

    [Fact]
    public void Nothing_is_produced_for_500_BCE()
    {
        // Astronomical year -499 = 500 BCE: the Perseid season and a whole year.
        var aug = SkyTime.FromCalendar(new CalendarDate(-499, 7, 20, Calendar: CalendarKind.Julian));
        var events = EventEngine.Find(aug, aug.AddDays(30), Greenwich, includePlanets: false);
        Assert.DoesNotContain(events, e => e.Category == SkyEventCategory.Meteors);
        Assert.Empty(MeteorShowers.Peaks(aug.AddDays(-200), aug.AddDays(200), Greenwich));
        Assert.Null(MeteorShowers.PeakTime(Shower("PER"), -499));
        Assert.Contains("not modelled", MeteorShowers.NotModelledNote(aug, aug.AddDays(30)));
        Assert.Null(MeteorShowers.NotModelledNote(Utc(2026, 8, 1), Utc(2026, 9, 1)));
    }

    [Fact]
    public void The_window_is_1800_to_2200()
    {
        Assert.Null(MeteorShowers.PeakTime(Shower("GEM"), 1799));
        Assert.NotNull(MeteorShowers.PeakTime(Shower("GEM"), 1800));
        Assert.NotNull(MeteorShowers.PeakTime(Shower("GEM"), 2200));
        Assert.Null(MeteorShowers.PeakTime(Shower("GEM"), 2201));
        // The J2000 λ☉ is fixed among the stars, so over two centuries the calendar date moves with precession: the
        // Perseids peaked about 10 August in 1800 (the "tears of St Lawrence", 10 August) and will about 15 August in 2200.
        var y1800 = MeteorShowers.Peaks(Utc(1800, 1, 1), Utc(1801, 1, 1), Greenwich);
        Assert.Equal(new DateTime(1800, 8, 10), y1800.Single(p => p.Shower.Code == "PER").Peak.Utc!.Value.Date);
        Assert.Equal(new DateTime(2200, 8, 15), MeteorShowers.PeakTime(Shower("PER"), 2200)!.Value.Utc!.Value.Date);
        // The Quadrantids fell on 31 December 1799 and 1 January 1801: none in 1800, and none listed twice.
        Assert.Null(MeteorShowers.PeakTime(Shower("QUA"), 1800));
        var decade = MeteorShowers.Peaks(Utc(1800, 1, 1), Utc(1810, 1, 1), Greenwich);
        Assert.Equal(decade.Count, decade.Select(p => (p.Shower.Code, Math.Round(p.Peak.Ut))).Distinct().Count());
        Assert.InRange(decade.Count(p => p.Shower.Code == "QUA"), 9, 10);
    }

    [Fact]
    public void Perseids_2026_at_Greenwich_are_listed_with_the_radiant_high_and_the_Moon_new()
    {
        var ev = EventEngine.Find(Utc(2026, 8, 1), Utc(2026, 8, 31), Greenwich, includePlanets: false);
        var per = Assert.Single(ev, e => e.Kind == SkyEventKind.MeteorShowerPeak && e.Title == "Perseids peak");
        Assert.Equal(SkyEventCategory.Meteors, per.Category);
        Assert.Equal("meteors.meteorshowerpeak", per.AlertKey);
        Assert.Equal("", per.BodyId);
        Assert.Contains("ZHR 100", per.Detail);
        Assert.Contains("109P/Swift-Tuttle", per.Detail);
        Assert.Contains("active about 17 Jul–24 Aug", per.Detail);

        var p = MeteorShowers.Peaks(Utc(2026, 8, 1), Utc(2026, 8, 31), Greenwich).Single(x => x.Shower.Code == "PER");
        Assert.Equal(ShowerDarkness.AstronomicalDawn, p.Darkness);
        Assert.Equal(p.SeeAt, per.SeeAt);
        Assert.InRange(Math.Abs(p.SeeAt - p.Peak), 0, 0.5);           // the nearest dawn is within half a day
        Assert.InRange(p.SunAltitudeDeg, -18.2, -17.8);
        Assert.InRange(p.RadiantAltitudeDeg, 55, 80);                // the Perseid radiant is high before dawn in England
        Assert.InRange(p.MoonLitFraction, 0, 0.05);                  // New Moon on 12 August 2026 (the solar eclipse)
    }

    [Fact]
    public void Quadrantid_radiant_is_below_the_horizon_from_the_far_south()
    {
        var p = MeteorShowers.Peaks(Utc(2026, 12, 20), Utc(2027, 1, 20), new GeoLocation(-45, 170, 0)).Single(x => x.Shower.Code == "QUA");
        Assert.True(p.RadiantAltitudeDeg < 0, p.RadiantAltitudeDeg.ToString());
        Assert.Contains("radiant below the horizon", MeteorShowers.ToEvent(p).Detail);
    }

    [Fact]
    public void Where_it_never_gets_dark_the_figures_are_for_the_Suns_lowest_point()
    {
        // Tromsø in mid-August: the Sun goes only about 10° below the horizon.
        var tromso = MeteorShowers.Peaks(Utc(2026, 8, 1), Utc(2026, 8, 31), new GeoLocation(69.65, 18.96, 0)).Single(x => x.Shower.Code == "PER");
        Assert.Equal(ShowerDarkness.NoFullDarkness, tromso.Darkness);
        Assert.InRange(tromso.SunAltitudeDeg, -18, -0.9);
        Assert.StartsWith("No full darkness", MeteorShowers.ToEvent(tromso).Detail!.Split(". ")[1]);
        // Svalbard at the Eta Aquariids: midnight Sun.
        var svalbard = MeteorShowers.Peaks(Utc(2026, 5, 1), Utc(2026, 5, 31), new GeoLocation(78.22, 15.65, 0)).Single(x => x.Shower.Code == "ETA");
        Assert.Equal(ShowerDarkness.SunUpAllNight, svalbard.Darkness);
        // Near the North Pole at the Geminids: dark all day, figures at the peak itself.
        var pole = MeteorShowers.Peaks(Utc(2026, 12, 1), Utc(2026, 12, 31), new GeoLocation(89.5, 0, 0)).Single(x => x.Shower.Code == "GEM");
        Assert.Equal(ShowerDarkness.DarkAllDay, pole.Darkness);
        Assert.Equal(pole.Peak, pole.SeeAt);
    }

    [Fact]
    public void Table_is_sane()
    {
        Assert.Equal(MeteorShowers.All.Count, MeteorShowers.All.Select(s => s.Code).Distinct().Count());
        foreach (var s in MeteorShowers.All)
        {
            Assert.InRange(s.PeakSolarLongitude, 0, 360);
            Assert.InRange(s.RadiantRaDeg, 0, 360);
            Assert.InRange(s.RadiantDecDeg, -90, 90);
            Assert.True(s.ActiveDaysBefore >= 1 && s.ActiveDaysAfter >= 1, s.Code);
            Assert.InRange(s.SpeedKmS, 11, 72);
            Assert.True(s.Zhr > 0, s.Code);
        }
    }
}
