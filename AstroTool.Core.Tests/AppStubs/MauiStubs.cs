// Stand-ins for the two app services AstroTool/Services/SkySettings.cs uses, so the test project can compile the real
// file (linked in AstroTool.Core.Tests.csproj) and check how saved options load.

namespace AstroTool
{
    internal static class AppLog
    {
        public static readonly List<string> Errors = new();
        public static void Error(string where, Exception ex) { lock (Errors) Errors.Add(where + ": " + ex.Message); }
    }
}

namespace AstroTool.Services
{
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
