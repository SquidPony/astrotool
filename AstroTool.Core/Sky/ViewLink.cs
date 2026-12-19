using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace AstroTool.Core.Sky;

/// <summary>
/// A sky view as a link: where (latitude, longitude, height, a name), when (UT), which way (azimuth, altitude, field
/// width), the layers drawn and the ΔT model. Every field is optional when read: what a link leaves out is taken from
/// the view already on screen (<see cref="WithDefaults"/>).
/// </summary>
public sealed record ViewLinkData
{
    public double? Lat { get; init; }
    public double? Lon { get; init; }
    public double? HeightM { get; init; }
    public string? Name { get; init; }
    public SkyTime? Time { get; init; }
    public double? Az { get; init; }
    public double? Alt { get; init; }
    public double? Fov { get; init; }
    /// <summary>The layers that are on (names from <see cref="ViewLink.LayerNames"/>); every other layer off. Null: the
    /// link says nothing about layers.</summary>
    public IReadOnlyList<string>? Layers { get; init; }
    /// <summary>Grid: one of <see cref="ViewLink.Grids"/>, or null.</summary>
    public string? Grid { get; init; }
    public DeltaTModel? DeltaT { get; init; }

    /// <summary>True when the link names a place.</summary>
    public bool HasPlace => Lat.HasValue && Lon.HasValue;

    /// <summary>This view with every field it leaves out taken from <paramref name="current"/>.</summary>
    public ViewLinkData WithDefaults(ViewLinkData current) => new()
    {
        Lat = HasPlace ? Lat : current.Lat,
        Lon = HasPlace ? Lon : current.Lon,
        HeightM = HasPlace ? HeightM ?? 0 : current.HeightM,
        Name = HasPlace ? Name : current.Name,
        Time = Time ?? current.Time,
        Az = Az ?? current.Az,
        Alt = Alt ?? current.Alt,
        Fov = Fov ?? current.Fov,
        Layers = Layers ?? current.Layers,
        Grid = Grid ?? current.Grid,
        DeltaT = DeltaT ?? current.DeltaT,
    };
}

/// <summary>What <see cref="ViewLink.Parse"/> found: the view, or why the link was refused, and notes on parts it left out.</summary>
public sealed record ViewLinkResult(ViewLinkData? View, string? Error, IReadOnlyList<string> Notes)
{
    public bool Ok => View != null;
}

/// <summary>
/// Builds and reads <c>astrotool://sky?…</c> links. The time is written as an ISO date in UT with an astronomical year
/// (0 = 1 BCE, −2499 = 2500 BCE) and the calendar it is written in (<c>tcal</c>: Julian before 15 October 1582,
/// Gregorian from then), or read as a Julian Day (<c>t=JD2451545.0</c>). Reading is strict: a value out of range, a
/// number that is not a number, a field given twice or a latitude without its longitude refuses the whole link,
/// so a mistyped link never shows a different sky that looks right. Unknown fields and layer names are left out with
/// a note (a link from a newer version still opens).
/// </summary>
public static class ViewLink
{
    public const string Scheme = "astrotool";
    public const string Prefix = "astrotool://sky";
    public const int Version = 1;
    /// <summary>Longest link read (characters).</summary>
    public const int MaxLength = 4096;
    public const int MaxNameLength = 80;
    /// <summary>Years a link may name (astronomical numbering), as the "where visible" tool allows.</summary>
    public const int MinYear = WhereVisible.MinYear, MaxYear = WhereVisible.MaxYear;
    public const double MinFov = 0.1, MaxFov = 200;
    public const double MinHeightM = -500, MaxHeightM = 9000;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The layers a link can turn on or off, with the names the sky options use (camel case).</summary>
    public static readonly IReadOnlyList<string> LayerNames = new[]
    {
        "constellations", "conNames", "bounds", "ecliptic", "equator", "paths", "track", "labels", "daylight", "ground",
        "deep", "milkyWay", "refraction", "archaeo", "crosshair", "myLines", "horizonBand", "deltaTArcs", "moonlight",
        "mulApin", "egyptDecans", "deepLooks", "skyMatch",
    };

    public static readonly IReadOnlyList<string> Grids = new[] { "none", "altaz", "eq", "eqdate" };

    /// <summary>Never taken from a link: refraction changes every apparent altitude the sky view gives, so it stays
    /// her own setting (review 3 #2). A link that differs only says so.</summary>
    public const string KeptLayer = "refraction";

