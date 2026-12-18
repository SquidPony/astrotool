using System.Text.Json;
using AstroTool.Core.Sky;
using Xunit;

namespace AstroTool.Core.Tests;

/// <summary>
/// Horizon profiles with several sources (feature-gaps 2026-12 item 12): measured points overriding a base inside their
/// azimuth span with a blend outside it, the ± in force at each azimuth, the stored form (and old single-source data
/// still loading), and the DEM-derived ± (atan of the vertical error over the skyline distance). Constructed cases only.
/// </summary>
public class HorizonSourcesTests
{
    private const double Tol = 1e-9;

    // A level base at 0° (no ± stated) and a measured span 80°–100° rising to 3°.
    private static HorizonLayer FlatBase(string label = "terrain model: test") =>
        HorizonLayer.Create(HorizonSourceKind.Terrain, label, new[] { new HorizonPoint(0, 0), new HorizonPoint(120, 0), new HorizonPoint(240, 0) });

    private static HorizonLayer Span8090100(double? layerErr = 0.2) =>
        HorizonLayer.Create(HorizonSourceKind.Measured, "measured with theodolite",
            new[] { new HorizonPoint(80, 2, 0.1), new HorizonPoint(90, 3), new HorizonPoint(100, 2) }, layerErr, autoRange: true);

    [Fact]
    public void OldSingleSourceTextLoadsAsOneSourceWithoutAnError()
    {
        const string old = "0,1\n90,2\n180,0\n270,3";
        var p = HorizonProfile.Parse(old).WithSource("typed or pasted profile");
        Assert.Single(p.Layers);
        Assert.Equal(HorizonSourceKind.Typed, p.Layers[0].Kind);
        Assert.Equal("typed or pasted profile", p.Source);
        Assert.True(p.Layers[0].AllRound);
        Assert.Null(p.UncertaintyAt(45));
        Assert.Equal(1.5, p.AltitudeAt(45), Tol);
        Assert.False(p.HasSourceDetail);
        Assert.Equal(p.ToText(), p.ToStorageText());
        Assert.Equal(new[] { new HorizonSpan(0, 360, 0) }, p.Spans());
        Assert.Null(p.SampledUncertainty());
    }

    [Fact]
    public void OldSavedSiteJsonStillGivesItsProfileAndSource()
    {
        // A site as saved before sources existed (SiteStore: System.Text.Json, Web defaults).
        const string json = "{\"id\":\"0123456789abcdef0123456789abcdef\",\"name\":\"Old\",\"latitude\":51,\"longitude\":-1.8,\"heightM\":100," +
                            "\"horizon\":\"0,0.5\\n90,1\\n180,0.25\\n270,0\",\"horizonSource\":\"terrain model: AWS Terrain Tiles\"}";
        var site = JsonSerializer.Deserialize<SavedSite>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var p = site.Profile()!;
        Assert.Equal("terrain model: AWS Terrain Tiles", p.Source);
        Assert.Single(p.Layers);
        Assert.Equal(HorizonSourceKind.Terrain, p.Layers[0].Kind);
        Assert.Equal(0.75, p.AltitudeAt(45), Tol);
        Assert.Null(p.UncertaintyAt(45));
    }

