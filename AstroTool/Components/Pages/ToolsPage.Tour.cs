namespace AstroTool.Components.Pages;

// Hooks for the action layer and guided tours (Services/UiActions.cs): run the page's own tools as the user would.
public partial class ToolsPage
{
    /// <summary>The page most recently shown, for the action layer.</summary>
    public static ToolsPage? Current { get; internal set; }

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender) Current = this;
    }

    // The page reads the clock when it opens; a tour may have moved the clock or the site since.
    private void TourRefresh()
    {
        _now = Astronomy.Now;
        _clock = Astronomy.Clock;
    }

    /// <summary>Lunar extremes: set the scan range (years before and after the clock's date) and scan.</summary>
    public Task TourLunar(int yearsBack, int yearsAhead) => InvokeAsync(() =>
    {
        TourRefresh();
        _fromYearsBack = yearsBack;
        _toYearsAhead = yearsAhead;
        ScanLunar();
        StateHasChanged();
    });

    /// <summary>Heliacal rising and setting: pick a star by id, optionally set the arcus visionis, compute.</summary>
    public Task TourHeliacal(string starId, double? arcusVisionis) => InvokeAsync(async () =>
    {
        TourRefresh();
        PickStar(starId);
        if (_star == null) throw new ArgumentException("Unknown star " + starId);
        SetMethod(false);  // the tour teaches the arcus visionis method; the physical option may be left on
        if (arcusVisionis is { } av) _av = av;
        await ComputeHeliacal();
        StateHasChanged();
    });
}
