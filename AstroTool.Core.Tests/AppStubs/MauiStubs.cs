// Stand-ins for the two app services AstroTool/Services/SkySettings.cs uses, so the test project can compile the real
// file (linked in AstroTool.Core.Tests.csproj) and check how saved options load.

namespace AstroTool
{
    internal static class AppLog
    {
        public static readonly List<string> Errors = new();
        public static void Error(string where, Exception ex) { lock (Errors) Errors.Add(where + ": " + ex.Message); }
        public static readonly List<string> Infos = new();
        public static void Info(string message) { lock (Infos) Infos.Add(message); }
    }
}

namespace AstroTool.Services
{
    /// <summary>MAUI <c>FileSystem</c>: the app's data folder, here a folder under the temp directory.</summary>
    internal static class FileSystem
    {
        public static string AppDataDirectory { get; set; } = Path.Combine(Path.GetTempPath(), "astrotool-tests-appdata");
    }

    /// <summary>In-memory MAUI <c>Preferences.Default</c>: Get/Set by key.</summary>
    internal sealed class Preferences
    {
        public static Preferences Default { get; } = new();
        private readonly Dictionary<string, object?> _values = new();

        public T Get<T>(string key, T defaultValue)
        {
            lock (_values) return _values.TryGetValue(key, out var v) && v is T t ? t : defaultValue;
        }

        public void Set<T>(string key, T value) { lock (_values) _values[key] = value; }
        public void Clear() { lock (_values) _values.Clear(); }
    }
}
