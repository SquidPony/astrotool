using System.Text.Json;

namespace AstroTool.Services;

/// <summary>Sky view layer options. Property names match the renderer's option keys (camelCase over interop).</summary>
public sealed class SkyOptions
{
    public bool Constellations { get; set; }  // off by default (owner, 2026-12-07), like names and daylight
    public bool Bounds { get; set; }
    public bool ConNames { get; set; }
    public string Grid { get; set; } = "none"; // none | altaz | eq
    public bool Ecliptic { get; set; } = true;
    public bool Equator { get; set; }
    public bool Paths { get; set; } = true;   // Sun and Moon daily paths (on by default per the brief)
    public bool Track { get; set; } = true;   // selected body's path among the stars
    public bool Labels { get; set; } = true;
    public bool Daylight { get; set; }        // off: the stars as at night, at any hour
    public bool Ground { get; set; } = true;
    public bool Deep { get; set; } = true;
    public bool MilkyWay { get; set; } = true; // its glow and dark clouds, as far as the sky's darkness shows them
    public bool Refraction { get; set; } = true;
    public bool Archaeo { get; set; }         // solstice/equinox/cross-quarter/standstill declination lines
    public bool Crosshair { get; set; }       // centre mark with azimuth/altitude/declination readout
    public double LimitMag { get; set; } = 6.5;
    public double StarScale { get; set; } = 1;
    public bool SkyMatch { get; set; }        // show only what an eye under this sky sees (with extinction)
    public double Nelm { get; set; } = 6.0;   // faintest star at the zenith, the sky's own limit
    public double Reach { get; set; }         // magnitudes binoculars or a telescope add, drawn as rings
    public double InkAlpha { get; set; } = 1;     // opacity of names, lines and markers
    public double TerrainAlpha { get; set; } = 1; // opacity of the skyline
    public bool Perf { get; set; }            // Settings › Record performance (testing): timings to the system log
    public bool Targets { get; set; }         // Settings › Telescope targets list: Search shows the showpieces list (opt-in)
}

/// <summary>Persists user preferences (MAUI Preferences: per-app storage on every platform).</summary>
public sealed class SkySettings
{
    private const string Key = "sky.options.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public SkyOptions Options { get; private set; }

    public SkySettings()
    {
        Options = Load<SkyOptions>(Key) ?? new SkyOptions();
#if MEASURE_BUILD
        Options.Perf = true; // measuring build: record from launch, whatever was saved
#endif
        // 2026-12-07 the defaults for daylight, constellation lines and names changed to off: apply that once to
        // options saved under the old defaults, then leave the user's own choices alone.
        if (!Preferences.Default.Get(DefaultsV2Key, false))
        {
            Options.Daylight = Options.Constellations = Options.ConNames = false;
            Preferences.Default.Set(DefaultsV2Key, true);
            Save();
        }
    }

    private const string DefaultsV2Key = "sky.defaults.v2";

    public void Save() => Store(Key, Options);

    private const string DeltaTKey = "deltat.model.v1";

    /// <summary>Apply the saved ΔT model (process-wide). Call once at startup, before any calculation.</summary>
    public static void RestoreDeltaTModel()
    {
        var s = Load<string>(DeltaTKey);
        if (Enum.TryParse<AstroTool.Core.Sky.DeltaTModel>(s, out var m) && Enum.IsDefined(m))
            AstroTool.Core.Sky.DeltaT.Model = m;
    }

    public static void StoreDeltaTModel(AstroTool.Core.Sky.DeltaTModel model) => Store(DeltaTKey, model.ToString());

    public static T? Load<T>(string key) where T : class
    {
        try
        {
            var s = Preferences.Default.Get<string?>(key, null);
            return s == null ? null : JsonSerializer.Deserialize<T>(s, Json);
        }
        catch (Exception ex) { AppLog.Error("SkySettings.Load", ex); return null; }
    }

    public static void Store<T>(string key, T value)
    {
        try { Preferences.Default.Set(key, JsonSerializer.Serialize(value, Json)); }
        catch (Exception ex) { AppLog.Error("SkySettings.Store", ex); }
    }
}
