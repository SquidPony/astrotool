using System.Text.Json;
using System.Text.Json.Serialization;
using AstroTool.Components.Pages;
using AstroTool.Core.Models;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;
using Microsoft.JSInterop;

namespace AstroTool.Services;

/// <summary>One step of a guided tour: what to do (UiActions) and the caption shown while the user looks.</summary>
public sealed class TourStep
{
    public string Title { get; set; } = "";
    /// <summary>Caption. *asterisks* mark the names of controls.</summary>
    public string Text { get; set; } = "";
    /// <summary>Actions for <see cref="UiActions.Run"/>: objects with an "action" name and that action's arguments.</summary>
    public List<JsonElement> Do { get; set; } = new();
    /// <summary>Control(s) to ring: a CSS selector, optionally "selector >> text it contains"; several separated by ",,".</summary>
    public string? Highlight { get; set; }
    /// <summary>On a scrolling page, the title of the card to bring to the top.</summary>
    public string? Scroll { get; set; }
    /// <summary>Where the caption card sits: "bottom" (default) or "top".</summary>
    public string At { get; set; } = "bottom";
}

/// <summary>A guided tour: a case study worked through the app's own tools.</summary>
public sealed class Tour
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<TourStep> Steps { get; set; } = new();
}

/// <summary>
/// Runs guided tours on the action layer. Tours are data (Tours/tours.json, embedded): each step is a list of
/// goal-based actions plus a caption, so a step works from any app state.
/// <para>
/// Two kinds of action. "State" actions (place, time, calendar, layers) accumulate through a tour: jumping to a
/// step replays the state actions of the steps before it. Everything else (page, view, selection, panel) is the
/// step's own scene and must be stated by each step that needs it; panels close unless the step opens one.
/// </para>
/// <para>
/// A tour borrows the app: the user's place, time, calendar and layers are remembered when it starts and put back
/// when it closes (unless they choose to stay), and nothing a tour does is saved to their settings.
/// </para>
/// </summary>
public sealed class TourService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly HashSet<string> StateActions = new(StringComparer.OrdinalIgnoreCase)
        { "setLocation", "setTime", "setLocalTime", "nextEvent", "live", "setRate", "setCalendar", "layer", "setHorizon" };

    private readonly UiActions _actions;
    private readonly AstronomyService _astro;
    private readonly SkySettings _settings;
    private readonly LocationService _places;
    private readonly IJSRuntime _js;
    private readonly Lazy<List<Tour>> _tours = new(Load);
    private Snapshot? _before;
    private ObserverLocation? _tourPlace;

    private sealed record Snapshot(ObserverLocation Place, bool Live, SkyTime Time, double Rate, CalendarKind Calendar, string Options);

    public TourService(UiActions actions, AstronomyService astro, SkySettings settings, LocationService places, IJSRuntime js)
    {
        _actions = actions; _astro = astro; _settings = settings; _places = places; _js = js;
        _actions.TourHandler = Handle;
    }

    public IReadOnlyList<Tour> Tours => _tours.Value;
    public Tour? Active { get; private set; }
    public int Index { get; private set; }
    public TourStep? Step => Active is { } t && Index < t.Steps.Count ? t.Steps[Index] : null;
    public bool IsLast => Active is { } t && Index == t.Steps.Count - 1;
    /// <summary>True while a step's actions are running.</summary>
    public bool Busy { get; private set; }
    /// <summary>What went wrong in the current step, if anything (shown on the card).</summary>
    public string? Error { get; private set; }
    public event Action? Changed;

    private static List<Tour> Load()
    {
        try
        {
            using var stream = typeof(TourService).Assembly.GetManifestResourceStream("tours.json")
                ?? throw new InvalidOperationException("tours.json is not embedded");
            return JsonSerializer.Deserialize<TourFile>(stream, Json)?.Tours ?? new();
        }
        catch (Exception ex) { AppLog.Error("TourService.Load", ex); return new(); }
    }

    private sealed class TourFile { public List<Tour> Tours { get; set; } = new(); }

    public async Task Start(string id, int step = 0)
    {
        var tour = Tours.FirstOrDefault(t => t.Id == id) ?? throw new ArgumentException("Unknown tour " + id);
        if (Active != null) await Close(restore: true);
        _before = new Snapshot(_astro.Location, _astro.IsLive, _astro.Now, _astro.Rate, _astro.Calendar,
            JsonSerializer.Serialize(_settings.Options, Json));
        _tourPlace = _astro.Location;
        _actions.Transient = true;
        Active = tour;
        Index = -1;
        await GoTo(step);
    }

    public Task Next() => Active is { } t && Index < t.Steps.Count - 1 ? GoTo(Index + 1) : Task.CompletedTask;
    public Task Back() => Active != null && Index > 0 ? GoTo(Index - 1) : Task.CompletedTask;

    public async Task GoTo(int index)
    {
        if (Active is not { } tour || Busy) return;
        index = Math.Clamp(index, 0, tour.Steps.Count - 1);
        Busy = true;
        Error = null;
        Changed?.Invoke();
        try
        {
            // Anything but "next": rebuild the state the earlier steps leave behind.
            if (index != Index + 1)
            {
                if (_before is { } b) RestoreState(b);
                foreach (var earlier in tour.Steps.Take(index))
                    foreach (var a in earlier.Do.Where(a => StateActions.Contains(Name(a))))
                        await Run(a);
                if (Home.Current is { IsReady: true } open) await open.ApplyOptionsUnsaved();
            }
            Index = index;
            var step = tour.Steps[index];
            if (Home.Current is { IsReady: true } sky && !step.Do.Any(a => Name(a).Equals("panel", StringComparison.OrdinalIgnoreCase)))
                await sky.TourPanel("none");
            foreach (var a in step.Do) await Run(a);
            _tourPlace = _astro.Location;
            await Decorate(step);
        }
        catch (Exception ex)
        {
            AppLog.Error("TourService.GoTo", ex);
            Error = ex.Message;
        }
        finally
        {
            Busy = false;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// End the tour. With <paramref name="restore"/> the user's place, time, calendar and layers come back;
    /// without it the app stays where the tour left it (the place still isn't saved as theirs).
    /// </summary>
    public async Task Close(bool restore = true)
    {
        if (Active == null) return;
        Active = null;
        Index = 0;
        Error = null;
        _actions.Transient = false;
        try
        {
            await _js.InvokeVoidAsync("AstroTool.tour.highlight", (string?)null, false);
            if (restore && _before is { } b)
            {
                RestoreState(b);
                if (Home.Current is { IsReady: true } sky)
                {
                    await sky.TourPanel("none");
                    await sky.ClearSelection();
                    await sky.ApplyOptionsUnsaved();
                }
            }
            else if (!restore) _settings.Save(); // staying: the layers on screen are now the user's layers
        }
        catch (Exception ex) { AppLog.Error("TourService.Close", ex); }
        _before = null;
        Changed?.Invoke();
    }

    /// <summary>Put back the place, clock, calendar and layer options from before the tour (not yet sent to the sky view).</summary>
    private void RestoreState(Snapshot b)
    {
        // Don't undo a place the user picked themselves in Settings while the tour was open.
        if (ReferenceEquals(_astro.Location, _tourPlace) && !ReferenceEquals(_astro.Location, b.Place)) _places.Visit(b.Place);
        _tourPlace = _astro.Location;
        _astro.Calendar = b.Calendar;
        _astro.StopRange();
        if (b.Live) _astro.GoLive();
        else { _astro.SetSimulatedTime(b.Time); _astro.SetRate(b.Rate); }
        var saved = JsonSerializer.Deserialize<SkyOptions>(b.Options, Json)!;
        // Only settable properties: FovW, FovH, FovRot and FovName are worked out from the picked instrument.
        foreach (var p in typeof(SkyOptions).GetProperties().Where(p => p.CanWrite)) p.SetValue(_settings.Options, p.GetValue(saved));
    }

    private async Task Run(JsonElement action)
    {
        string name = Name(action);
        var result = JsonSerializer.Deserialize<JsonElement>(await _actions.Run(name, action.GetRawText()));
        if (!result.GetProperty("ok").GetBoolean())
            throw new InvalidOperationException($"{name}: {result.GetProperty("error").GetString()}");
        // Let the page render between actions (a panel opening, a page change).
        await Task.Delay(40);
    }

    private static string Name(JsonElement action) =>
        action.ValueKind == JsonValueKind.Object && action.TryGetProperty("action", out var n) ? n.GetString() ?? "" : "";

    private async Task Decorate(TourStep step)
    {
        try
        {
            if (!string.IsNullOrEmpty(step.Scroll)) await _js.InvokeVoidAsync("AstroTool.tour.scrollTo", step.Scroll);
            await _js.InvokeVoidAsync("AstroTool.tour.highlight", step.Highlight, string.IsNullOrEmpty(step.Scroll));
        }
        catch (Exception ex) when (ex is JSException or JSDisconnectedException) { AppLog.Error("TourService.Decorate", ex); }
    }

    /// <summary>The "tour" action for scripts: {cmd: list | start | next | back | goto | close | state, id, step, restore}.</summary>
    private async Task<object?> Handle(JsonElement a)
    {
        string cmd = a.TryGetProperty("cmd", out var c) ? c.GetString() ?? "state" : "state";
        switch (cmd)
        {
            case "list": return Tours.Select(t => new { t.Id, t.Title, steps = t.Steps.Count }).ToList();
            case "start": await Start(a.GetProperty("id").GetString()!, a.TryGetProperty("step", out var s0) ? s0.GetInt32() : 0); break;
            case "next": await Next(); break;
            case "back": await Back(); break;
            case "goto": await GoTo(a.GetProperty("step").GetInt32()); break;
            case "close": await Close(!a.TryGetProperty("restore", out var r) || r.GetBoolean()); break;
            case "state": break;
            default: throw new ArgumentException("Unknown tour command " + cmd);
        }
        return new { id = Active?.Id, step = Index, count = Active?.Steps.Count ?? 0, title = Step?.Title, text = Step?.Text, error = Error };
    }
}