    /// <summary>
    /// What a link shows in the sky options, by option name: each layer of <see cref="LayerNames"/> on or off (when the
    /// link lists layers) except <see cref="KeptLayer"/>, and "grid" (when it names one). Empty when it names neither.
    /// These are for the view only: the app keeps her own options to save (SkySettings.ShowLayers).
    /// </summary>
    public static IReadOnlyDictionary<string, object?> ShownOptions(ViewLinkData v)
    {
        var shown = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        if (v.Layers != null)
            foreach (var n in LayerNames)
                if (n != KeptLayer) shown[n] = v.Layers.Contains(n, StringComparer.OrdinalIgnoreCase);
        if (v.Grid != null) shown["grid"] = v.Grid;
        return shown;
    }

    /// <summary>Short code of a ΔT model in links: "smh" (Stephenson, Morrison &amp; Hohenkerk) or "em" (Espenak &amp; Meeus).</summary>
    public static string DeltaTCode(DeltaTModel m) => m == DeltaTModel.EspenakMeeus ? "em" : "smh";

    private static DeltaTModel? DeltaTFromCode(string s) => s.ToLowerInvariant() switch
    {
        "smh" or "smh2016" or "stephensonmorrisonhohenkerk" => DeltaTModel.StephensonMorrisonHohenkerk,
        "em" or "em2006" or "espenakmeeus" => DeltaTModel.EspenakMeeus,
        _ => null,
    };

    /// <summary>The link for a view. Fields that are null are left out.</summary>
    public static string Build(ViewLinkData v)
    {
        var parts = new List<string> { "v=" + Version };
        void Add(string key, string? value) { if (value != null) parts.Add(key + "=" + Uri.EscapeDataString(value)); }
        Add("lat", Num(v.Lat, 6));
        Add("lon", Num(v.Lon, 6));
        Add("h", Num(v.HeightM, 1));
        if (!string.IsNullOrWhiteSpace(v.Name)) Add("name", CleanName(v.Name));
        if (v.Time is { } t)
        {
            var (iso, cal) = IsoTime(t);
            Add("t", iso);
            Add("tcal", cal);
        }
        Add("az", Num(v.Az is { } az ? Norm360(az) : null, 3));
        Add("alt", Num(v.Alt, 3));
        Add("fov", Num(v.Fov, 3));
        if (v.Layers != null) Add("layers", string.Join(",", v.Layers.Select(Canonical).Where(n => n != null)));
        if (v.Grid != null) Add("grid", v.Grid);
        if (v.DeltaT is { } m) Add("dt", DeltaTCode(m));
        return Prefix + "?" + string.Join("&", parts).Replace("%2C", ",", StringComparison.Ordinal);
    }

    /// <summary>"2026-12-18T21:04:05Z" (or "-2499-06-21T04:30:00Z") in the calendar of that date, and that calendar's
    /// name ("julian" before 15 October 1582, else "gregorian"); whole seconds.</summary>
    public static (string Iso, string Calendar) IsoTime(SkyTime t)
    {
        var d = AstroCalendar.FromUtDays(Math.Round(t.Ut * 86400.0) / 86400.0);
        string year = d.Year < 0 ? "-" + (-d.Year).ToString("0000", Inv) : d.Year.ToString("0000", Inv);
        string iso = string.Create(Inv, $"{year}-{d.Month:00}-{d.Day:00}T{d.Hour:00}:{d.Minute:00}:{(int)Math.Round(d.Second) % 60:00}Z");
        return (iso, d.Calendar == CalendarKind.Julian ? "julian" : "gregorian");
    }

    private static string? Num(double? v, int decimals) =>
        v is { } x ? Math.Round(x, decimals).ToString("0." + new string('#', decimals), Inv) : null;

    private static double Norm360(double az) { az %= 360; if (az < 0) az += 360; return az >= 360 ? 0 : az; }

