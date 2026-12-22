using Xunit;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// The curvigram's random-orientation test on each saved site's own skyline (review 2026-12-18 item 11): a sightline
/// takes the skyline of the saved site it was measured at (nearest within 15 m), else a stated fallback.
/// </summary>
public class CurvigramSiteSkylineTests
{
    // Two stations 111 m apart (0.001° of latitude): A under a high eastern ridge, B down in a hollow (10° all round).
    private static readonly HorizonProfile EastRidge = new(new[] { (0.0, 0.0), (45.0, 8.0), (90.0, 8.0), (135.0, 8.0), (180.0, 0.0), (270.0, 0.0) });
    private static readonly HorizonProfile Hollow = new(new[] { (0.0, 10.0), (90.0, 10.0), (180.0, 10.0), (270.0, 10.0) });

    private static SavedSite Site(string name, double lat, double lon, HorizonProfile? hp) => new()
    {
        Name = name, Latitude = lat, Longitude = lon, Horizon = hp?.ToText(), HorizonSource = hp is null ? null : "typed or pasted profile",
    };

    private static readonly SavedSite A = Site("Stone A", 52.0, -1.0, EastRidge);
    private static readonly SavedSite B = Site("Stone B", 52.001, -1.0, Hollow);
    private static readonly SavedSite C = Site("Cairn C", 52.1, -1.0, null);

    private static Measurement At(double lat, double lon, double az, double alt) =>
        Measurements.Reduce(new SkyTime(0), new GeoLocation(lat, lon, 100), "", az, alt, 1, 0.3, "manual");

    [Fact]
    public void Each_sightline_takes_the_skyline_of_the_site_it_was_measured_at()
    {
        var sites = new[] { A, B, C };
        var a = Curvigram.SiteSkyline(sites, 52.0, -1.0, NullFallback.OwnAltitude);
        Assert.NotNull(a.Skyline);
        Assert.Equal(8.0, a.Skyline!.AltitudeAt(90), 6);
        Assert.Equal("skyline of saved site \"Stone A\" (typed or pasted profile)", a.Note);

        // 10 m from B (inside 15 m): B's skyline, with the distance said.
        var b = Curvigram.SiteSkyline(sites, 52.001 + 10 / 111195.0, -1.0, NullFallback.OwnAltitude);
        Assert.Equal(10.0, b.Skyline!.AltitudeAt(270), 6);
        Assert.StartsWith("skyline of saved site \"Stone B\", 10 m away", b.Note);

        // 40 m from A and 71 m from B: neither, so the fallback, said per row.
        var none = Curvigram.SiteSkyline(sites, 52.0 + 40 / 111195.0, -1.0, NullFallback.OwnAltitude);
        Assert.Null(none.Skyline);
        Assert.Equal("no saved site within 15 m: its own altitude all round", none.Note);
        var level = Curvigram.SiteSkyline(sites, 52.0 + 40 / 111195.0, -1.0, NullFallback.Level);
        Assert.Same(Curvigram.LevelHorizon, level.Skyline);
        Assert.Equal("no saved site within 15 m: level horizon at 0°", level.Note);

        // At a saved site with no skyline, and a row with no position.
        Assert.Equal("saved site \"Cairn C\" has no skyline saved: its own altitude all round",
            Curvigram.SiteSkyline(sites, 52.1, -1.0, NullFallback.OwnAltitude).Note);
        Assert.Equal("no position recorded: level horizon at 0°", Curvigram.SiteSkyline(sites, null, null, NullFallback.Level).Note);
        Assert.Null(Curvigram.SiteSkyline(Array.Empty<SavedSite>(), 52, -1, NullFallback.OwnAltitude).Skyline);
    }

    [Fact]
    public void The_per_site_skyline_changes_the_null_distribution()
    {
        // Five sightlines at each station, facing the NE-SE arc at A (0.5° horizon) and the SW-NW arc at B (10°).
        var log = new List<Measurement>();
        foreach (double az in new[] { 60.0, 75, 90, 105, 120 }) log.Add(At(52.0, -1.0, az, 0.5));
        foreach (double az in new[] { 240.0, 255, 270, 285, 300 }) log.Add(At(52.001, -1.0, az, 10));
        var sites = new[] { A, B };

        // Per site: A's rows on the eastern ridge, B's in the hollow.
        var perSite = log.Select(m =>
        {
            var c = Curvigram.SiteSkyline(sites, m.LatitudeDeg, m.LongitudeDeg, NullFallback.OwnAltitude);
            return Curvigram.FromMeasurement(m, "s", c.Skyline) with { NullHorizonNote = c.Note };
        }).ToList();
        Assert.All(perSite.Take(5), o => Assert.Contains("Stone A", o.NullHorizonNote));
        Assert.All(perSite.Skip(5), o => Assert.Contains("Stone B", o.NullHorizonNote));

        // What the card did before: the current site's (A's) skyline for structures within 0.01° of it, i.e. all ten.
        var currentOnly = log.Select(m => Curvigram.FromMeasurement(m, "s", EastRidge)).ToList();

        // A B-sightline turned to face south: on its own site's skyline it sees 10°, on A's it would see 0°.
        var b0 = perSite[5];
        double decOwn = Curvigram.AtAzimuth(b0, 180).DeclinationDeg, decA = Curvigram.AtAzimuth(currentOnly[5], 180).DeclinationDeg;
        Assert.Equal(Curvigram.SightlineDeclination(180, 10, 52.001), decOwn, 9);
        Assert.Equal(Curvigram.SightlineDeclination(180, 0, 52.001), decA, 9);
        Assert.True(decOwn - decA > 9, $"south at 10° vs 0°: {decOwn:F2} vs {decA:F2}");

        // The observed curves are the same (each sightline keeps its own altitude); the random runs are not.
        var opts = new CurvigramOptions(400, 7);
        var t1 = Curvigram.Test(perSite, opts);
        var t2 = Curvigram.Test(currentOnly, opts);
        Assert.Equal(Curvigram.Curve(perSite).Observed, Curvigram.Curve(currentOnly).Observed);
        double Mean(CurvigramResult r) => r.X.Zip(r.NullMean!, (x, y) => x * y).Sum() / r.NullMean!.Sum();
        double m1 = Mean(t1), m2 = Mean(t2);
        // Half the structures see 10° all round instead of A's eastern ridge: their random declinations move north.
        Assert.True(m1 - m2 > 1.5, $"null mean δ per site {m1:F2}°, A's skyline for all {m2:F2}°");

        // The table says which horizon each row's random azimuths used.
        var rows = perSite.Select(o => new CurvigramRow(o, Curvigram.Reduce(o), null, double.NaN)).ToList();
        string text = Curvigram.TableText(rows, t1, Array.Empty<string>());
        Assert.Contains("\ttest_horizon", text);
        Assert.Contains("\tskyline of saved site \"Stone B\"", text);
    }
}
