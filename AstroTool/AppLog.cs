namespace AstroTool;

/// <summary>
/// Tiny file logger: %TEMP%\AstroTool.log. Used for startup tracing and for errors that UI code
/// would otherwise swallow (timer-driven canvas renders have no caller to surface exceptions to).
/// </summary>
public static class AppLog
{
	private static readonly string LogPath = Path.Combine(Path.GetTempPath(), "AstroTool.log");
	private static readonly object Gate = new();
	private static readonly Dictionary<string, DateTime> LastErrorByKey = new();

	public static string FilePath => LogPath;

	public static void Info(string message) => Append($"INFO  {message}");

	/// <summary>
	/// Log an exception. Repeats of the same source+type are throttled to one per 30 s so a failing
	/// 10 Hz render loop can't flood the file.
	/// </summary>
	public static void Error(string source, Exception ex)
	{
		var key = $"{source}|{ex.GetType().FullName}";
		lock (Gate)
		{
			if (LastErrorByKey.TryGetValue(key, out var last) && DateTime.UtcNow - last < TimeSpan.FromSeconds(30))
				return;
			LastErrorByKey[key] = DateTime.UtcNow;
		}
		Append($"ERROR {source}: {ex}");
	}

	private static void Append(string line)
	{
		try
		{
			lock (Gate)
				File.AppendAllText(LogPath, $"{DateTime.UtcNow:O} {line}{Environment.NewLine}");
		}
		catch
		{
			// Logging must never take the app down.
		}
	}
}
