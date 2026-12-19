using System.Globalization;
using System.Text;
using AstroTool.Core.Sky;
using Microsoft.JSInterop;

namespace AstroTool.Components.Pages;

// Trace the skyline by sweeping the camera crosshair along it (W35; DECISIONS.md 2026-12-18 "Sweep-traced skyline").
// The view centre's true azimuth and altitude (the corrected heading, as for a recorded sightline) are binned every
// 0.5° by SkylineTrace; Finish shows what saving would do, and nothing is saved until she taps Save.
public partial class Home
{
    private SkylineTrace? _trace;
    private bool _tracePaused, _traceConfirmCancel;
    private TraceMerge? _traceReview;      // the review step: what Save would write
    private string? _traceHeading;         // how the heading was got when the trace started (for the source label)
    private double _traceSigma;            // heading ± in force, refreshed twice a second
    private long _traceSigmaAt, _traceSentAt, _traceShownAt;
    private int _traceSentVersion = -1, _traceShownCount = -1;

    /// <summary>Degrees of azimuth traced so far.</summary>
    private double TracedDeg => (_trace?.Count ?? 0) * SkylineTrace.BinDeg;

    private async Task StartTrace()
    {
        if (Places.PhoneReadingRefusal("No trace started") is { } no) { _toast = no; return; }
        if (Sensors.GyroDrives && !Sensors.UsingGyro)
        {
            _toast = "North is not set yet: anchor the gyro heading first (☉ on an object in the crosshair, or a known bearing).";
            return;
        }
        if (Sensors.UsingGyro && GyroHeading.RecordRefusal(Sensors.HeadingSigmaDeg) is { } drifted) { _toast = drifted; return; }
        _trace = new SkylineTrace();
        _tracePaused = _traceConfirmCancel = false;
        _traceReview = null;
        _traceSigmaAt = 0;
        _traceSentVersion = _traceShownCount = -1;
        _traceHeading = Sensors.UsingGyro && Sensors.GyroAnchor is { } ga
            ? $"gyro anchored on {ga.Target}"
            : $"compass, declination {Sensors.MagneticDeclination.ToString("0.0", CultureInfo.InvariantCulture)}°, correction {Sensors.HeadingCorrection.ToString("+0.0;−0.0", CultureInfo.InvariantCulture)}°";
        await SendTrace(force: true);
        _toast = "Keep the crosshair on the skyline and pan slowly; the blue line is what has been traced. Going back over a stretch replaces it.";
    }

    /// <summary>Called with every attitude reading while the live sky runs (OnAttitude).</summary>
    private async Task FeedTrace()
    {
        if (_trace == null || _tracePaused || _traceReview != null || !_camera || _flat || _sight != null || _bearing != null) return;
        long now = Environment.TickCount64;
        if (now - _traceSigmaAt > 500)
        {
            _traceSigmaAt = now;
            _traceSigma = Sensors.HeadingSigmaDeg;
            if (Sensors.UsingGyro && GyroHeading.RecordRefusal(_traceSigma) is { } drifted)
            {
                PauseTrace();
                _toast = "Trace paused. " + drifted;
                StateHasChanged();
                return;
            }
        }
        _trace.Add(Sensors.Azimuth, Sensors.Altitude, _traceSigma);
        await SendTrace();
        if (_trace.Count != _traceShownCount && now - _traceShownAt > 500)
        {
            _traceShownAt = now;
            _traceShownCount = _trace.Count;
            StateHasChanged();
        }
    }

    // The traced stretches to the renderer, at most five times a second.
    private async Task SendTrace(bool force = false)
    {
        long now = Environment.TickCount64;
        if (!force && (_trace == null || _trace.Version == _traceSentVersion || now - _traceSentAt < 200)) return;
        _traceSentAt = now;
        _traceSentVersion = _trace?.Version ?? -1;
        var runs = _trace?.Runs().Select(r => r.Points.SelectMany(p => new[] { Math.Round(p.Az, 3), Math.Round(p.Alt, 3) }).ToArray()).ToArray();
        await JS.InvokeVoidAsync("AstroTool.sky.setTrace", (object?)runs);
    }

    private void PauseTrace()
    {
        _tracePaused = true;
        _trace?.Break();
    }

    private void ResumeTrace()
    {
        _tracePaused = false;
        _trace?.Break();
    }

