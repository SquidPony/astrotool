namespace AstroTool.Core.Models;

/// <summary>
/// Preset observing places: a few cities and well-known archaeoastronomical sites. Coordinates are approximate
/// site centres (good to roughly 100 m); use GPS or exact coordinates for survey work.
/// </summary>
public static class Places
{
    public static readonly IReadOnlyList<ObserverLocation> Presets = new[]
    {
        P("New York, USA", 40.7128, -74.0060, 10, "America/New_York"),
        P("London, UK", 51.5072, -0.1276, 11, "Europe/London"),
        P("Los Angeles, USA", 34.0522, -118.2437, 90, "America/Los_Angeles"),
        P("Seattle, USA", 47.6062, -122.3321, 50, "America/Los_Angeles"),
        P("Sydney, Australia", -33.8688, 151.2093, 20, "Australia/Sydney"),
        P("Tokyo, Japan", 35.6762, 139.6503, 40, "Asia/Tokyo"),
        P("Stonehenge, England", 51.1789, -1.8262, 100, "Europe/London"),
        P("Newgrange, Ireland", 53.6947, -6.4755, 60, "Europe/Dublin"),
        P("Callanish I, Scotland", 58.1976, -6.7454, 40, "Europe/London"),
        P("Goseck circle, Germany", 51.1983, 11.8650, 160, "Europe/Berlin"),
        P("Giza pyramids, Egypt", 29.9792, 31.1342, 60, "Africa/Cairo"),
        P("Karnak, Egypt", 25.7188, 32.6573, 75, "Africa/Cairo"),
        P("Nabta Playa, Egypt", 22.5083, 30.7253, 200, "Africa/Cairo"),
        P("Chaco Canyon (Pueblo Bonito), USA", 36.0606, -107.9617, 1880, "America/Denver"),
        P("Bighorn Medicine Wheel, USA", 44.8261, -107.9214, 2940, "America/Denver"),
        P("Cahokia (Monks Mound), USA", 38.6603, -90.0622, 130, "America/Chicago"),
        P("Chichén Itzá, Mexico", 20.6843, -88.5678, 30, "America/Merida"),
        P("Machu Picchu, Peru", -13.1631, -72.5450, 2430, "America/Lima"),
        P("Angkor Wat, Cambodia", 13.4125, 103.8670, 20, "Asia/Phnom_Penh"),
    };

    private static ObserverLocation P(string name, double lat, double lon, double h, string tz) =>
        new() { Name = name, Latitude = lat, Longitude = lon, AltitudeMeters = h, TimeZoneId = tz };
}