    private static string? Canonical(string name) =>
        LayerNames.FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>A place name as a link carries it: control characters dropped, spaces collapsed, at most
    /// <see cref="MaxNameLength"/> characters.</summary>
    public static string CleanName(string name)
    {
        var sb = new StringBuilder();
        foreach (char c in name.Trim())
        {
            if (char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format) continue;
            if (char.IsWhiteSpace(c)) { if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' '); continue; }
            sb.Append(c);
        }
        string s = sb.ToString().Trim();
        if (s.Length > MaxNameLength)
        {
            s = s[..MaxNameLength];
            if (char.IsHighSurrogate(s[^1])) s = s[..^1];
        }
        return s;
    }

    /// <summary>The first <c>astrotool://…</c> link in <paramref name="text"/> (a pasted caption, a message), or null.</summary>
    public static string? Find(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        int i = text.IndexOf(Scheme + "://", StringComparison.OrdinalIgnoreCase);
        if (i < 0) return null;
        int end = i;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not ('"' or '<' or '>' or ')' or ']')) end++;
        return text[i..end].TrimEnd('.', ',', ';');
    }

    /// <summary>Read a view from a link, or from text that holds one (a pasted caption).</summary>
    public static ViewLinkResult Parse(string? text)
    {
        var notes = new List<string>();
        ViewLinkResult Fail(string why) => new(null, why, notes);

        string? link = Find(text);
        if (link == null) return Fail("No astrotool:// link found.");
        if (link.Length > MaxLength) return Fail($"The link is longer than {MaxLength} characters.");
        string rest = link[(Scheme.Length + 3)..];
        int q = rest.IndexOf('?');
        string host = (q < 0 ? rest : rest[..q]).TrimEnd('/');
        if (!string.Equals(host, "sky", StringComparison.OrdinalIgnoreCase)) return Fail("Not a sky view link (astrotool://sky?…).");
        string query = q < 0 ? "" : rest[(q + 1)..];
        int hash = query.IndexOf('#');
        if (hash >= 0) query = query[..hash];

        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            string key = eq < 0 ? part : part[..eq];
            string raw = eq < 0 ? "" : part[(eq + 1)..];
            string value;
            try { value = Uri.UnescapeDataString(raw.Replace('+', ' ')); }
            catch (UriFormatException) { return Fail($"The value of \"{key}\" is not readable."); }
            if (!fields.TryAdd(key, value)) return Fail($"\"{key}\" is given twice.");
        }

        if (fields.TryGetValue("v", out var vs))
        {
            if (!int.TryParse(vs, NumberStyles.None, Inv, out int ver) || ver < 1) return Fail("\"v\" is not a version number.");
            if (ver > Version) notes.Add($"The link was made by a newer version of AstroTool (link format {ver}); what this version knows of it is used.");
        }

        string? err = null;
        double? Number(string key, double min, double max, string what)
        {
            if (err != null || !fields.TryGetValue(key, out var s)) return null;
            if (!double.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, Inv, out var x)
                || !double.IsFinite(x))
            { err = $"{what} \"{s}\" is not a number."; return null; }
            if (x < min || x > max) { err = $"{what} {s} is outside {min.ToString(Inv)} to {max.ToString(Inv)}."; return null; }
            return x;
        }

        double? lat = Number("lat", -90, 90, "Latitude");
        double? lon = Number("lon", -180, 180, "Longitude");
        double? h = Number("h", MinHeightM, MaxHeightM, "Height");
        double? az = Number("az", -360, 720, "Azimuth");
        double? alt = Number("alt", -90, 90, "Altitude");
        double? fov = Number("fov", MinFov, MaxFov, "Field width");
        if (err != null) return Fail(err);
        if (lat.HasValue != lon.HasValue) return Fail("A place needs both lat and lon.");
        if (h.HasValue && !lat.HasValue) return Fail("A height (h) needs lat and lon.");

        string? name = null;
        if (fields.TryGetValue("name", out var ns))
        {
            if (!lat.HasValue) return Fail("A place name needs lat and lon.");
            name = CleanName(ns);
            if (name.Length == 0) name = null;
        }

        SkyTime? time = null;
        if (fields.TryGetValue("t", out var ts))
        {
            CalendarKind cal = CalendarKind.Auto;
            if (fields.TryGetValue("tcal", out var tc))
            {
                cal = tc.ToLowerInvariant() switch
                {
                    "julian" or "j" => CalendarKind.Julian,
                    "gregorian" or "g" => CalendarKind.Gregorian,
                    "auto" or "" => CalendarKind.Auto,
                    _ => (CalendarKind)(-1),
                };
                if ((int)cal < 0) return Fail($"The calendar \"{tc}\" is not julian or gregorian.");
            }
            var (t, why) = ParseTime(ts, cal);
            if (t == null) return Fail(why!);
            time = t;
        }
        else if (fields.ContainsKey("tcal")) return Fail("A calendar (tcal) needs a time (t).");

        List<string>? layers = null;
        if (fields.TryGetValue("layers", out var ls))
        {
            layers = new List<string>();
            foreach (var raw in ls.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Canonical(raw) is { } n) { if (!layers.Contains(n)) layers.Add(n); }
                else notes.Add($"The layer \"{Short(raw)}\" is not known here and is left out.");
            }
        }

        string? grid = null;
        if (fields.TryGetValue("grid", out var gs))
        {
            grid = Grids.FirstOrDefault(g => string.Equals(g, gs, StringComparison.OrdinalIgnoreCase));
            if (grid == null) notes.Add($"The grid \"{Short(gs)}\" is not known here and is left as it is.");
        }

        DeltaTModel? dt = null;
        if (fields.TryGetValue("dt", out var ds))
        {
            dt = DeltaTFromCode(ds);
            if (dt == null) notes.Add($"The ΔT model \"{Short(ds)}\" is not known here; the model in use is kept.");
        }

        var known = new HashSet<string>(new[] { "v", "lat", "lon", "h", "name", "t", "tcal", "az", "alt", "fov", "layers", "grid", "dt" },
            StringComparer.OrdinalIgnoreCase);
        foreach (var k in fields.Keys.Where(k => !known.Contains(k)))
            notes.Add($"\"{Short(k)}\" is not known here and is left out.");

        return new(new ViewLinkData
        {
            Lat = lat, Lon = lon, HeightM = h, Name = name, Time = time,
            Az = az is { } a ? Norm360(a) : null, Alt = alt, Fov = fov, Layers = layers, Grid = grid, DeltaT = dt,
        }, null, notes);
    }

    private static string Short(string s) => s.Length <= 24 ? s : s[..24] + "…";

    private static readonly Regex IsoRx = new(
        @"^(?<y>[+-]?\d{1,5})-(?<mo>\d{2})-(?<d>\d{2})(?:[T ](?<h>\d{2}):(?<mi>\d{2})(?::(?<s>\d{2}(?:\.\d{1,6})?))?)?(?:Z|\+00:?00)?$",
        RegexOptions.CultureInvariant);

    private static readonly Regex JdRx = new(@"^JD\s*(?<jd>[+-]?\d{1,8}(?:\.\d{1,9})?)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>An ISO UT time (astronomical year) in <paramref name="cal"/>, or "JD 2451545.0". Null with the reason
    /// when it is not one, names a day that does not exist, or lies outside <see cref="MinYear"/>…<see cref="MaxYear"/>.</summary>
    public static (SkyTime? Time, string? Error) ParseTime(string s, CalendarKind cal = CalendarKind.Auto)
    {
        s = s.Trim();
        double minJd = AstroCalendar.JulianDay(new CalendarDate(MinYear, 1, 1, 0, 0, 0, CalendarKind.Julian));
        double maxJd = AstroCalendar.JulianDay(new CalendarDate(MaxYear, 12, 31, 23, 59, 59, CalendarKind.Gregorian));
        var jm = JdRx.Match(s);
        if (jm.Success)
        {
            double jd = double.Parse(jm.Groups["jd"].Value, Inv);
            if (jd < minJd || jd > maxJd) return (null, $"The Julian Day {jm.Groups["jd"].Value} is outside the years the app shows.");
            return (SkyTime.FromJulianDay(jd), null);
        }
        var m = IsoRx.Match(s);
        if (!m.Success) return (null, $"The time \"{Short(s)}\" is not an ISO date (YYYY-MM-DDThh:mm:ssZ) or a Julian Day (JD…).");
        int year = int.Parse(m.Groups["y"].Value, NumberStyles.AllowLeadingSign, Inv);
        int month = int.Parse(m.Groups["mo"].Value, Inv), day = int.Parse(m.Groups["d"].Value, Inv);
        int hour = m.Groups["h"].Success ? int.Parse(m.Groups["h"].Value, Inv) : 0;
        int minute = m.Groups["mi"].Success ? int.Parse(m.Groups["mi"].Value, Inv) : 0;
        double sec = m.Groups["s"].Success ? double.Parse(m.Groups["s"].Value, Inv) : 0;
        if (year < MinYear || year > MaxYear) return (null, $"The year {year} is outside {MinYear} to {MaxYear} (astronomical numbering).");
        if (month is < 1 or > 12 || day is < 1 or > 31 || hour > 23 || minute > 59 || sec >= 60)
            return (null, $"The time \"{Short(s)}\" names a month, day or hour that does not exist.");
        var date = new CalendarDate(year, month, day, hour, minute, sec, cal);
        double ut = AstroCalendar.UtDays(date);
        // A day past the month's end (31 April, 29 February in a common year) comes back as another date: refused.
        var back = AstroCalendar.FromUtDays(AstroCalendar.UtDays(date with { Hour = 12, Minute = 0, Second = 0 }), cal);
        if (back.Year != year || back.Month != month || back.Day != day)
            return (null, $"{AstroCalendar.YearText(year)}-{month:00}-{day:00} does not exist in the {(back.Calendar == CalendarKind.Julian ? "Julian" : "Gregorian")} calendar.");
        return (new SkyTime(ut), null);
    }
}
