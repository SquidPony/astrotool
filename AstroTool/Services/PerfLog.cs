using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AstroTool.Services;

/// <summary>
/// Settings › Record performance: timing for testing on a phone. Lines go to the Android system log under the tag
/// <c>AstroToolPerf</c> (read from a PC with <c>adb logcat -s AstroToolPerf</c>; works on release builds), or to
/// <see cref="AppLog"/> on Windows. Start-up marks are kept even when recording is off (a few numbers) and written
/// with the first summary once it is on, so turning it on and restarting the app measures a start-up.
/// </summary>
public static class PerfLog
{
    public const string Tag = "AstroToolPerf";
#if MEASURE_BUILD
    public const bool MeasureBuild = true;
#else
    public const bool MeasureBuild = false;
#endif
    private static readonly object Gate = new();
    private static readonly List<string> StartMarks = new();
    private static readonly Dictionary<string, List<double>> Samples = new();
    private static int _gc0 = GC.CollectionCount(0), _gc1 = GC.CollectionCount(1), _gc2 = GC.CollectionCount(2);
    private static bool _startWritten;

    /// <summary>Milliseconds since the OS started this process (Android), or since this class was first used.</summary>
    public static double UptimeMs
    {
        get
        {
#if ANDROID
            return Android.OS.SystemClock.ElapsedRealtime() - Android.OS.Process.StartElapsedRealtime;
#else
            return (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
#endif
        }
    }

    /// <summary>A start-up step: when it ended (ms since the process started) and, if given, how long it took.</summary>
    public static void Mark(string step, double? tookMs = null)
    {
        lock (Gate) StartMarks.Add(tookMs is { } t ? $"{step}={t:0}ms@{UptimeMs:0}" : $"{step}@{UptimeMs:0}");
    }

    /// <summary>A repeated cost (frame build, push to the view) for the next summary.</summary>
    public static void Sample(string key, double ms)
    {
        lock (Gate)
        {
            if (!Samples.TryGetValue(key, out var list)) Samples[key] = list = new List<double>();
            if (list.Count < 5000) list.Add(ms);
        }
    }

    public static double Ms(long startTicks) => (Stopwatch.GetTimestamp() - startTicks) * 1000.0 / Stopwatch.Frequency;

    /// <summary>Write one summary: the web view's numbers (JSON from sky.js) and this side's.</summary>
    /// <summary>The app is going to the background: flush the current summary now (it may be closed next).</summary>
    public static event Action? Stopping;
    public static void RaiseStopping() { try { Stopping?.Invoke(); } catch (Exception ex) { AppLog.Error("PerfLog.Stopping", ex); } }

    public static bool NeedsDevice { get { lock (Gate) return !_startWritten; } }

    public static void WriteSummary(string viewJson, string? device)
    {
        string head = "";
        lock (Gate)
        {
            if (!_startWritten)
            {
                _startWritten = true;
                head = $"device {DeviceText()} view={device}\n";
                if (StartMarks.Count > 0) head += $"start {string.Join(" ", StartMarks)}\n";
            }
        }
        var parts = new List<string>();
        lock (Gate)
        {
            foreach (var (key, list) in Samples)
            {
                if (list.Count == 0) continue;
                list.Sort();
                double Q(double f) => list[Math.Min(list.Count - 1, (int)(f * list.Count))];
                parts.Add($"{key} n={list.Count} p50={Q(0.5):0.0} p95={Q(0.95):0.0} max={list[^1]:0.0}");
                list.Clear();
            }
        }
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
        string gc = $"gc +{g0 - _gc0}/+{g1 - _gc1}/+{g2 - _gc2} heap={GC.GetTotalMemory(false) / 1048576.0:0.0}MB";
        _gc0 = g0; _gc1 = g1; _gc2 = g2;
        Write(head + $"view {viewJson}\nnet {string.Join(" | ", parts)} | {gc}");
    }

    private static string DeviceText()
    {
        string s = $"{RuntimeInformation.ProcessArchitecture} cores={Environment.ProcessorCount}";
#if ANDROID
        s = $"{Android.OS.Build.Manufacturer} {Android.OS.Build.Model} Android {Android.OS.Build.VERSION.Release} (API {(int)Android.OS.Build.VERSION.SdkInt}) {s}";
        try
        {
            if (Android.App.Application.Context.GetSystemService(Android.Content.Context.ActivityService) is Android.App.ActivityManager am)
            {
                var mi = new Android.App.ActivityManager.MemoryInfo();
                am.GetMemoryInfo(mi);
                s += $" ram={mi.TotalMem / 1073741824.0:0.0}GB lowRam={am.IsLowRamDevice} heapClass={am.MemoryClass}MB";
            }
        }
        catch (Exception ex) { s += $" (memory info failed: {ex.GetType().Name})"; }
#endif
        s += $" app={AppInfo.Current.VersionString}{(MeasureBuild ? " measuring-build" : "")}";
        return s;
    }

    private static void Write(string text)
    {
        foreach (var line in text.Split('\n'))
        {
#if ANDROID
            Android.Util.Log.Info(Tag, line);
#else
            AppLog.Info("PERF " + line);
#endif
        }
#if ANDROID
        AppendToFile(text);
#endif
    }

#if ANDROID
    // The system log is small on many phones (64 KB here: minutes of history), so the summaries are also appended to
    // the app's own external files folder, which adb can read without root on a release build:
    //   adb shell cat /sdcard/Android/data/com.squidpony.astrotool/files/perf.log
    // Append-only: the file is never deleted, moved or truncated here. Writing stops at MaxFileBytes (days of use).
    private const long MaxFileBytes = 5 * 1024 * 1024;
    private static string? _file;
    private static bool _launchHeader;

    private static void AppendToFile(string text)
    {
        try
        {
            lock (Gate)
            {
                _file ??= Android.App.Application.Context.GetExternalFilesDir(null)?.AbsolutePath is { } dir
                    ? Path.Combine(dir, "perf.log") : "";
                if (_file.Length == 0) return;
                var info = new FileInfo(_file);
                if (info.Exists && info.Length > MaxFileBytes) return;
                string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string head = _launchHeader ? "" : $"==== launch {stamp}{Environment.NewLine}";
                _launchHeader = true;
                File.AppendAllText(_file, head + string.Join(Environment.NewLine, text.Split('\n').Select(l => $"{stamp} {l}")) + Environment.NewLine);
            }
        }
        catch (Exception ex) { AppLog.Error("PerfLog.AppendToFile", ex); }
    }
#endif
}
