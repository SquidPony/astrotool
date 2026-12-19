using System.Text.Json;
using AstroTool.Core.Services;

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
    // Settings › Display (ComfortSettings, kept in their own preferences): the labels' size and the colour-blind-safe
    // line colours, for the renderer only like the field above.
    public double TextScale => ComfortSettings.TextScale;
    public bool ColorSafe => ComfortSettings.ColorSafe;
}

/// <summary>Persists user preferences (MAUI Preferences: per-app storage on every platform). The sky options, which hold
/// her own lines and instruments, are guarded as the field log is (<see cref="GuardedJson{T}"/>, review 2 #6): stored
/// options that do not read are set aside before anything is saved over them, and the previous copy is used.</summary>
public sealed class SkySettings
{
    private const string Key = "sky.options.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string What = "The sky options (my lines, instruments and layers)";

    private GuardedJson<SkyOptions> _guard;

    public SkyOptions Options { get; private set; }

    /// <summary>Where unreadable values are copied (the app's data folder; shared with the field log and horizons).</summary>
    public static string SetAsideFolder => Path.Combine(FileSystem.AppDataDirectory, "set-aside");

    /// <summary>A JSON value of the app's settings guarded as the field log is (set aside when unreadable, previous copy
    /// kept, a failed save reported), review 2 #6.</summary>
    public static GuardedJson<T> Guard<T>(string key, string what) where T : class =>
        new(key, what, k => Preferences.Default.Get<string?>(k, null), (k, v) => Preferences.Default.Set(k, v), SetAsideFolder, Json);

    /// <summary>What happened when the options were loaded (set aside, previous copy used), and why the last save failed.</summary>
    public IReadOnlyList<string> Notices => _guard.LastError is { } e ? _guard.Notes.Append(e).ToList() : _guard.Notes;

    public SkySettings()
    {
        _guard = Guard<SkyOptions>(Key, What);
        Options = _guard.Load() ?? new SkyOptions();
        foreach (var n in _guard.Notes) AppLog.Info("Sky options: " + n);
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

    public void Save()
    {
        if (_guard.Save(ToSave()) is { } error) AppLog.Info("Sky options: " + error);
    }

    // ---------- a shared view's layers, for that view only (review 3 #2) ----------
    // A view link shows its layers and grid in the options on screen, but every save writes her own values for them
    // instead, until she changes one (then that one is hers) or chooses to keep them. The next start shows her own.

    private Dictionary<string, (object? Own, object? Shown)>? _shown;

    /// <summary>True while some layers on screen are a view link's and not hers.</summary>
    public bool ShowingLinkLayers => _shown is { Count: > 0 };

    /// <summary>Show these option values (names as in <see cref="AstroTool.Core.Sky.ViewLink.ShownOptions"/>) on screen
    /// without making them hers. A second link over the first still keeps her values from before the first.</summary>
    public void ShowLayers(IReadOnlyDictionary<string, object?> values)
    {
        _shown ??= new(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in values)
        {
            if (Property(name) is not { } p || (value != null && !p.PropertyType.IsInstanceOfType(value))) continue;
            var current = p.GetValue(Options);
            var own = _shown.TryGetValue(p.Name, out var was) && Equals(was.Shown, current) ? was.Own : current;
            p.SetValue(Options, value);
            if (Equals(own, value)) _shown.Remove(p.Name);
            else _shown[p.Name] = (own, value);
        }
    }

    /// <summary>Make the link's layers on screen hers, and save them.</summary>
    public void KeepLinkLayers()
    {
        _shown = null;
        Save();
    }

    /// <summary>Put her own layers back on screen (those she has not changed since the link). Nothing is saved.</summary>
    public void RestoreOwnLayers()
    {
        if (_shown is { } shown)
            foreach (var (name, (own, linkValue)) in shown)
                if (Property(name) is { } p && Equals(p.GetValue(Options), linkValue)) p.SetValue(Options, own);
        _shown = null;
    }

    /// <summary>The options to write: as on screen, with her own value for each layer a link shows and she has not
    /// changed since. One she has changed is hers from now on.</summary>
    private SkyOptions ToSave()
    {
        if (_shown is not { Count: > 0 } shown) return Options;
        foreach (var name in shown.Keys.ToList())
            if (Property(name) is not { } p || !Equals(p.GetValue(Options), shown[name].Shown)) shown.Remove(name);
        if (shown.Count == 0) return Options;
        var copy = JsonSerializer.Deserialize<SkyOptions>(JsonSerializer.Serialize(Options, Json), Json)!;
        foreach (var (name, (own, _)) in shown) Property(name)!.SetValue(copy, own);
        return copy;
    }

    private static System.Reflection.PropertyInfo? Property(string name)
    {
        var p = typeof(SkyOptions).GetProperty(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.IgnoreCase);
        return p is { CanWrite: true } && (p.PropertyType == typeof(bool) || p.PropertyType == typeof(string)) ? p : null;
    }

    /// <summary>Read the options again from storage (after a restore wrote them: BackupService), through a fresh guard.
    /// The same <see cref="Options"/> object is updated in place (the views hold it): with the stored options, or the
    /// defaults when there are none or they do not read (then set aside), never the ones in memory from before, which the
    /// next save would write over the restored ones (review 2 #6). Nothing is saved.</summary>
    public void Reload()
    {
        var guard = Guard<SkyOptions>(Key, What);
        var fresh = guard.Load() ?? new SkyOptions();
        foreach (var n in guard.Notes) AppLog.Info("Sky options: " + n);
        foreach (var p in typeof(SkyOptions).GetProperties().Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0))
            p.SetValue(Options, p.GetValue(fresh));
        _guard = guard;
        _shown = null; // the restored options are hers
    }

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
