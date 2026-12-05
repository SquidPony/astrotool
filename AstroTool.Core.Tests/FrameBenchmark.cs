using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;
using AstroTool.Core.Services;
using AstroTool.Core.Sky;

namespace AstroTool.Core.Tests;

/// <summary>
/// Frame cost at the present and in deep time. A no-op unless ASTROTOOL_BENCH=1:
/// <c>ASTROTOOL_BENCH=1 dotnet test --filter FrameBenchmark --logger "console;verbosity=detailed"</c>.
/// </summary>
public class FrameBenchmark
{
    private readonly ITestOutputHelper _out;
    public FrameBenchmark(ITestOutputHelper o) => _out = o;

    private static readonly GeoLocation Stonehenge = new(51.1789, -1.8262, 100);

    private double Ms(string label, int n, Action a)
    {
        var cold = Stopwatch.StartNew();
        a(); // warm up (first-use caches)
        double coldMs = cold.Elapsed.TotalMilliseconds;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < n; i++) a();
        double ms = sw.Elapsed.TotalMilliseconds / n;
        _out.WriteLine($"  {label,-22} {ms,9:F2} ms   (first call {coldMs:F0} ms)");
        return ms;
    }

    [Fact]
    public void Measure()
    {
        if (Environment.GetEnvironmentVariable("ASTROTOOL_BENCH") != "1") return;
        foreach (var (name, when) in new[]
        {
            // Deep time first, so its first-call column shows the cold cost (Pluto's crawl, ΔT, corrections).
            ("2500 BCE", SkyTime.FromCalendar(new CalendarDate(-2499, 6, 21, 22))),
            ("2026", SkyTime.FromCalendar(new CalendarDate(2026, 12, 3, 22))),
        })
        {
            _out.WriteLine(name);
            var clock = new ObserverClock(null, Stonehenge.LongitudeDeg);
            int k = 0;
            Ms("HorizonMatrix", 50, () => SkyScene.HorizonMatrix(when.AddSeconds(k++), Stonehenge));
            Ms("Bodies", 5, () => SkyScene.Bodies(when.AddSeconds(k++), Stonehenge));
            Ms("DailyPaths", 3, () => SkyScene.DailyPaths(when.AddSeconds(k++), Stonehenge, clock));
            Ms("Track(mars)", 3, () => SkyScene.Track("mars", when.AddSeconds(k++), Stonehenge, clock));
            Ms("Track(moon)", 3, () => SkyScene.Track("moon", when.AddSeconds(k++), Stonehenge, clock));
            Ms("Archaeo.Lines", 3, () => Archaeo.Lines(when.AddSeconds(k++), Stonehenge, null));
            var svc = new AstronomyService();
            svc.SetSimulatedTime(when);
            svc.SetRate(0);
            Ms("BuildFrame (cached)", 5, () => svc.BuildFrame("mars", 1, true));
            Ms("BuildFrame (fresh)", 3, () => { svc.SetSimulatedTime(when.AddDays(k++)); svc.BuildFrame("mars", 1, true); });
            Ms("System Bodies", 3, () => SystemScene.Bodies(when.AddDays(k++)));
            Ms("System Orbits", 2, () => SystemScene.Orbits(when.AddDays(k++)));
            Ms("System MoonOrbits", 3, () => SystemScene.MoonOrbits(when.AddDays(k++)));
            svc.SetSimulatedTime(when);
            Ms("BuildCatalog", 2, () => svc.BuildCatalog());
            foreach (var id in new[] { "sun", "moon", "mars", "jupiter", "pluto", "io", "hip:32349" })
                Ms($"Describe({id})", 2, () => svc.Describe(id));
        }
    }
}
