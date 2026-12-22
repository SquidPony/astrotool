using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>SkyTime's text form never shows a 60th second (found 2026-12-18: "12:16:60Z").</summary>
public class SkyTimeTextTests
{
    [Fact]
    public void Seconds_that_round_up_carry_into_the_minute()
    {
        var t = SkyTime.Parse("2026-12-18T12:16:00Z");
        var almost = new SkyTime(t.Ut - 0.4 / 86400.0); // 12:15:59.6
        Assert.Equal("2026-12-18T12:16:00Z", almost.ToString());
    }

    [Fact]
    public void No_time_in_a_day_prints_sixty_seconds()
    {
        var day = SkyTime.Parse("2026-12-31T00:00:00Z").Ut;
        for (int i = 0; i < 86400 * 4; i++)
        {
            string s = new SkyTime(day + i / (4.0 * 86400.0) + 0.37 / 86400.0).ToString();
            Assert.DoesNotContain(":60Z", s);
        }
    }
}
