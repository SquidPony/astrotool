namespace AstroTool.Core.Sky;

/// <summary>
/// Astronomy Engine's user-defined star slots (Body.Star1…) are process-wide state. Every DefineStar plus the searches
/// that use it must hold this lock.
/// </summary>
internal static class StarSlot
{
    public static readonly object Gate = new();
}
