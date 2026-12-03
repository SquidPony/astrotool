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

    public UiActions(NavigationManager nav, AstronomyService astro, SkySettings settings, LocationService places)
    {
        _nav = nav; _astro = astro; _settings = settings; _places = places;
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
                "setLocation" => Do(() => _places.Set(new ObserverLocation
                {
                    Latitude = Num(a, "lat") ?? 0, Longitude = Num(a, "lon") ?? 0, AltitudeMeters = Num(a, "height") ?? 0,
                    Name = Str(a, "name") ?? "Custom", TimeZoneId = Str(a, "tz"),
                })),
                "select" => await Select(Str(a, "id")!, Bool(a, "center") ?? true, Num(a, "fov")),
                "clearSelection" => await WithSky(async sky => { await sky.ClearSelection(); return true; }),
                "setView" => await WithSky(async sky => { await sky.SetView(Num(a, "az") ?? 180, Num(a, "alt") ?? 30, Num(a, "fov") ?? 100, (int)(Num(a, "ms") ?? 0)); return true; }),
                "setHorizon" => Do(() => _places.SetHorizon(string.IsNullOrWhiteSpace(Str(a, "text")) ? null : Core.Sky.HorizonProfile.Parse(Str(a, "text")!))),
                "layer" => await Layer(Str(a, "name")!, a.TryGetProperty("value", out var v) ? v : default),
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

    private Task<object> Select(string id, bool center, double? fov) =>
        WithSky(async sky => await sky.Select(id, center, fov) ? id : throw new ArgumentException("Unknown object " + id));

    private Task<object> Layer(string name, JsonElement value) => WithSky(async sky =>
    {
        var prop = typeof(SkyOptions).GetProperties().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException("Unknown layer " + name);
        object v = prop.PropertyType == typeof(bool) ? value.GetBoolean()
            : prop.PropertyType == typeof(double) ? value.GetDouble()
            : value.GetString()!;
        prop.SetValue(_settings.Options, v);
        await sky.ApplyOptions();
        return true;
    });

    private static string? Str(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static double? Num(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
    private static bool? Bool(JsonElement a, string k) => a.ValueKind == JsonValueKind.Object && a.TryGetProperty(k, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : null;
}
