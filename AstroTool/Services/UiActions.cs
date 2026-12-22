using System.Text.Json;
using AstroTool.Components.Pages;
using AstroTool.Core.Models;
using AstroTool.Core.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace AstroTool.Services;

/// <summary>
/// Goal-based UI actions for QA scripts and (later) tutorials. Every action brings the app to the state it needs
/// first (e.g. "select" opens the sky view itself), so a script or tutorial step works wherever the user has
/// wandered. Exposed to JavaScript as <c>AstroTool.actions.run(name, args)</c>; results are plain JSON.
/// </summary>
public sealed class UiActions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly NavigationManager _nav;
    private readonly AstronomyService _astro;
    private readonly SkySettings _settings;
    private readonly LocationService _places;

    /// <summary>
    /// While true (a guided tour is running) place and layer changes are not saved, so quitting mid-tour
    /// leaves the user's own site and layers as they were.
    /// </summary>
    public bool Transient { get; set; }

    /// <summary>Handles the "tour" action (set by <see cref="TourService"/>).</summary>
    public Func<JsonElement, Task<object?>>? TourHandler { get; set; }

    public UiActions(NavigationManager nav, AstronomyService astro, SkySettings settings, LocationService places)
    {
        _nav = nav; _astro = astro; _settings = settings; _places = places;
    }

    private readonly TerrainService? _terrain;

    /// <summary>With the terrain service (DI picks the constructor with the most services it can supply).</summary>
    public UiActions(NavigationManager nav, AstronomyService astro, SkySettings settings, LocationService places, TerrainService terrain)
        : this(nav, astro, settings, places)
    {
        _terrain = terrain;
    }

    [JSInvokable]
    public async Task<string> Run(string name, string? argsJson)
    {
        try
        {
            var a = string.IsNullOrWhiteSpace(argsJson) ? default : JsonSerializer.Deserialize<JsonElement>(argsJson);
            object? result = name switch
            {
                "state" => State(),
                "goto" => await GoTo(Str(a, "page") ?? "/"),
                "live" => Do(() => { _astro.StopRange(); _astro.GoLive(); }),
                "setTime" => Do(() => { _astro.StopRange(); _astro.SetSimulatedTime(Core.Sky.SkyTime.Parse(Str(a, "utc")!)); }),
                "setRate" => Do(() => _astro.SetRate(Num(a, "rate") ?? 1)),
                "setLocation" => SetLocation(a),
                "visit" => Do(() => _places.VisitAsGuest(Place(a))),
                "returnHome" => Do(_places.ReturnHome),
                "setCalendar" => Do(() => { _astro.Calendar = Enum.Parse<Core.Sky.CalendarKind>(Str(a, "kind") ?? "Auto", true); _astro.SetSimulatedTime(_astro.Now); }),
                "setLocalTime" => SetLocalTime(a),
                "timeStep" => MoveTime(Core.Sky.TimeJumps.Step(_astro.Now, Enum.Parse<Core.Sky.TimeStep>(Str(a, "step") ?? "SolarDay", true), (int)(Num(a, "dir") ?? 1))),
                "timeJump" => TimeJump(Str(a, "target")!, (Num(a, "dir") ?? 1) >= 0, Str(a, "id")),
                "seasonOfYear" => MoveTime(Core.Sky.TimeJumps.SunLongitudeInYear((int)(Num(a, "year") ?? 2000), Num(a, "lon") ?? 90, _astro.Clock).Time),
                "nextEvent" => NextEvent(Str(a, "body"), Str(a, "kind")!, Num(a, "days") ?? 2, Num(a, "offsetMinutes") ?? 0),
                "panel" => await WithSky(async sky => { await sky.TourPanel(Str(a, "name") ?? "none", Num(a, "az"), Num(a, "alt")); return true; }),
                "toolsLunar" => await WithTools(async t => { await t.TourLunar((int)(Num(a, "back") ?? 2), (int)(Num(a, "ahead") ?? 18)); return true; }),
                "toolsHeliacal" => await WithTools(async t => { await t.TourHeliacal(Str(a, "id")!, Num(a, "av")); return true; }),
                "wait" => await Wait((int)(Num(a, "ms") ?? 300)),
                "tour" =>TourHandler is { } th ? await th(a) : throw new InvalidOperationException("Tours are not available"),
                "select" => await Select(Str(a, "id")!, Bool(a, "center") ?? true, Num(a, "fov")),
                "clearSelection" => await WithSky(async sky => { await sky.ClearSelection(); return true; }),
                "setView" => await WithSky(async sky => { await sky.SetView(Num(a, "az") ?? 180, Num(a, "alt") ?? 30, Num(a, "fov") ?? 100, (int)(Num(a, "ms") ?? 0)); return true; }),
                "setHorizon" => Do(() => _places.SetHorizon(string.IsNullOrWhiteSpace(Str(a, "text")) ? null : Core.Sky.HorizonProfile.Parse(Str(a, "text")!))),
                "layer" => await Layer(Str(a, "name")!, a.TryGetProperty("value", out var v) ? v : default),
                "computeHorizon" => await ComputeHorizon(a),
                _ => throw new ArgumentException("Unknown action " + name),
            };
            return JsonSerializer.Serialize(new { ok = true, result }, Json);
        }
        catch (Exception ex)
        {
            AppLog.Error("UiActions." + name, ex);
            return JsonSerializer.Serialize(new { ok = false, error = ex.Message }, Json);
        }
    }

    private object State() => new
    {
        page = "/" + _nav.ToBaseRelativePath(_nav.Uri),
        utc = _astro.Now.ToString(),
        jd = _astro.Now.JulianDay,
        live = _astro.IsLive,
        rate = _astro.Rate,
        location = _astro.Location,
        zone = _astro.Zone.Id,
        skyReady = Home.Current?.IsReady ?? false,
        selected = Home.Current?.SelectedId,
    };

    private static object Do(Action a) { a(); return true; }
    private static async Task<object> Wait(int ms) { await Task.Delay(Math.Clamp(ms, 0, 5000)); return true; }

    /// <summary>A place by preset name ("place": start or part of a name in Places.Presets) or by coordinates.</summary>
    private object SetLocation(JsonElement a)
    {
        var loc = Place(a);
        if (Transient) _places.Visit(loc); else _places.Set(loc);
        return loc.Name ?? "";
    }

    /// <summary>
    /// The place an action names: a preset ("place") or coordinates. "visit" shows it as a guest place with the way
    /// back, as the historical-eclipse tool's "Sky ›" does (nothing saved).
    /// </summary>
    private static ObserverLocation Place(JsonElement a)
    {
        if (Str(a, "place") is { } place)
        {
            return Core.Models.Places.Presets.FirstOrDefault(p => p.Name.StartsWith(place, StringComparison.OrdinalIgnoreCase))
                ?? Core.Models.Places.Presets.FirstOrDefault(p => p.Name.Contains(place, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException("Unknown place " + place);
        }
        return new ObserverLocation
        {
            Latitude = Num(a, "lat") ?? 0, Longitude = Num(a, "lon") ?? 0, AltitudeMeters = Num(a, "height") ?? 0,
            Name = Str(a, "name") ?? "Custom", TimeZoneId = Str(a, "tz"),
        };
    }

    /// <summary>
    /// A wall-clock date on the observer's clock: astronomical year (0 = 1 BCE), in the calendar given
    /// ("calendar": Julian, Gregorian or Auto; default the calendar in use). Pauses unless "pause" is false.
    /// </summary>
    private object SetLocalTime(JsonElement a)
    {
        var cal = Str(a, "calendar") is { } c ? Enum.Parse<Core.Sky.CalendarKind>(c, true) : _astro.Calendar;
        var local = new Core.Sky.CalendarDate((int)(Num(a, "year") ?? 2000), (int)(Num(a, "month") ?? 1), (int)(Num(a, "day") ?? 1),
            (int)(Num(a, "hour") ?? 0), (int)(Num(a, "minute") ?? 0), 0, cal);
        var t = _astro.Clock.FromLocal(local);
        _astro.StopRange();
        _astro.SetSimulatedTime(t);
        if (Bool(a, "pause") ?? true) _astro.SetRate(0);
        return t.ToString();
    }

    /// <summary>Jump (paused) to the next event of a kind (SkyEventKind name) for a body after the current instant.</summary>
    /// <summary>Stop playback and show <paramref name="t"/>; returns its UT text.</summary>
    private object MoveTime(Core.Sky.SkyTime t)
    {
        _astro.StopRange();
        _astro.SetSimulatedTime(t);
        _astro.SetRate(0);
        return t.ToString();
    }

    /// <summary>
    /// The Time panel's "previous / next": a <see cref="Core.Sky.TimeTarget"/> name ("JuneSolstice", "MajorStandstill",
    /// …), "Rising" or "HeliacalRising" of <paramref name="id"/> (default: the selected object), or "Lon:45" for the
    /// Sun at that apparent longitude.
    /// </summary>
    private object TimeJump(string target, bool forward, string? id)
    {
        var now = _astro.Now;
        var where = _astro.Where;
        if (target.StartsWith("Lon:", StringComparison.OrdinalIgnoreCase))
            return MoveTime(Core.Sky.TimeJumps.SunAtLongitude(double.Parse(target[4..], System.Globalization.CultureInfo.InvariantCulture), now, forward));
        id ??= Home.Current?.SelectedId;
        switch (target.ToLowerInvariant())
        {
            case "rising":
                return MoveTime(Core.Sky.TimeJumps.Rising(id ?? throw new ArgumentException("No object selected"), now, where, forward)
                    ?? throw new InvalidOperationException($"{id} does not rise within two days"));
            case "heliacalrising":
                var star = Core.Sky.SkyCatalog.Star(id ?? throw new ArgumentException("No object selected"))
                    ?? throw new ArgumentException($"{id} is not a catalogue star");
                return MoveTime(Core.Sky.TimeJumps.HeliacalRising(star, now, where, forward)
                    ?? throw new InvalidOperationException($"No heliacal rising of {id}"));
        }
        var kind = Enum.Parse<Core.Sky.TimeTarget>(target, true);
        if (kind is Core.Sky.TimeTarget.MajorStandstill or Core.Sky.TimeTarget.MinorStandstill)
        {
            var r = Core.Sky.TimeJumps.Standstill(kind == Core.Sky.TimeTarget.MajorStandstill, now, where, forward);
            MoveTime(r.North.Time);
            return new { utc = r.North.Time.ToString(), north = r.North.DeclinationDeg, south = r.South.DeclinationDeg, southUtc = r.South.Time.ToString() };
        }
        return MoveTime(Core.Sky.TimeJumps.Jump(kind, now, forward));
    }

    private object NextEvent(string? body, string kind, double days, double offsetMinutes)
    {
        var k = Enum.Parse<Core.Sky.SkyEventKind>(kind, true);
        var now = _astro.Now;
        var ev = Core.Sky.EventEngine.Find(now, now.AddDays(days), _astro.Where, includePlanets: body is not (null or "sun" or "moon"))
            .Where(e => e.Kind == k && (body == null || e.BodyId == body) && e.Time >= now).OrderBy(e => e.Time).FirstOrDefault()
            ?? throw new InvalidOperationException($"No {kind} for {body} in the next {days} days");
        _astro.StopRange();
        _astro.SetSimulatedTime(ev.Time.AddMinutes(offsetMinutes));
        _astro.SetRate(0);
        return ev.Time.ToString();
    }

    private async Task<object> GoTo(string page)
    {
        if (!page.StartsWith('/')) page = "/" + page;
        _nav.NavigateTo(page);
        await Task.Delay(50);
        return page;
    }

    /// <summary>Open the sky view if needed and wait until it is ready, then act on it.</summary>
    private async Task<object> WithSky(Func<Home, Task<object>> act)
    {
        if (Home.Current is not { IsReady: true })
        {
            _nav.NavigateTo("/");
            for (int i = 0; i < 100 && Home.Current is not { IsReady: true }; i++) await Task.Delay(50);
        }
        var sky = Home.Current ?? throw new InvalidOperationException("Sky view did not open");
        return await act(sky);
    }

    /// <summary>Open the Tools page if needed and wait until it has rendered, then act on it.</summary>
    private async Task<object> WithTools(Func<ToolsPage, Task<object>> act)
    {
        if (_nav.ToBaseRelativePath(_nav.Uri).Split('?')[0] != "tools" || ToolsPage.Current == null)
        {
            ToolsPage.Current = null;
            _nav.NavigateTo("/tools");
            for (int i = 0; i < 100 && ToolsPage.Current == null; i++) await Task.Delay(50);
        }
        var tools = ToolsPage.Current ?? throw new InvalidOperationException("Tools page did not open");
        return await act(tools);
    }

    private Task<object> Select(string id, bool center, double? fov) =>
        WithSky(async sky => await sky.Select(id, center, fov) ? id : throw new ArgumentException("Unknown object " + id));

    private async Task<object> Layer(string name, JsonElement value)
    {
        var prop = typeof(SkyOptions).GetProperties().FirstOrDefault(p => p.CanWrite && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("Unknown layer " + name);
        object v = prop.PropertyType == typeof(bool) ? value.GetBoolean()
            : prop.PropertyType == typeof(double) ? value.GetDouble()
            : value.GetString()!;
        if (Transient)
        {
            // A tour's layer change: not saved, and no need to open the sky view for it (it reads the options when it opens).
            prop.SetValue(_settings.Options, v);
            if (Home.Current is { IsReady: true } open) await open.ApplyOptionsUnsaved();
            return true;
        }
        return await WithSky(async sky =>
        {
            prop.SetValue(_settings.Options, v);
            await sky.ApplyOptions();
            return true;
        });
    }

    /// <summary>
    /// Compute the current site's horizon from terrain tiles and (unless "save" is false) save it as the site's profile.
    /// Args: distanceKm (50), eye (1.6 m), step (0.25°), k (0.13), detail ("fine" | "standard"), ground (m, optional).
    /// </summary>
    private async Task<object> ComputeHorizon(JsonElement a)
    {
        var terrain = _terrain ?? throw new InvalidOperationException("Terrain service not available");
        var o = new Core.Sky.TerrainHorizonOptions
        {
            MaxDistanceM = (Num(a, "distanceKm") ?? 50) * 1000,
            EyeHeightM = Num(a, "eye") ?? 1.6,
            AzimuthStepDeg = Num(a, "step") ?? 0.25,
            RefractionK = Num(a, "k") ?? 0.13,
            FarAngularResolution = Str(a, "detail") == "standard" ? 0.003 : 0.0015,
            GroundElevationM = Num(a, "ground"),
        };
        var r = await terrain.ComputeAsync(o) ?? throw new InvalidOperationException(terrain.Error ?? "Horizon computation failed");
        if (Bool(a, "save") ?? true) terrain.Save();
        return new
        {
            points = r.Points.Count,
            minAlt = r.Points.Min(p => p.Alt),
            maxAlt = r.Points.Max(p => p.Alt),
            maxAltAz = r.Points.MaxBy(p => p.Alt)!.Az,
            groundM = r.GroundElevationM,
            demGroundM = r.DemGroundElevationM,
            groundShiftM = r.GroundShiftM,
            tiles = r.Tiles,
            downloaded = terrain.Downloaded,
            missingTiles = r.MissingTiles,
            raysAtLimit = r.RaysAtLimit,
            seconds = terrain.Elapsed.TotalSeconds,
        };
    }

    private static string? Str(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static double? Num(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    private static bool? Bool(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
}