    private async Task UndoTrace()
    {
        if (_trace == null) return;
        double d = _trace.Undo(5);
        _toast = d > 0 ? $"Took back the last {d.ToString("0.#", CultureInfo.InvariantCulture)}° traced." : "Nothing to take back.";
        await SendTrace(force: true);
    }

    private void FinishTrace()
    {
        if (_trace == null) return;
        PauseTrace();
        var runs = _trace.Runs();
        if (runs.Count == 0) { _toast = "Nothing traced yet: keep the crosshair on the skyline and pan along it."; return; }
        try
        {
            double azSigma = runs.SelectMany(r => r.Points).Max(p => p.AzSigmaDeg);
            string label = SkylineTrace.Label(azSigma, SkylineTrace.AltSigmaDeg, _traceHeading, DateTime.UtcNow);
            _traceReview = SkylineTrace.Merge(Astronomy.Horizon, SkylineTrace.Layers(runs, label));
        }
        catch (ArgumentException ex) { _toast = "Could not make a profile from the trace: " + ex.Message; }
    }

    private async Task SaveTrace()
    {
        if (_traceReview is not { } m) return;
        if (Places.PhoneReadingRefusal("Not saved") is { } no) { _toast = no; return; }
        string? aside = Places.SetHorizon(m.Profile);
        string place = Astronomy.Location.Name is { Length: > 0 } n ? n : "this place";
        _toast = $"Saved the traced skyline for {place}: {TraceRangesText(m.Traced)}." +
                 (m.PrunedSweeps > 0 ? $" It replaces {(m.PrunedSweeps == 1 ? "an earlier sweep" : $"{m.PrunedSweeps} earlier sweeps")} there." : "") +
                 " Settings › Horizon sources lists and removes sources." + (aside != null ? " " + aside : "");
        AppLog.Info($"Horizon: phone sweep saved, {m.Traced.Count} span(s), {TracedDeg:0.#}°, {m.Profile.Layers.Count} source(s) now");
        await EndTrace();
    }

    private async Task CancelTrace()
    {
        if (_trace != null && _trace.Count > 10 && !_traceConfirmCancel) { _traceConfirmCancel = true; return; }
        await EndTrace();
    }

    private async Task EndTrace()
    {
        _trace = null;
        _traceReview = null;
        _tracePaused = _traceConfirmCancel = false;
        try { await JS.InvokeVoidAsync("AstroTool.sky.setTrace", (object?)null); }
        catch (Exception ex) when (ex is JSDisconnectedException or ObjectDisposedException or TaskCanceledException) { }
    }

    private static string TraceRangesText(IReadOnlyList<HorizonLayer> traced) =>
        traced.Count == 1 && traced[0].AllRound ? "all round"
            : string.Join(", ", traced.Select(l => HorizonSources.RangeText(l.FromAz!.Value, l.ToAz!.Value)));

