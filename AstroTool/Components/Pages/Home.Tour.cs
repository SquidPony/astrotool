using Microsoft.JSInterop;

namespace AstroTool.Components.Pages;

// Hooks for the action layer and guided tours (Services/UiActions.cs, Services/TourService.cs).
public partial class Home
{
    /// <summary>
    /// Open one of the sky view's panels ("search", "layers", "time", "sightline") or close them ("none").
    /// For the Sightline panel, az/alt (degrees) turn the view there first, so the panel opens on that direction
    /// exactly as it does when the user points the crosshair and taps ∡.
    /// </summary>
    public async Task TourPanel(string name, double? az = null, double? alt = null)
    {
        var panel = Enum.TryParse<Panel>(name, true, out var p) ? p : throw new ArgumentException("Unknown panel " + name);
        if (panel == Panel.Sightline && az is { } a && alt is { } h)
        {
            await SetView(a, h, Math.Min(_view.Fov, 40), 0);
            _view = (a, h, Math.Min(_view.Fov, 40));
        }
        if (_panel != Panel.None)
        {
            // Close first so the panel is rebuilt from the current view and clock.
            _panel = Panel.None;
            StateHasChanged();
            await Task.Delay(30);
        }
        _panel = panel;
        StateHasChanged();
    }

    /// <summary>Send the layer options to the renderer without saving them (a tour's temporary layers).</summary>
    public async Task ApplyOptionsUnsaved()
    {
        await JS.InvokeVoidAsync("AstroTool.sky.setOptions", O);
        await PushFrame();
        StateHasChanged();
    }
}
