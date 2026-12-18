using System.Text.Json;

namespace AstroTool.Services;

/// <summary>Sky view layer options. Property names match the renderer's option keys (camelCase over interop).</summary>
public sealed class SkyOptions
{
    public bool Constellations { get; set; }  // off by default (owner, 2026-12-07), like names and daylight
    public bool Bounds { get; set; }
    public bool ConNames { get; set; }
    public string Grid { get; set; } = "none"; // none | altaz | eq (J2000) | eqdate (true equator and equinox of date)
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
    // Layers › My lines: the user's own declination, azimuth and altitude lines and bearings to places (Core SkyLine),
    // drawn when MyLines is on. Options saved before these existed load with none and the layer off.
    public bool MyLines { get; set; }
    public List<AstroTool.Core.Sky.SkyLine> UserLines { get; set; } = new();
    public double LimitMag { get; set; } = 6.5;
    public double StarScale { get; set; } = 1;
    public bool SkyMatch { get; set; }        // show only what an eye under this sky sees (with extinction)
    public double Nelm { get; set; } = 6.0;   // faintest star at the zenith, the sky's own limit
    public double Reach { get; set; }         // magnitudes binoculars or a telescope add, drawn as rings
    public double InkAlpha { get; set; } = 1;     // opacity of names, lines and markers
    public double TerrainAlpha { get; set; } = 1; // opacity of the skyline
    public bool HorizonBand { get; set; }     // the skyline's altitude ± as a faint band (where its source states one); off by default
    public bool DeltaTArcs { get; set; } = true; // Layers › ΔT uncertainty: before 1000 CE, the Moon's, Sun's and planets' places for ΔT ± σ as faint arcs
    public bool Perf { get; set; }            // Settings › Record performance (testing): timings to the system log
    public bool Targets { get; set; }         // Settings › Telescope targets list: Search shows the showpieces list (opt-in)
    public bool Moonlight { get; set; } = true; // the Moon, when up, brightens the sky and hides faint stars and the Milky Way
    // Cultural star lists (off by default; options saved before they existed load with false).
    public bool MulApin { get; set; }         // MUL.APIN's stars of Enlil, Anu and Ea (wwwroot/data/mulapin.json)
    public bool EgyptDecans { get; set; }     // Egyptian decans with published identifications (wwwroot/data/decans.json)
    // Famous deep pictures (HDF, HUDF, Webb's first deep field…): where they were taken (Core FamousDeepLooks). Off by default.
    public bool DeepLooks { get; set; }

    // Field of view of an instrument, drawn in the sky view: Settings › Instruments holds the list, Layers picks one.
    // Options saved before these existed load with the defaults below (missing JSON properties keep their initial values).
    public bool Fov { get; set; }             // draw the picked instrument's field
    public int FovPick { get; set; }          // index into Instruments
    public bool FovOnSelected { get; set; }   // about the selected object rather than the view centre
    public List<AstroTool.Core.Sky.Instrument> Instruments { get; set; } = new()
    {
        new() { Name = "Binoculars 10×50", Kind = AstroTool.Core.Sky.Instrument.Binoculars, TrueFieldDeg = 6.5 },
        new() { Name = "80 mm f/7.5 + 25 mm", Kind = AstroTool.Core.Sky.Instrument.Telescope, FocalLengthMm = 600, EyepieceMm = 25, ApparentFieldDeg = 52 },
    };

    private AstroTool.Core.Sky.Instrument? Picked => Fov && FovPick >= 0 && FovPick < Instruments.Count ? Instruments[FovPick] : null;
    // For the renderer only (read-only, so they are written with the options and ignored when read back): the picked
    // field in degrees (FovH 0 = a circle), the camera frame's turn, and the text beside the outline.
    public double FovW => Picked?.Field()?.Width ?? 0;
    public double FovH => Picked?.Field()?.Height ?? 0;
    public double FovRot => Picked?.RotationDeg ?? 0;
    public string FovName => Picked?.Label() ?? "";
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