    private string TraceReviewText(TraceMerge m)
    {
        var sb = new StringBuilder();
        int pts = m.Traced.Sum(l => l.Points.Count);
        sb.Append($"Traced {TracedDeg.ToString("0.#", CultureInfo.InvariantCulture)}° of skyline ({pts} points) at {TraceRangesText(m.Traced)}");
        if (m.Traced.Count > 1) sb.Append($": {m.Traced.Count} stretches, not joined across the gaps over {SkylineTrace.MaxGapDeg.ToString("0", CultureInfo.InvariantCulture)}°");
        sb.Append(". ");
        var err = m.Traced.Select(l => l.ErrRange()).Where(r => r != null).Select(r => r!.Value).ToList();
        double azSigma = _trace?.Points().DefaultIfEmpty().Max(p => p.AzSigmaDeg) ?? 0;
        sb.Append($"Azimuth ±{azSigma.ToString("0.0", CultureInfo.InvariantCulture)}° (heading trust); altitude ±{err.Min(e => e.Min).ToString("0.0#", CultureInfo.InvariantCulture)}°–{err.Max(e => e.Max).ToString("0.0#", CultureInfo.InvariantCulture)}° (tilt, and the heading ± where the skyline slopes). ");
        if (m.LevelBaseAdded) sb.Append("This place had no skyline: outside the traced azimuths the horizon stays level.");
        else
        {
            sb.Append($"Inside {(m.Traced.Count == 1 ? "it" : "them")} it replaces {string.Join("; ", m.Replaced)}");
            if (m.MaxChangeDeg is { } c) sb.Append($" (altitude changes by up to {c.ToString("0.0#", CultureInfo.InvariantCulture)}°)");
            sb.Append(". Outside, the profile is kept as it is.");
            if (m.PrunedSweeps > 0) sb.Append($" {(m.PrunedSweeps == 1 ? "An earlier sweep" : $"{m.PrunedSweeps} earlier sweeps")} wholly inside the new trace will be dropped.");
        }
        return sb.ToString();
    }

    /// <summary>The review graph: altitude against azimuth over the traced arc; the profile as it is now in grey, the
    /// trace in blue. SVG, 320 × 100.</summary>
    private Microsoft.AspNetCore.Components.MarkupString TraceGraph(TraceMerge m)
    {
        const double W = 320, H = 100, pad = 4;
        var all = m.Traced.SelectMany(l => l.Points).Select(p => p.Az).OrderBy(a => a).ToList();
        double from = 0, len = 360;
        if (!m.Traced.Any(l => l.AllRound) && all.Count >= 2 && HorizonLayer.SpanOf(all) is { From: { } f, To: { } t })
        {
            from = f; len = ((t - f) % 360 + 360) % 360;
            from -= Math.Min(5, len * 0.1); len += 2 * Math.Min(5, len * 0.1);
        }
        if (len <= 0) len = 1;
        var old = Astronomy.Horizon;
        var oldPts = new List<(double X, double Alt)>();
        for (double x = 0; x <= len; x += Math.Max(0.25, len / 200)) oldPts.Add((x, old?.AltitudeAt(from + x) ?? 0));
        var runs = m.Traced.Select(l => l.Points.Select(p => (X: ((p.Az - from) % 360 + 360) % 360, p.Alt)).OrderBy(p => p.X).ToList()).ToList();
        var alts = runs.SelectMany(r => r.Select(p => p.Alt)).Concat(oldPts.Select(p => p.Alt)).ToList();
        double lo = alts.Min(), hi = alts.Max();
        if (hi - lo < 1) { double mid = (hi + lo) / 2; lo = mid - 0.5; hi = mid + 0.5; }
        string Pt(double x, double alt) => string.Create(CultureInfo.InvariantCulture, $"{pad + x / len * (W - 2 * pad):0.#},{H - pad - (alt - lo) / (hi - lo) * (H - 2 * pad):0.#}");
        var sb = new StringBuilder();
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"<svg viewBox=\"0 0 {W} {H}\" width=\"100%\" style=\"max-height:110px;display:block\" role=\"img\" aria-label=\"Traced skyline against the profile now\">"));
        sb.Append("<polyline fill=\"none\" stroke=\"#8a94a6\" stroke-width=\"1.2\" stroke-dasharray=\"3 2\" points=\"")
          .Append(string.Join(" ", oldPts.Select(p => Pt(p.X, p.Alt)))).Append("\"/>");
        foreach (var r in runs)
            sb.Append("<polyline fill=\"none\" stroke=\"#56B4E9\" stroke-width=\"2\" points=\"").Append(string.Join(" ", r.Select(p => Pt(p.X, p.Alt)))).Append("\"/>");
        string Az(double a) => (((a % 360) + 360) % 360).ToString("0", CultureInfo.InvariantCulture) + "°";
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"<text x=\"{pad}\" y=\"{H - 1}\" font-size=\"9\" fill=\"#c8d4e8\">{Az(from)}</text>"));
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"<text x=\"{W - pad}\" y=\"{H - 1}\" font-size=\"9\" fill=\"#c8d4e8\" text-anchor=\"end\">{Az(from + len)}</text>"));
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"<text x=\"{pad}\" y=\"10\" font-size=\"9\" fill=\"#c8d4e8\">{hi:0.0}°</text>"));
        sb.Append(string.Create(CultureInfo.InvariantCulture, $"<text x=\"{pad}\" y=\"{H - 12}\" font-size=\"9\" fill=\"#c8d4e8\">{lo:0.0}°</text>"));
        sb.Append("</svg>");
        return new Microsoft.AspNetCore.Components.MarkupString(sb.ToString());
    }
}