    [Fact]
    public void MeasuredPointsOverrideTheBaseInsideTheirSpan()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() });
        Assert.Equal(80, p.Layers[1].FromAz);
        Assert.Equal(100, p.Layers[1].ToAz);
        Assert.Equal(3, p.AltitudeAt(90), Tol);
        Assert.Equal(2.5, p.AltitudeAt(85), Tol);
        Assert.Equal(0, p.AltitudeAt(200), Tol);
        Assert.Equal(1, p.LayerAt(90));
        Assert.Equal(0, p.LayerAt(200));
    }

    [Fact]
    public void TheEdgeBlendsLinearlyIntoTheBaseOutsideTheSpan()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() }, blendDeg: 1);
        // Half way through the 1° blend: half the edge's 2° over a level base.
        Assert.Equal(1.0, p.AltitudeAt(100.5), Tol);
        Assert.Equal(1.0, p.AltitudeAt(79.5), Tol);
        Assert.Equal(0.5, p.AltitudeAt(100.75), Tol);
        Assert.Equal(0, p.AltitudeAt(101), Tol);
        Assert.Equal(0, p.AltitudeAt(78.9), Tol);
        // No blend: a step at the edge.
        var step = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() }, blendDeg: 0);
        Assert.Equal(2, step.AltitudeAt(100), Tol);
        Assert.Equal(0, step.AltitudeAt(100.5), 1e-6);
    }

    [Fact]
    public void TheErrorInForceIsThatOfTheSourceThere()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100(layerErr: 0.2) });
        // 80° states its own 0.1°; 90° and 100° take the layer's 0.2°; between two points the larger.
        Assert.Equal(0.1, p.UncertaintyAt(80)!.Value, Tol);
        Assert.Equal(0.2, p.UncertaintyAt(85)!.Value, Tol);
        Assert.Equal(0.2, p.UncertaintyAt(95)!.Value, Tol);
        // Outside: the base states none; in the blend zone the measured edge's ± is kept.
        Assert.Null(p.UncertaintyAt(200));
        Assert.Equal(0.2, p.UncertaintyAt(100.5)!.Value, Tol);
        var r = p.At(90);
        Assert.Equal(3, r.Alt, Tol);
        Assert.Equal(0.2, r.Err!.Value, Tol);
        Assert.Equal("measured with theodolite", r.Source);
        Assert.Equal("terrain model: test", p.At(200).Source);
    }

    [Fact]
    public void ALaterSourceWinsWhereSpansOverlap()
    {
        var second = HorizonLayer.Create(HorizonSourceKind.Measured, "measured with clinometer",
            new[] { new HorizonPoint(95, 5), new HorizonPoint(110, 5) }, 0.5, autoRange: true);
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100(), second }, blendDeg: 0);
        Assert.Equal(5, p.AltitudeAt(97), Tol);
        Assert.Equal(0.5, p.UncertaintyAt(97)!.Value, Tol);
        Assert.Equal(2.5, p.AltitudeAt(85), Tol);
        Assert.Equal(new[] { new HorizonSpan(80, 95, 1), new HorizonSpan(95, 110, 2), new HorizonSpan(110, 80, 0) }, p.Spans());
    }

    [Fact]
    public void ASpanCanPassNorth()
    {
        var m = HorizonLayer.Create(HorizonSourceKind.Measured, "measured with phone",
            new[] { new HorizonPoint(350, 1), new HorizonPoint(0, 2), new HorizonPoint(10, 1) }, 0.5, autoRange: true);
        Assert.Equal(350, m.FromAz);
        Assert.Equal(10, m.ToAz);
        Assert.True(m.Covers(355));
        Assert.True(m.Covers(5));
        Assert.False(m.Covers(20));
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), m }, blendDeg: 0);
        Assert.Equal(1.5, p.AltitudeAt(355), Tol);
        Assert.Equal(1.5, p.AltitudeAt(5), Tol);
        Assert.Equal(0, p.AltitudeAt(180), Tol);
        Assert.Contains("at 0°–10° and 350°–360°", p.Source);
        Assert.Contains("terrain model: test (± not stated) at 10°–350°", p.Source);
    }

    [Fact]
    public void TheSpanOfPointsIsTheCircleLessItsLargestGap()
    {
        Assert.Equal(((double?)80, (double?)100), HorizonLayer.SpanOf(new[] { 80.0, 90, 100 }));
        Assert.Equal(((double?)80, (double?)110), HorizonLayer.SpanOf(new[] { 80.0, 110 }));
        // Evenly spaced all round (a panorama every 10°, a terrain skyline): the whole circle.
        Assert.Equal(((double?)null, (double?)null), HorizonLayer.SpanOf(Enumerable.Range(0, 36).Select(i => i * 10.0).ToList()));
        // An explicit range wins over the points' own span.
        var l = HorizonLayer.Create(HorizonSourceKind.Measured, null, new[] { new HorizonPoint(80, 1), new HorizonPoint(100, 1) }, fromAz: 85, toAz: 95);
        Assert.Equal(85, l.FromAz);
        Assert.Equal(1, l.AltAt(90), Tol);
    }

    [Fact]
    public void StoredTextRoundTripsAndOlderReadersSeeTheMergedPoints()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() }, blendDeg: 0.5);
        string stored = p.ToStorageText();
        Assert.True(p.HasSourceDetail);
        Assert.StartsWith(HorizonSources.Header, stored);

        var back = HorizonProfile.Parse(stored);
        Assert.Equal(2, back.Layers.Count);
        Assert.Equal(0.5, back.BlendDeg);
        Assert.Equal(p.Source, back.Source);
        Assert.Equal(HorizonSourceKind.Measured, back.Layers[1].Kind);
        Assert.Equal("measured with theodolite", back.Layers[1].Label);
        Assert.Equal(0.2, back.Layers[1].ErrDeg);
        Assert.Equal(80, back.Layers[1].FromAz);
        Assert.Equal(0.1, back.Layers[1].Points[0].Err);
        foreach (double az in new[] { 0, 79.7, 85, 90, 100.25, 200 })
        {
            Assert.Equal(p.AltitudeAt(az), back.AltitudeAt(az), 1e-6);
            Assert.Equal(p.UncertaintyAt(az), back.UncertaintyAt(az));
        }
        // A reader that skips # lines (any build before sources) gets the merged skyline, to ToText's 0.001°.
        var plain = string.Join("\n", stored.Split('\n').Where(l => !l.StartsWith('#')));
        Assert.Equal(p.ToText(), plain);
        var older = new HorizonProfile(plain.Split('\n').Select(l => l.Split(',')).Select(a => (double.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture))));
        foreach (double az in new[] { 0, 79.7, 85, 90, 100.25, 200 })
            Assert.Equal(p.AltitudeAt(az), older.AltitudeAt(az), 0.002);
        // WithSource on a profile of several sources keeps them (the stored source text is their description).
        Assert.Same(back, back.WithSource(back.Source));
    }

    [Fact]
    public void BrokenSourceLinesFallBackToThePlainPoints()
    {
        string text = HorizonSources.Header + "; blend 1\n#p 1,2\n0,1\n180,2";
        var p = HorizonProfile.Parse(text);
        Assert.Single(p.Layers);
        Assert.Equal(1.5, p.AltitudeAt(90), Tol);
    }

    [Fact]
    public void ANewBaseKeepsTheMeasuredSourcesOnTop()
    {
        var typed = HorizonLayer.Create(HorizonSourceKind.Typed, "typed or pasted profile", new[] { new HorizonPoint(0, 1), new HorizonPoint(180, 1) });
        var old = HorizonProfile.FromLayers(new[] { typed, Span8090100() });
        var terrain = HorizonProfile.FromLayers(new[] { FlatBase("terrain model: new") });
        var p = old.WithBase(terrain, out int kept);
        Assert.Equal(1, kept);
        Assert.Equal("terrain model: new", p.Layers[0].Label);
        Assert.Equal(3, p.AltitudeAt(90), Tol);
        Assert.Equal(0, p.AltitudeAt(200), Tol);

        Assert.Same(terrain, HorizonProfile.Parse("0,1\n180,1").WithBase(terrain, out kept));
        Assert.Equal(0, kept);
    }

    // Review 2026-12-18 #1: a survey that was the profile's first source (points added to a site with no horizon yet)
    // was dropped by the next terrain skyline or import.
    [Fact]
    public void ANewBaseKeepsAMeasuredFirstSourceOverItsOwnArc()
    {
        var old = HorizonProfile.FromLayers(new[] { Span8090100() });
        Assert.True(old.Layers[0].AllRound); // widened to the whole circle as the base
        var terrain = HorizonProfile.FromLayers(new[] { FlatBase("terrain model: new") });
        var p = old.WithBase(terrain, out IReadOnlyList<HorizonLayer> kept);
        Assert.Single(kept);
        Assert.Equal(2, p.Layers.Count);
        Assert.Equal("terrain model: new", p.Layers[0].Label);
        Assert.Equal(HorizonSourceKind.Measured, p.Layers[1].Kind);
        Assert.Equal(80, p.Layers[1].FromAz!.Value, Tol);
        Assert.Equal(100, p.Layers[1].ToAz!.Value, Tol);
        Assert.Equal(3, p.AltitudeAt(90), Tol);
        Assert.Equal(0.1, p.UncertaintyAt(80)!.Value, Tol);
        Assert.Equal(0, p.AltitudeAt(200), Tol);
        Assert.Equal(old.Layers[0].Points, p.Layers[1].Points);
        Assert.Empty(HorizonSources.MeasuredLost(old, p));

        string text = HorizonSources.KeptText(kept);
        Assert.Contains("One measured source was kept", text);
        Assert.Contains("measured with theodolite at 80°–100°", text);
        Assert.Equal("", HorizonSources.KeptText(Array.Empty<HorizonLayer>()));

        old.WithBase(terrain, out int n);
        Assert.Equal(1, n);
        // It survives storage too.
        var back = HorizonProfile.Parse(p.ToStorageText());
        Assert.Equal(2, back.Layers.Count);
        Assert.Equal(3, back.AltitudeAt(90), Tol);
    }

    [Fact]
    public void AnAllRoundMeasuredBaseIsKeptAllRoundAndTheMessageSaysItCoversTheNewSkyline()
    {
        var survey = HorizonLayer.Create(HorizonSourceKind.Measured, "measured with theodolite",
            Enumerable.Range(0, 12).Select(i => new HorizonPoint(i * 30, 1.5)), 0.05);
        var old = HorizonProfile.FromLayers(new[] { survey });
        var p = old.WithBase(HorizonProfile.FromLayers(new[] { FlatBase("terrain model: new") }), out IReadOnlyList<HorizonLayer> kept);
        Assert.Single(kept);
        Assert.True(kept[0].AllRound);
        Assert.Equal(1.5, p.AltitudeAt(200), Tol);
        Assert.Contains("all azimuths", HorizonSources.KeptText(kept));
    }

    [Fact]
    public void AReplacedSurveyIsDetectedAndItsSetAsideTextReadsBack()
    {
        var old = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() });
        var typed = HorizonProfile.Parse("0,1\n180,1");
        var lost = HorizonSources.MeasuredLost(old, typed);
        Assert.Single(lost);
        Assert.Single(HorizonSources.MeasuredLost(old, null));
        Assert.Empty(HorizonSources.MeasuredLost(old, old));
        Assert.Empty(HorizonSources.MeasuredLost(typed, null));
        Assert.Empty(HorizonSources.MeasuredLost(null, typed));

        string text = HorizonSources.SetAsideText(old, "Stone A", 51.1789, -1.8262, new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc));
        Assert.StartsWith("# AstroTool: the horizon profile of Stone A (51.178900, -1.826200)", text);
        var back = HorizonProfile.Parse(text);
        Assert.Equal(2, back.Layers.Count);
        Assert.Empty(HorizonSources.MeasuredLost(old, back));
    }

    [Fact]
    public void SetAsideNeverOverwritesAnEarlierCopy()
    {
        string dir = Path.Combine(Path.GetTempPath(), "astrotool-setaside-" + Guid.NewGuid().ToString("N"));
        try
        {
            var t = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
            string a = AstroTool.Core.Services.SetAside.Write(dir, "horizon-stone-a", "txt", "first", t);
            string b = AstroTool.Core.Services.SetAside.Write(dir, "horizon-stone-a", "txt", "second", t);
            Assert.NotEqual(a, b);
            Assert.Equal("horizon-stone-a-20261218-100000.txt", Path.GetFileName(a));
            Assert.Equal("first", File.ReadAllText(a));
            Assert.Equal("second", File.ReadAllText(b));
            Assert.Throws<ArgumentException>(() => AstroTool.Core.Services.SetAside.Write(dir, "../x", "txt", "", t));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void RemovingSources()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() });
        var noMeasured = p.WithoutLayer(1)!;
        Assert.Single(noMeasured.Layers);
        Assert.Equal(0, noMeasured.AltitudeAt(90), Tol);
        // Without the base the measured span becomes the base, interpolated all round.
        var onlyMeasured = p.WithoutLayer(0)!;
        Assert.True(onlyMeasured.Layers[0].AllRound);
        Assert.Equal(3, onlyMeasured.AltitudeAt(90), Tol);
        Assert.Null(noMeasured.WithoutLayer(0));
    }

    [Fact]
    public void PastedMeasuredPointsTakeAThirdColumnAsTheirError()
    {
        var pts = HorizonLayer.ParsePoints("az,alt,err\n80, 1.5, 0.05\n90\t2\n# note\n100;1.8;0.1");
        Assert.Equal(new[] { new HorizonPoint(80, 1.5, 0.05), new HorizonPoint(90, 2), new HorizonPoint(100, 1.8, 0.1) }, pts);
        // A terrain CSV's third column is a distance: refused, not read as ±2345°.
        Assert.Throws<FormatException>(() => HorizonLayer.ParsePoints("80,1.5,2345"));
    }

    [Fact]
    public void DemErrorGivesAtanOfErrorOverDistance()
    {
        // Zotti et al. 2021: a 1 m DEM error moves a horizon 3 km away by about 1′.
        var pt = new TerrainSkylinePoint(0, 1, 3000, 0, 0, 0);
        double e = pt.AltErr(1)!.Value;
        Assert.Equal(Math.Atan(1.0 / 3000) * 180 / Math.PI, e, 12);
        Assert.InRange(e * 60, 1.0, 1.2);
        Assert.Null(new TerrainSkylinePoint(0, 0, double.NaN, 0, 0, 0).AltErr(16));
    }

    [Fact]
    public void SampledUncertaintyMarksUnstatedAzimuths()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100() }, blendDeg: 0);
        var e = p.SampledUncertainty()!;
        Assert.Equal(361, e.Length);
        Assert.Equal(-1, e[0]);
        Assert.Equal(0.2, e[90], Tol);
        Assert.Equal(0.1, e[80], Tol);
    }

    [Fact]
    public void TheErrorAtTheSightlineAzimuthWidensItsDeclinationRangeAndTheMethodsSayWhere()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100(layerErr: 0.2) });
        var where = new GeoLocation(58.2, -6.75, 20);
        var t = new SkyTime(9474.5);
        var at = p.At(90);
        string note = HorizonSources.FromProfileNote + ": " + at.Source;
        var method = SightlineMethods.ForTyped(SightlineMethods.Instrument, "Leica TS06", SightlineMethods.PositionTyped, null, p.Source, "1.23.0");
        var withErr = Measurements.Reduce(t, where, "Test", 90, at.Alt, 0.1, at.Err!.Value, "manual", note, null, null, method);
        var noErr = Measurements.Reduce(t, where, "Test", 90, at.Alt, 0.1, 0, "manual", "", null, null, method);
        Assert.Equal(0.2, withErr.AltitudeErrDeg);
        Assert.True(withErr.DeclinationMaxDeg - withErr.DeclinationMinDeg > noErr.DeclinationMaxDeg - noErr.DeclinationMinDeg);

        string text = MethodsParagraph.Write(new[] { withErr }, "1.23.0", DeltaTModel.EspenakMeeus);
        Assert.Contains("Horizon profile loaded in the app at the site: mixed sources: terrain model: test (± not stated) at 0°–80° and 100°–360°; measured with theodolite (±0.1°–0.2°) at 80°–100°", text);
        Assert.Contains("For the sightline the apparent altitude was read from that profile at the sightline's azimuth, with the altitude ± of the source in force there.", text);
    }

    [Fact]
    public void DescriptionNamesEachSourceWithItsRangeAndError()
    {
        var p = HorizonProfile.FromLayers(new[] { FlatBase(), Span8090100(layerErr: null) });
        Assert.Equal("mixed sources: terrain model: test (± not stated) at 0°–80° and 100°–360°; measured with theodolite (±0.1°, not stated at 2 of 3 points) at 80°–100°; " +
                     "each overriding source blends into the one below over 1° outside its range", p.Source);
    }
}
