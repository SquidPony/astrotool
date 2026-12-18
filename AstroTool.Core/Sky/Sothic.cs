namespace AstroTool.Core.Sky;

/// <summary>Sirius's heliacal rising in one year at a site, set against the Egyptian civil calendar.</summary>
/// <param name="Year">Astronomical year searched (from 1 January, Julian).</param>
/// <param name="Rising">The morning of the rising (the star at true altitude 0°), or null if none that year.</param>
/// <param name="RisingDate">Its Julian date by the site's local mean time.</param>
/// <param name="CivilDate">Its Egyptian civil date.</param>
/// <param name="DaysAfterThoth">Days from 1 Thoth to the rising (0 = the rising on New Year's Day; 0–364).</param>
/// <param name="Coincidence">The quadrennium nearest <paramref name="Year"/> in which 1 Thoth fell on the rising day,
/// refined by computing the rising again at that epoch; astronomical years.</param>
/// <param name="CoincidenceRisingDate">The rising's Julian date at that epoch.</param>
/// <param name="ArcusVisionisDeg">The arcus visionis used.</param>
public sealed record SothicResult(int Year, SkyTime? Rising, CalendarDate? RisingDate, EgyptianCivilDate? CivilDate,
    int? DaysAfterThoth, (int FirstYear, int LastYear)? Coincidence, CalendarDate? CoincidenceRisingDate, double ArcusVisionisDeg);

/// <summary>
/// The Sothic relation: where 1 Thoth of the wandering civil year (<see cref="EgyptianCivilCalendar"/>) falls against
/// the heliacal rising of Sirius (<see cref="Heliacal"/>, classical arcus visionis, star at true altitude 0°). Censorinus
/// (De die natali 21.10) puts a rising on 1 Thoth in 139 CE; at Alexandria with an arcus visionis of 9° the app computes
/// 20 July 139, which is 1 Thoth (Nabonassar 887) exactly.
/// </summary>
public static class Sothic
{
    public const string SiriusId = "hip:32349";

    /// <summary>Compute for the Julian year <paramref name="year"/> at <paramref name="where"/>. CPU-bound (a few
    /// heliacal searches, about a second); run off the UI thread.</summary>
    public static SothicResult Find(int year, GeoLocation where, double? arcusVisionis = null)
    {
        var sirius = SkyCatalog.Star(SiriusId) ?? throw new InvalidOperationException("Sirius is missing from the catalogue.");
        double av = arcusVisionis ?? Heliacal.DefaultArcusVisionis(sirius.VMag);
        var rising = RisingDate(sirius, year, where, av, out var risingTime);
        if (rising is not { } r)
            return new SothicResult(year, null, null, null, null, null, null, av);
        long jdn = DayCount.Jdn(r);
        var civil = EgyptianCivilCalendar.FromJdn(jdn);

        // 1 Thoth reaches the rising's Julian date in some quadrennium; the rising itself drifts slowly in Julian date,
        // so compute it again at that epoch and repeat until the quadrennium stops moving.
        (int, int)? q = EgyptianCivilCalendar.ThothOnJulianDate(r.Month, r.Day, year);
        CalendarDate? atQ = r;
        for (int i = 0; i < 4 && q is { } span; i++)
        {
            int mid = (span.Item1 + span.Item2) / 2;
            if (mid < DateReliability.FirstYear || mid > DateReliability.LastYear) { q = null; atQ = null; break; }
            var again = RisingDate(sirius, mid, where, av, out _);
            if (again is not { } a) { atQ = null; break; }
            atQ = a;
            var next = EgyptianCivilCalendar.ThothOnJulianDate(a.Month, a.Day, mid);
            if (next == q) break;
            q = next;
        }
        return new SothicResult(year, risingTime, r, civil, civil.DayOfYear - 1, q, atQ, av);
    }

    private static CalendarDate? RisingDate(CatalogStar sirius, int year, GeoLocation where, double av, out SkyTime? time)
    {
        var start = SkyTime.FromCalendar(new CalendarDate(year, 1, 1, 0, 0, 0, CalendarKind.Julian));
        time = Heliacal.Find(sirius, start, where, av).Rising;
        if (time is not { } t) return null;
        return AstroCalendar.FromUtDays(t.Ut + where.LongitudeDeg / 360.0, CalendarKind.Julian);
    }
}
