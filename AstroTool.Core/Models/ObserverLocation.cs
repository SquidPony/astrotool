using System.Text.Json.Serialization;

namespace AstroTool.Core.Models;

public class ObserverLocation
{
    public double Latitude { get; set; }    // degrees, positive = North
    public double Longitude { get; set; }   // degrees, positive = East
    public double AltitudeMeters { get; set; }
    public string? Name { get; set; }
    public string? TimeZoneId { get; set; }

    /// <summary>Stated horizontal accuracy (m) of the GPS fix this place came from; null when it was typed, picked from
    /// a list, or fixed before the app kept it. Left out of the saved JSON when null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? HorizontalAccuracyM { get; set; }

    public static ObserverLocation Default => new()
    {
        Latitude = 40.7128,   // New York City
        Longitude = -74.0060,
        AltitudeMeters = 10,
        Name = "New York, NY",
        TimeZoneId = "America/New_York",
    };

    public override string ToString() =>
        $"{Name ?? "Unknown"} ({Latitude:F4}°, {Longitude:F4}°)";
}
