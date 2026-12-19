using System.Globalization;

namespace AstroTool.Core.Sky;

/// <summary>
/// A line the user draws on the sky (Layers › My lines; feature-gaps 2026-12 item 11), saved with the sky options:
/// a declination circle (fixed on the equator of date, so the stars drift past it over the centuries), an azimuth line
/// (from the horizon to the zenith), an altitude circle, or the bearing to another place (an azimuth line along the
/// geodesic towards it), or a qibla (the direction of the Kaaba by one of the conventions in <see cref="Qibla"/>).
/// Property names are the saved JSON's (camelCase); add new ones with defaults so older saves load.
/// </summary>
public sealed class SkyLine
{
    public const string Declination = "dec", Azimuth = "az", Altitude = "alt", Bearing = "bearing", QiblaLine = "qibla";

    /// <summary>Colours to choose from: clear of the gold and silver archaeo lines, the cyan crosshair and the pink track.</summary>
    public static readonly string[] Palette = ["#4fe0b6", "#b48cff", "#ff8a65", "#c6f06a", "#6cc4ff", "#f4f4f4"];

    public string Kind { get; set; } = Declination;
    public string Label { get; set; } = "";
    public string Color { get; set; } = Palette[0];
    /// <summary>Declination, azimuth (true, from north through east) or altitude (apparent), degrees.</summary>
    public double ValueDeg { get; set; }
    /// <summary>The other place, for a bearing (geodetic WGS84 degrees, east positive).</summary>
    public double LatDeg { get; set; }
    public double LonDeg { get; set; }
    /// <summary>For a qibla line: the <see cref="QiblaConvention.Id"/> (great circle, winter sunrise, ...).</summary>
    public string Convention { get; set; } = "";
    /// <summary>False: kept in the list but not drawn.</summary>
    public bool Shown { get; set; } = true;

    /// <summary>"δ +24.10°", "az 123.40°", "alt 5.0°", "51.6200°, −1.4700°".</summary>
    public string Summary() => Kind switch
    {
        Declination => "δ " + Signed(ValueDeg, 2) + "°",
        Azimuth => "az " + ValueDeg.ToString("F2", Inv) + "°",
        Altitude => "alt " + Signed(ValueDeg, 1) + "°",
        Bearing => Signed(LatDeg, 4) + "°, " + Signed(LonDeg, 4) + "°",
        QiblaLine => Qibla.Find(Convention)?.Name ?? Convention,
        _ => Kind,
    };

    public SkyLine Copy() => (SkyLine)MemberwiseClone();

    internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    internal static string Signed(double v, int places) =>
        (v < 0 ? "−" : "+") + Math.Abs(v).ToString("F" + places, Inv);
}

/// <summary>A user line ready to draw: (azimuth, altitude) pairs in degrees on the horizon frame, as <see cref="ScenePath"/>.</summary>
public sealed record SceneUserLine(string Id, string Kind, string Color, double[] Pts, List<SceneTick> Ticks);

public static class SkyLines
{
    /// <summary>The bearing and distance to a bearing line's place from <paramref name="where"/>; null when there is none
    /// (the same place, or nearly antipodal: see <see cref="Geodesy.Inverse"/>).</summary>
    public static Geodesic? BearingOf(SkyLine line, GeoLocation where) =>
        Geodesy.Inverse(where.LatitudeDeg, where.LongitudeDeg, line.LatDeg, line.LonDeg);

    /// <summary>A short key for a list of lines: the frame rebuilds them only when it changes.</summary>
    public static string Signature(IReadOnlyList<SkyLine> lines) => string.Join(";", lines.Select(l =>
        string.Create(CultureInfo.InvariantCulture, $"{l.Kind}|{l.ValueDeg:R}|{l.LatDeg:R}|{l.LonDeg:R}|{l.Color}|{l.Shown}|{l.Label}|{l.Convention}")));

