using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

/// <summary>Heliacal (first morning) rising and (last evening) setting of a star in one year at a site.</summary>
public sealed record HeliacalResult(string StarId, string StarName, double ArcusVisionisDeg,
    SkyTime? Rising, SkyTime? Setting, string Method);

/// <summary>
/// Heliacal events by the classical arcus visionis criterion (as used by Schoch, Neugebauer and in ArchaeoLines-style
/// tools): a star is seen rising (or setting) when, at the moment it stands at the visibility altitude, the Sun is at
/// least the arcus visionis below the horizon. Default arcus visionis grows with magnitude (about 11° for magnitude
/// −1 to 15° at magnitude 3). This is a geometric model: haze, extinction and observer acuity can shift the date by
/// several days, which is why the arcus visionis is adjustable.
/// </summary>
public static class Heliacal
{
    /// <summary>Default arcus visionis (degrees) by visual magnitude.</summary>
    public static double DefaultArcusVisionis(double mag) => Math.Clamp(11.5 + 1.1 * mag, 9.5, 17.0);

    /// <summary>
    /// Search the year starting at <paramref name="yearStart"/> for the star's heliacal rising and setting.
    /// <paramref name="visibilityAltitude"/> is the star's true altitude when first/last glimpsed (default 1°).
    /// </summary>
    public static HeliacalResult Find(CatalogStar star, SkyTime yearStart, GeoLocation where,
        double? arcusVisionis = null, double visibilityAltitude = 1.0)
    {
        double av = arcusVisionis ?? DefaultArcusVisionis(star.VMag);
        var obs = where.ToObserver();
        var (ra, dec) = star.PositionAt(yearStart.Astro.tt / 365.25);
        SkyTime? rising = null, setting = null;
        lock (StarSlot.Gate)
        {
            AE.DefineStar(Body.Star1, ra / 15, dec, star.ParallaxMas > 0 ? 3261.56 / star.ParallaxMas : 1000);
            // Daily: when the star reaches the visibility altitude in the morning (rising) / evening (setting),
            // how deep is the Sun? Rising = first morning after a run of invisible mornings; setting = last evening.
            bool? prevMorning = null;
            bool? prevEvening = null;
            for (int day = 0; day < 366 + 60; day++)
            {
                var t0 = yearStart.AddDays(day - 30).Astro;
                AstroTime? up = null, down = null;
                try
                {
                    up = AE.SearchAltitude(Body.Star1, obs, Direction.Rise, t0, 1, visibilityAltitude);
                    down = AE.SearchAltitude(Body.Star1, obs, Direction.Set, t0, 1, visibilityAltitude);
                }
                catch (InternalError) { continue; } // rare search failure near grazing geometry: skip the day
                if (up != null)
                {
                    bool visible = SunAltitude(up, obs) <= -av;
                    var when = SkyTime.FromAstro(up);
                    if (prevMorning == false && visible && rising == null && when >= yearStart) rising = when;
                    prevMorning = visible;
                }
                if (down != null)
                {
                    bool visible = SunAltitude(down, obs) <= -av;
                    var when = SkyTime.FromAstro(down);
                    if (prevEvening == true && !visible && setting == null && when >= yearStart) setting = when.AddDays(-1);
                    prevEvening = visible;
                }
            }
        }
        return new HeliacalResult(star.Id, star.DisplayName, av, rising, setting,
            $"Arcus visionis {av:F1}°, star at {visibilityAltitude:F1}° true altitude");
    }

    private static double SunAltitude(AstroTime t, Observer obs)
    {
        var eq = AE.Equator(Body.Sun, t, obs, EquatorEpoch.OfDate, Aberration.Corrected);
        return AE.Horizon(t, obs, eq.ra, eq.dec, Refraction.None).altitude;
    }
}
