using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Rise/transit/set references from JPL Horizons (fetched 2026-12-03): observer 40.7128 N, 74.0060 W, 10 m,
/// R_T_S_ONLY='TVH' (refracted true visual horizon), 1-minute step. Each row is the 1-minute step next to the
/// crossing, on either side (its 21:30 sunset row already has the Sun's refracted centre at -0.386 deg, past the
/// -0.267 deg upper-limb point; its 06:42 moonrise row is still just below), so the true instant is within 60 s.
/// </summary>
public class EventEngineJplTests
{
    private static readonly GeoLocation Nyc = new(40.7128, -74.0060, 10);
    private static readonly DateTime Start = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);
    private static readonly List<SkyEvent> Events = EventEngine.Find(Start, Start.AddDays(2), Nyc);

    [Theory]
    [InlineData("sun", SkyEventKind.Rise, "2026-12-03T12:03")]
    [InlineData("sun", SkyEventKind.Culmination, "2026-12-03T16:46")]
    [InlineData("sun", SkyEventKind.Set, "2026-12-03T21:30")]
    [InlineData("sun", SkyEventKind.Rise, "2026-12-04T12:04")]
    [InlineData("sun", SkyEventKind.Set, "2026-12-04T21:30")]
    [InlineData("moon", SkyEventKind.Rise, "2026-12-03T06:42")]
    [InlineData("moon", SkyEventKind.Culmination, "2026-12-03T12:34")]
    [InlineData("moon", SkyEventKind.Set, "2026-12-03T18:16")]
    [InlineData("moon", SkyEventKind.Rise, "2026-12-04T07:48")]
    [InlineData("moon", SkyEventKind.Culmination, "2026-12-04T13:18")]
    [InlineData("moon", SkyEventKind.Set, "2026-12-04T18:39")]
    public void Matches_JPL_minute_row(string bodyId, SkyEventKind kind, string jplMinute)
    {
        var row = DateTime.SpecifyKind(DateTime.Parse(jplMinute), DateTimeKind.Utc);
        var expected = row;
        var match = Events.Where(e => e.BodyId == bodyId && e.Kind == kind)
            .OrderBy(e => Math.Abs((e.Time - expected) * 86400)).FirstOrDefault();
        Assert.NotNull(match);
        // 60 s reference resolution + 30 s for Astronomy Engine vs JPL model differences (refraction, limb).
        Assert.InRange((match!.Time - expected) * 86400, -90, 90);
    }

    [Fact]
    public void Events_are_sorted_and_inside_the_window()
    {
        Assert.All(Events, e => Assert.InRange(e.Time.Ut, ((SkyTime)Start).Ut, ((SkyTime)Start.AddDays(2)).Ut));
        Assert.Equal(Events.OrderBy(e => e.Time).Select(e => e.Time), Events.Select(e => e.Time));
    }

    [Fact]
    public void One_sunrise_one_sunset_one_solar_noon_per_day()
    {
        Assert.Equal(2, Events.Count(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Rise));
        Assert.Equal(2, Events.Count(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Set));
        Assert.Equal(2, Events.Count(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Culmination));
    }

    [Fact]
    public void Twilight_is_ordered_astronomical_nautical_civil_before_sunrise()
    {
        var day = Events.Where(e => e.Time.Utc!.Value.Date == Start.Date).ToList();
        SkyTime T(SkyEventKind k) => day.Single(e => e.Kind == k).Time;
        var sunrise = day.Single(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Rise).Time;
        Assert.True(T(SkyEventKind.AstronomicalDawn) < T(SkyEventKind.NauticalDawn));
        Assert.True(T(SkyEventKind.NauticalDawn) < T(SkyEventKind.CivilDawn));
        Assert.True(T(SkyEventKind.CivilDawn) < sunrise);
    }

    [Fact]
    public void A_month_has_each_moon_phase_and_seasons_land_in_the_right_month()
    {
        var month = EventEngine.Find(Start, Start.AddDays(31), Nyc, includePlanets: false);
        foreach (var k in new[] { SkyEventKind.NewMoon, SkyEventKind.FirstQuarter, SkyEventKind.FullMoon, SkyEventKind.LastQuarter })
            Assert.Contains(month, e => e.Kind == k);
        var solstice = Assert.Single(month, e => e.Kind == SkyEventKind.DecemberSolstice);
        Assert.Equal(12, solstice.Time.Utc!.Value.Month);
        Assert.InRange(solstice.Time.Utc!.Value.Day, 20, 22);
        Assert.Equal("sun.rise", Events.First(e => e.BodyId == "sun" && e.Kind == SkyEventKind.Rise).AlertKey);
        Assert.Equal("phase.fullmoon", month.First(e => e.Kind == SkyEventKind.FullMoon).AlertKey);
    }
}
