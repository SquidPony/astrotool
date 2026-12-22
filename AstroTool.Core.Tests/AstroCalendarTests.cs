using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>Julian-day reference values from Meeus, Astronomical Algorithms (2nd ed.), ch. 7.</summary>
public class AstroCalendarTests
{
    [Theory]
    [InlineData(2000, 1, 1.5, CalendarKind.Auto, 2451545.0)]
    [InlineData(1999, 1, 1.0, CalendarKind.Auto, 2451179.5)]
    [InlineData(1987, 6, 19.5, CalendarKind.Auto, 2446966.0)]
    [InlineData(1600, 1, 1.0, CalendarKind.Auto, 2305447.5)]
    [InlineData(1582, 10, 15.0, CalendarKind.Auto, 2299160.5)]
    [InlineData(1582, 10, 4.0, CalendarKind.Auto, 2299159.5)]
    [InlineData(837, 4, 10.3, CalendarKind.Auto, 2026871.8)]
    [InlineData(-123, 12, 31.0, CalendarKind.Auto, 1676496.5)]
    [InlineData(-1000, 7, 12.5, CalendarKind.Auto, 1356001.0)]
    [InlineData(-1000, 2, 29.0, CalendarKind.Auto, 1355866.5)]
    [InlineData(-1001, 8, 17.9, CalendarKind.Auto, 1355671.4)]
    [InlineData(-4712, 1, 1.5, CalendarKind.Auto, 0.0)]
    [InlineData(333, 1, 27.5, CalendarKind.Julian, 1842713.0)]
    public void Matches_Meeus_table(int year, int month, double day, CalendarKind cal, double jd)
    {
        int d = (int)day;
        double h = (day - d) * 24;
        var date = new CalendarDate(year, month, d, (int)h, (int)Math.Round((h - (int)h) * 60), 0, cal);
        Assert.Equal(jd, AstroCalendar.JulianDay(date), 6);
        var back = AstroCalendar.FromJulianDay(jd, cal);
        Assert.Equal((year, month, d), (back.Year, back.Month, back.Day));
    }

    [Theory]
    [InlineData(-9999)]
    [InlineData(-5000)]
    [InlineData(-2500)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(1582)]
    [InlineData(2026)]
    [InlineData(9999)]
    public void Round_trips_every_day_of_a_year_in_both_calendars(int year)
    {
        foreach (var cal in new[] { CalendarKind.Julian, CalendarKind.Gregorian })
        {
            double jd0 = AstroCalendar.JulianDay(new CalendarDate(year, 1, 1, 0, 0, 0, cal));
            for (int i = 0; i < 366; i++)
            {
                var d = AstroCalendar.FromJulianDay(jd0 + i + 0.25, cal);
                Assert.Equal(jd0 + i + 0.25, AstroCalendar.JulianDay(d with { Calendar = cal }), 6);
                Assert.Equal(6, d.Hour);
            }
        }
    }

    [Fact]
    public void Ut_days_agree_with_Astronomy_Engine_for_modern_dates()
    {
        var utc = new DateTime(2026, 12, 3, 6, 43, 12, DateTimeKind.Utc);
        Assert.Equal(AstroCalendar.UtDays(utc), AstroCalendar.UtDays(new CalendarDate(2026, 12, 3, 6, 43, 12)), 9);
        Assert.Equal(utc, AstroCalendar.ToDateTime(AstroCalendar.UtDays(utc)));
        Assert.Null(AstroCalendar.ToDateTime(AstroCalendar.UtDays(new CalendarDate(-2500, 6, 21))));
    }

    [Fact]
    public void Labels_and_delta_t()
    {
        Assert.Equal("2026", AstroCalendar.YearText(2026));
        Assert.Equal("1 BCE", AstroCalendar.YearText(0));
        Assert.Equal("2500 BCE", AstroCalendar.YearText(-2499));
        Assert.Equal("Thu", AstroCalendar.WeekdayText(2461377.5)); // 2026-12-03
        double utAncient = AstroCalendar.UtDays(new CalendarDate(-1999, 6, 21, 0, 0, 0, CalendarKind.Julian));
        Assert.InRange(AstroCalendar.DeltaTSeconds(utAncient), 40000, 60000); // ~13-14 h around 2000 BCE
        Assert.InRange(AstroCalendar.DeltaTSigmaSeconds(utAncient), 700, 1500);
        Assert.InRange(AstroCalendar.DeltaTSeconds(AstroCalendar.UtDays(new DateTime(2026, 1, 1))), 60, 80);
    }
}