    /// <summary>
    /// The shown lines as horizon-frame polylines (geometric, airless altitude; the renderer adds refraction). A
    /// declination circle is labelled where it meets the horizon (the measured skyline if there is one, as the
    /// archaeo lines are), or at its upper culmination if it never crosses it; an azimuth or bearing line a little
    /// above the skyline; an altitude circle at north, east, south and west. Qibla lines that follow the Sun or Canopus
    /// are computed at <paramref name="epoch"/> (J2000 if not given).
    /// </summary>
    public static List<SceneUserLine> Build(IReadOnlyList<SkyLine> lines, GeoLocation where, HorizonProfile? horizon,
        SkyTime? epoch = null)
    {
        var result = new List<SceneUserLine>();
        for (int n = 0; n < lines.Count; n++)
        {
            var line = lines[n];
            if (!line.Shown || !double.IsFinite(line.ValueDeg)) continue;
            string name = line.Label.Trim();
            string id = "my-" + n.ToString(CultureInfo.InvariantCulture);
            switch (line.Kind)
            {
                case SkyLine.Declination:
                    result.Add(DeclinationLine(id, line, name, where, horizon));
                    break;
                case SkyLine.Azimuth:
                    result.Add(AzimuthLine(id, line.Kind, line.Color, line.ValueDeg, horizon,
                        Join(name, "az " + line.ValueDeg.ToString("F2", SkyLine.Inv) + "°")));
                    break;
                case SkyLine.Altitude:
                    result.Add(AltitudeLine(id, line, name));
                    break;
                case SkyLine.Bearing:
                    if (BearingOf(line, where) is { } g)
                        result.Add(AzimuthLine(id, line.Kind, line.Color, g.InitialBearingDeg, horizon,
                            Join(name, $"{g.InitialBearingDeg.ToString("F2", SkyLine.Inv)}° · {DistanceText(g.DistanceM)}")));
                    break;
                case SkyLine.QiblaLine:
                    if (Qibla.Compute(line.Convention, where, horizon, epoch ?? new SkyTime(0)) is { AzimuthDeg: { } qaz } q)
                        result.Add(AzimuthLine(id, line.Kind, line.Color, qaz, horizon,
                            Join(name.Length > 0 ? name : q.Convention.Name, $"{qaz.ToString("F1", SkyLine.Inv)}°")));
                    break;
            }
        }
        return result;
    }

    /// <summary>"0.42 km", "12.3 km", "1,234 km".</summary>
    public static string DistanceText(double m)
    {
        double km = m / 1000;
        return (km < 10 ? km.ToString("F2", SkyLine.Inv) : km < 100 ? km.ToString("F1", SkyLine.Inv) : km.ToString("N0", SkyLine.Inv)) + " km";
    }

    private static string Join(string name, string what) => name.Length == 0 ? what : name + " " + what;

    private static SceneUserLine DeclinationLine(string id, SkyLine line, string name, GeoLocation where, HorizonProfile? horizon)
    {
        double dec = Math.Clamp(line.ValueDeg, -90, 90);
        var pts = new List<double>();
        for (int ha = -180; ha <= 180; ha += 2)
        {
            var (alt, az) = Archaeo.HorizonOf(dec, ha, where.LatitudeDeg);
            pts.Add(Math.Round(az, 3)); pts.Add(Math.Round(alt, 3));
        }
        string text = Join(name, "δ " + SkyLine.Signed(dec, 2) + "°");
        var ticks = new List<SceneTick>();
        foreach (bool rising in new[] { true, false })
        {
            if (Archaeo.RiseAzimuth(dec, where.LatitudeDeg, horizon, rising, moon: false) is not { } az) continue;
            int best = 0; double bestD = 999;
            for (int i = 0; i < pts.Count / 2; i++)
            {
                double d = Math.Abs(((pts[2 * i] - az + 540) % 360) - 180);
                if (d < bestD) { bestD = d; best = i; }
            }
            ticks.Add(new SceneTick(best, $"{text} · {az.ToString("F1", SkyLine.Inv)}°"));
        }
        if (ticks.Count == 0) ticks.Add(new SceneTick(90, text)); // hour angle 0: upper culmination
        return new SceneUserLine(id, line.Kind, line.Color, pts.ToArray(), ticks);
    }

    private static SceneUserLine AzimuthLine(string id, string kind, string color, double azDeg, HorizonProfile? horizon, string text)
    {
        double az = ((azDeg % 360) + 360) % 360;
        // From below the horizon (a skyline can dip under 0°) up to the zenith; the label a little above the skyline.
        double labelAlt = Math.Max(horizon?.AltitudeAt(az) ?? 0, 0) + 4;
        var alts = new List<double>();
        for (double h = -10; h <= 90; h += 2) alts.Add(h);
        if (!alts.Contains(labelAlt)) alts.Add(labelAlt);
        alts.Sort();
        var pts = new List<double>();
        foreach (double h in alts) { pts.Add(Math.Round(az, 4)); pts.Add(Math.Round(h, 3)); }
        return new SceneUserLine(id, kind, color, pts.ToArray(), [new SceneTick(alts.IndexOf(labelAlt), text)]);
    }

    private static SceneUserLine AltitudeLine(string id, SkyLine line, string name)
    {
        // Stored as the apparent altitude (what a clinometer reads); the renderer refracts, so draw the true one.
        double apparent = Math.Clamp(line.ValueDeg, -89.9, 89.9);
        double alt = apparent - Archaeo.RefractionFromApparent(apparent);
        var pts = new List<double>();
        for (int az = 0; az <= 360; az += 2) { pts.Add(az); pts.Add(Math.Round(alt, 4)); }
        string text = Join(name, "alt " + SkyLine.Signed(apparent, 1) + "°");
        var ticks = new List<SceneTick> { new(0, text), new(45, text), new(90, text), new(135, text) };
        return new SceneUserLine(id, line.Kind, line.Color, pts.ToArray(), ticks);
    }
}
