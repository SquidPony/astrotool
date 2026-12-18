using System.Globalization;
using Xunit;
using AstroTool.Core.Sky;
using HebrewCalendar = AstroTool.Core.Sky.HebrewCalendar;
using NetHebrewCalendar = System.Globalization.HebrewCalendar;

namespace AstroTool.Core.Tests;

/// <summary>
/// The calendar converters (Maya, Egyptian civil, Roman, Hebrew, Islamic) against published dates, and round trips over
/// wide ranges. Each expected value names where it comes from.
/// </summary>
public class CalendarConverterTests
{
    private static long Greg(int y, int m, int d) => DayCount.Jdn(y, m, d, CalendarKind.Gregorian);
    private static long Jul(int y, int m, int d) => DayCount.Jdn(y, m, d, CalendarKind.Julian);

    // ---------- Day counting ----------

    [Fact]
    public void Jdn_matches_Meeus()
    {
        // Meeus, Astronomical Algorithms ch. 7: JD 2451545.0 = 2000 Jan 1.5 (Gregorian); JD 0 = −4712 Jan 1.5 (Julian).
        Assert.Equal(2451545, Greg(2000, 1, 1));
        Assert.Equal(0, Jul(-4712, 1, 1));
        Assert.Equal(6, DayCount.Weekday(Greg(2000, 1, 1)));   // a Saturday
        var d = DayCount.Date(-1, CalendarKind.Julian);
        Assert.Equal((-4713, 12, 31), (d.Year, d.Month, d.Day));
    }

    [Theory]
    [InlineData(7, 2, 3)]
    [InlineData(-7, 2, -4)]
    [InlineData(-8, 2, -4)]
    [InlineData(6, 3, 2)]
    [InlineData(-6, 3, -2)]
    public void FloorDiv_rounds_down(long a, long b, long q) => Assert.Equal(q, DayCount.FloorDiv(a, b));

    // ---------- Maya ----------

    [Fact]
    public void Maya_base_date_is_11_Aug_3114_BCE_Gregorian_for_GMT()
    {
        // Thompson 1950 (GMT 584283): 13.0.0.0.0 4 Ajaw 8 Kumk'u = 11 Aug 3114 BCE (proleptic Gregorian, year −3113)
        // = 6 Sep 3114 BCE (Julian); the base day is ruled by G9.
        long jdn = Greg(-3113, 8, 11);
        Assert.Equal(MayaCalendar.Gmt, jdn);
        Assert.Equal(jdn, Jul(-3113, 9, 6));
        var m = MayaCalendar.FromJdn(jdn);
        Assert.Equal("13.0.0.0.0", m.LongCount);
        Assert.Equal("4 Ajaw", m.Tzolkin);
        Assert.Equal("8 Kumk'u", m.Haab);
        Assert.Equal("G9", m.LordText);
    }

    [Fact]
    public void Maya_13_baktun_ending_is_21_Dec_2012_for_GMT_and_23_Dec_for_584285()
    {
        // The end of the 13th bak'tun, 13.0.0.0.0 4 Ajaw 3 K'ank'in, was 21 Dec 2012 under GMT (584283), and two days
        // later under the "GMT+2" correlation 584285 (widely published for the 2012 date).
        var m = MayaCalendar.FromJdn(Greg(2012, 12, 21));
        Assert.Equal(13 * MayaCalendar.BaktunDays, m.Days);
        Assert.Equal("13.0.0.0.0", m.LongCount);
        Assert.Equal("4 Ajaw", m.Tzolkin);
        Assert.Equal("3 K'ank'in", m.Haab);
        Assert.Equal("G9", m.LordText);
        Assert.Equal(Greg(2012, 12, 23), MayaCalendar.ToJdn(13, 0, 0, 0, 0, 584285));
    }

    [Theory]
    // Calendar Rounds of well-known Long Counts (independent of the correlation):
    // 9.0.0.0.0 8 Ajaw 13 Keh (Thompson 1950); 9.12.11.5.18 6 Etz'nab 11 Yax, death of K'inich Janaab' Pakal
    // (Palenque, Temple of the Inscriptions; Mesoweb).
    [InlineData(9, 0, 0, 0, 0, "9.0.0.0.0", "8 Ajaw", "13 Keh")]
    [InlineData(9, 12, 11, 5, 18, "9.12.11.5.18", "6 Etz'nab", "11 Yax")]
    public void Maya_calendar_rounds_of_known_long_counts(int b, int k, int t, int w, int d, string lc, string tz, string haab)
    {
        var m = MayaCalendar.FromJdn(MayaCalendar.ToJdn(b, k, t, w, d));
        Assert.Equal(lc, m.LongCount);
        Assert.Equal(tz, m.Tzolkin);
        Assert.Equal(haab, m.Haab);
    }

    [Fact]
    public void Maya_9_0_0_0_0_is_8_Dec_435_Julian_for_GMT()
    {
        // Arithmetic check of the GMT constant: 1,296,000 days after 6 Sep 3114 BCE (Julian).
        var d = DayCount.Date(MayaCalendar.ToJdn(9, 0, 0, 0, 0), CalendarKind.Julian);
        Assert.Equal((435, 12, 8), (d.Year, d.Month, d.Day));
    }

    [Fact]
    public void Maya_previous_era_counts_up_to_the_base()
    {
        Assert.Equal("12.19.19.17.19", MayaCalendar.FromDays(-1).LongCount);
        Assert.True(MayaCalendar.FromDays(-1).PreviousEra);
        Assert.Equal(-1, MayaCalendar.Days(12, 19, 19, 17, 19, previousEra: true));
        Assert.Equal(0, MayaCalendar.Days(13, 0, 0, 0, 0, previousEra: true));
        Assert.Null(MayaCalendar.FromDays(-MayaCalendar.EraDays - 1).LongCount);
    }

    [Fact]
    public void Maya_round_trips_over_ten_thousand_years()
    {
        var rnd = new Random(17);
        for (int i = 0; i < 20000; i++)
        {
            long days = rnd.NextInt64(-MayaCalendar.EraDays, 4 * MayaCalendar.EraDays);
            var m = MayaCalendar.FromDays(days);
            Assert.Equal(days, MayaCalendar.Days(m.Baktun, m.Katun, m.Tun, m.Winal, m.Kin));
            string lc = m.LongCount!;
            var p = lc.Split('.').Select(s => int.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(days, MayaCalendar.Days(p[0], p[1], p[2], p[3], p[4], m.PreviousEra));
            // The Calendar Round finds the day again from anywhere within half a round.
            long near = days + rnd.Next(-MayaCalendar.CalendarRoundDays / 2 + 1, MayaCalendar.CalendarRoundDays / 2);
            Assert.Equal(days, MayaCalendar.CalendarRound(m.TzolkinNumber, m.TzolkinName, m.HaabDay, m.HaabMonth, near));
            Assert.InRange(m.Lord, 1, 9);
        }
    }

    [Fact]
    public void Maya_impossible_calendar_round_is_null()
    {
        // Ajaw days fall only on Haab' days 3, 8, 13, 18 (the base 4 Ajaw 8 Kumk'u, then every 20 days).
        Assert.Null(MayaCalendar.CalendarRound(4, 20, 9, 18, 0));
        Assert.Equal(0, MayaCalendar.CalendarRound(4, 20, 8, 18, 100));
    }

    // ---------- Egyptian civil ----------

    [Fact]
    public void Egyptian_Nabonassar_epoch_is_26_Feb_747_BCE()
    {
        // Ptolemy's era: 1 Thoth Nabonassar 1 = 26 Feb 747 BCE (Julian; astronomical year −746).
        Assert.Equal(EgyptianCivilCalendar.NabonassarEpochJdn, Jul(-746, 2, 26));
        Assert.Equal(new EgyptianCivilDate(1, 1, 1), EgyptianCivilCalendar.FromJdn(Jul(-746, 2, 26)));
        Assert.Equal(new EgyptianCivilDate(0, 13, 5), EgyptianCivilCalendar.FromJdn(Jul(-746, 2, 25)));
    }

    [Fact]
    public void Egyptian_new_year_in_139_and_238_CE_per_Censorinus()
    {
        // Censorinus, De die natali 21.10 (LacusCurtius text): 1 Thoth fell on a.d. XIII Kal. Aug. (20 July) in 139 CE
        // (consulship of Antoninus Pius II and Bruttius Praesens) and on a.d. VII Kal. Iul. (25 June) in 238 CE.
        Assert.Equal(new EgyptianCivilDate(887, 1, 1), EgyptianCivilCalendar.FromJdn(Jul(139, 7, 20)));
        Assert.Equal(new EgyptianCivilDate(986, 1, 1), EgyptianCivilCalendar.FromJdn(Jul(238, 6, 25)));
        Assert.Equal("a.d. XIII Kal. Aug.", RomanCalendar.FromJdn(Jul(139, 7, 20))!.Latin);
        Assert.Equal("a.d. VII Kal. Iul.", RomanCalendar.FromJdn(Jul(238, 6, 25))!.Latin);
    }

    [Fact]
    public void Egyptian_quadrennium_of_139_CE()
    {
        // 1 Thoth was 20 July in 136–139 CE (the quadrennium Censorinus' year closes), 1461 years after 1325–1322 BCE.
        Assert.Equal((136, 139), EgyptianCivilCalendar.ThothOnJulianDate(7, 20, 139));
        Assert.Equal((136, 139), EgyptianCivilCalendar.ThothOnJulianDate(7, 20, 400));
        Assert.Equal((-1324, -1321), EgyptianCivilCalendar.ThothOnJulianDate(7, 20, -1300));
    }

    [Fact]
    public void Egyptian_text_forms()
    {
        var d = EgyptianCivilCalendar.FromJdn(EgyptianCivilCalendar.ToJdn(887, 3, 14));
        Assert.Equal("III Akhet 14", d.Native);
        Assert.Equal("Hathyr 14", d.Greek);
        Assert.Equal("epagomenal day 3", new EgyptianCivilDate(5, 13, 3).Native);
        Assert.Equal("I Shemu 1", new EgyptianCivilDate(5, 9, 1).Native);
        Assert.Equal(74, d.DayOfYear);
    }

    [Fact]
    public void Egyptian_round_trips_and_wanders_a_day_in_four_years()
    {
        for (long jdn = -100_000; jdn < 3_000_000; jdn += 37)
            Assert.Equal(jdn, EgyptianCivilCalendar.ToJdn(EgyptianCivilCalendar.FromJdn(jdn)));
        // Every four Julian years (1461 days) the civil date of a fixed Julian date moves one day later.
        var a = EgyptianCivilCalendar.FromJdn(Jul(-1000, 7, 19));
        var b = EgyptianCivilCalendar.FromJdn(Jul(-996, 7, 19));
        Assert.Equal(1, b.DayOfYear - a.DayOfYear);
    }

    [Fact]
    public void Sothic_relation_at_Alexandria_in_139_CE()
    {
        // Censorinus (De die natali 21.10): Sirius rose on 1 Thoth in 139 CE. The app's classical arcus visionis model at
        // Alexandria with 9° gives 20 July 139 (HeliacalArcusVisionisTests), i.e. 1 Thoth Nabonassar 887; the
        // coincidence quadrennium is 136–139 CE.
        var r = Sothic.Find(139, new GeoLocation(31.20, 29.92, 10), 9);
        Assert.Equal((7, 20), (r.RisingDate!.Value.Month, r.RisingDate.Value.Day));
        Assert.Equal(new EgyptianCivilDate(887, 1, 1), r.CivilDate);
        Assert.Equal(0, r.DaysAfterThoth);
        Assert.Equal((136, 139), r.Coincidence);
    }

    [Fact]
    public void Sothic_relation_at_Memphis_in_2000_BCE_finds_the_earlier_coincidence()
    {
        // At Memphis Sirius rose on 17–19 July (Julian) through pharaonic history (HeliacalArcusVisionisTests). In
        // 2000 BCE 1 Thoth fell in early January (Julian), so the rising was months later in the civil year; the next
        // coincidence before or after must lie within half a Sothic period (about 730 years).
        var r = Sothic.Find(-1999, new GeoLocation(29.85, 31.25, 20), 10);
        Assert.NotNull(r.CivilDate);
        Assert.InRange(r.DaysAfterThoth!.Value, 150, 220);
        var (first, last) = r.Coincidence!.Value;
        Assert.Equal(3, last - first);
        Assert.InRange(Math.Abs((first + last) / 2 - -1999), 0, 731);
        Assert.Equal(7, r.CoincidenceRisingDate!.Value.Month);
    }

    // ---------- Roman ----------

    [Theory]
    // Day names by the rules (e.g. Bennett's and any Latin grammar): Ides of March, Nones of January on the 5th.
    [InlineData(-43, 3, 15, "Id. Mart.")]
    [InlineData(2026, 1, 5, "Non. Ian.")]
    [InlineData(2026, 1, 3, "a.d. III Non. Ian.")]
    [InlineData(2026, 1, 4, "prid. Non. Ian.")]
    [InlineData(2026, 3, 14, "prid. Id. Mart.")]
    [InlineData(2026, 1, 14, "a.d. XIX Kal. Feb.")]
    [InlineData(2026, 12, 25, "a.d. VIII Kal. Ian.")]
    [InlineData(2026, 2, 24, "a.d. VI Kal. Mart.")]
    [InlineData(2024, 2, 24, "a.d. bis VI Kal. Mart.")]
    [InlineData(2024, 2, 25, "a.d. VI Kal. Mart.")]
    [InlineData(2024, 2, 29, "prid. Kal. Mart.")]
    [InlineData(2024, 2, 23, "a.d. VII Kal. Mart.")]
    [InlineData(-50, 7, 7, "Non. Quinct.")]
    [InlineData(-20, 8, 13, "Id. Sext.")]
    [InlineData(10, 8, 1, "Kal. Aug.")]
    public void Roman_day_names(int y, int m, int d, string latin) =>
        Assert.Equal(latin, RomanCalendar.FromJdn(Jul(y, m, d))!.Latin);

    [Fact]
    public void Roman_AUC_follows_Varro()
    {
        // Varro: 1 AUC = 753 BCE; 1 CE = 754 AUC.
        Assert.Equal(1, RomanCalendar.Auc(-752));
        Assert.Equal(754, RomanCalendar.Auc(1));
        Assert.Null(RomanCalendar.Auc(-753));
    }

    [Fact]
    public void Bennett_reconstruction_matches_its_table()
    {
        // Bennett 2003 as tabulated in Wikipedia "Julian calendar" (read 2026-12-17): first Julian day 31 Dec 46 BCE,
        // leap years 44, 41 … 8 BCE, aligned with the proleptic Julian calendar from 25 Feb 1 BCE, quadrennial from 4 CE.
        var first = RomanCalendar.FromJdn(Jul(-45, 12, 31), RomanReckoning.Bennett)!;
        Assert.Equal((-44, 1, 1), (first.Year, first.Month, first.Day));
        Assert.Null(RomanCalendar.FromJdn(Jul(-45, 12, 30), RomanReckoning.Bennett));
        Assert.Equal(13, RomanCalendar.BennettLeapYears.Count);
        Assert.Equal(-43, RomanCalendar.BennettLeapYears[0]);
        Assert.Equal(-7, RomanCalendar.BennettLeapYears[^1]);
        // From 25 Feb 1 BCE (a.d. VI Kal. Mart., the day after the Julian bissextile) both reckonings name the days alike;
        // the day before (the Julian a.d. bis VI) they differ.
        long aligned = Jul(0, 2, 25);
        for (long j = aligned; j < aligned + 10; j++)
            Assert.Equal(RomanCalendar.FromJdn(j)!.Latin, RomanCalendar.FromJdn(j, RomanReckoning.Bennett)!.Latin);
        Assert.NotEqual(RomanCalendar.FromJdn(aligned - 1)!.Latin, RomanCalendar.FromJdn(aligned - 1, RomanReckoning.Bennett)!.Latin);
        // Before it, Roman labels run up to two days off the proleptic Julian ones; from it on they agree.
        int maxOff = 0;
        for (long j = RomanCalendar.BennettEpochJdn; j < RomanCalendar.BennettAlignedJdn + 4000; j++)
        {
            var r = RomanCalendar.FromJdn(j, RomanReckoning.Bennett)!;
            long asJulian = Jul(r.Year, r.Month, r.Day);
            maxOff = Math.Max(maxOff, (int)Math.Abs(asJulian - j));
            if (j >= RomanCalendar.BennettAlignedJdn) Assert.Equal(j, asJulian);
        }
        Assert.InRange(maxOff, 1, 3);
    }

    [Fact]
    public void Roman_round_trips_in_both_reckonings()
    {
        for (long jdn = Jul(-46, 1, 1); jdn < Jul(30, 1, 1); jdn++)
            foreach (var rk in new[] { RomanReckoning.ProlepticJulian, RomanReckoning.Bennett })
            {
                var r = RomanCalendar.FromJdn(jdn, rk);
                if (r == null) { Assert.Equal(RomanReckoning.Bennett, rk); Assert.True(jdn < RomanCalendar.BennettEpochJdn); continue; }
                Assert.Equal(jdn, RomanCalendar.ToJdn(r.Year, r.Month, r.Day, rk));
            }
        for (long jdn = -500_000; jdn < 2_500_000; jdn += 101)
        {
            var r = RomanCalendar.FromJdn(jdn)!;
            Assert.Equal(jdn, RomanCalendar.ToJdn(r.Year, r.Month, r.Day));
        }
    }

    // ---------- Hebrew ----------

    [Fact]
    public void Hebrew_epoch_is_Monday_7_Oct_3761_BCE()
    {
        // 1 Tishri AM 1 = Monday 7 October 3761 BCE (Julian), the molad BaHaRaD (Maimonides, Sanctification of the New Moon 6.8).
        Assert.Equal(HebrewCalendar.EpochJdn, Jul(-3760, 10, 7));
        Assert.Equal(1, DayCount.Weekday(HebrewCalendar.EpochJdn));
        Assert.Equal(HebrewCalendar.EpochJdn, HebrewCalendar.NewYear(1));
    }

    [Theory]
    // Published holiday dates (hebcal.com and any Jewish calendar; the evening before begins the day):
    // Rosh Hashanah 5784, 5785, 5786, 5787; Pesach 15 Nisan 5784, 5785, 5786; Hanukkah 25 Kislev 5785 (first candle
    // at sunset on 25 Dec 2024, so the day's daylight is 26 Dec).
    [InlineData(5784, 7, 1, 2023, 9, 16)]
    [InlineData(5785, 7, 1, 2024, 10, 3)]
    [InlineData(5786, 7, 1, 2025, 9, 23)]
    [InlineData(5787, 7, 1, 2026, 9, 12)]
    [InlineData(5784, 1, 15, 2024, 4, 23)]
    [InlineData(5785, 1, 15, 2025, 4, 13)]
    [InlineData(5786, 1, 15, 2026, 4, 2)]
    [InlineData(5785, 9, 25, 2024, 12, 26)]
    public void Hebrew_published_dates(int hy, int hm, int hd, int y, int m, int d)
    {
        Assert.Equal(Greg(y, m, d), HebrewCalendar.ToJdn(hy, hm, hd));
        Assert.Equal(new HebrewDate(hy, hm, hd), HebrewCalendar.FromJdn(Greg(y, m, d)));
    }

    [Fact]
    public void Hebrew_agrees_with_dotnet_HebrewCalendar_over_its_whole_range()
    {
        // .NET's HebrewCalendar (an independent implementation, table-driven) covers 1 Jan 1583 – 29 Sep 2239: whole
        // years AM 5344–5998.
        var cal = new NetHebrewCalendar();
        for (int y = 5344; y <= 5998; y++)
        {
            var rh = cal.ToDateTime(y, 1, 1, 0, 0, 0, 0);
            Assert.Equal(Greg(rh.Year, rh.Month, rh.Day), HebrewCalendar.NewYear(y));
            Assert.Equal(cal.GetDaysInYear(y), HebrewCalendar.DaysInYear(y));
            Assert.Equal(cal.IsLeapYear(y), HebrewCalendar.IsLeap(y));
            // .NET counts months from Tishri (1) with Adar I = 6, Adar II = 7 in a leap year.
            var ours = HebrewCalendar.MonthsInOrder(y).ToArray();
            Assert.Equal(cal.GetMonthsInYear(y), ours.Length);
            for (int i = 0; i < ours.Length; i++)
                Assert.Equal(cal.GetDaysInMonth(y, i + 1), HebrewCalendar.DaysInMonth(y, ours[i]));
        }
    }

    [Fact]
    public void Hebrew_round_trips_and_year_lengths_are_legal()
    {
        for (long jdn = HebrewCalendar.EpochJdn; jdn < 2_900_000; jdn += 29)
        {
            var h = HebrewCalendar.FromJdn(jdn)!;
            Assert.Equal(jdn, HebrewCalendar.ToJdn(h.Year, h.Month, h.Day));
        }
        int[] legal = [353, 354, 355, 383, 384, 385];
        for (int y = 1; y < 7000; y++)
        {
            Assert.Contains(HebrewCalendar.DaysInYear(y), legal);
            Assert.DoesNotContain(DayCount.Weekday(HebrewCalendar.NewYear(y)), new[] { 0, 3, 5 });
        }
        Assert.Null(HebrewCalendar.FromJdn(HebrewCalendar.EpochJdn - 1));
    }

    // ---------- Islamic ----------

    [Fact]
    public void Islamic_epoch_is_16_July_622()
    {
        // Civil epoch: 1 Muharram AH 1 = Friday 16 July 622 (Julian); astronomical: Thursday 15 July.
        Assert.Equal(Jul(622, 7, 16), IslamicCalendar.ToJdn(1, 1, 1));
        Assert.Equal(5, DayCount.Weekday(IslamicCalendar.ToJdn(1, 1, 1)));
        Assert.Equal(Jul(622, 7, 15), IslamicCalendar.ToJdn(1, 1, 1, IslamicEpoch.Astronomical));
    }

    [Fact]
    public void Islamic_leap_years_are_the_eleven_of_the_30_year_cycle()
    {
        int[] leaps = [2, 5, 7, 10, 13, 16, 18, 21, 24, 26, 29];
        for (int y = 1; y <= 30; y++) Assert.Equal(leaps.Contains(y), IslamicCalendar.IsLeap(y));
        Assert.Equal(10631, IslamicCalendar.ToJdn(31, 1, 1) - IslamicCalendar.ToJdn(1, 1, 1));
    }

    [Fact]
    public void Islamic_agrees_with_dotnet_HijriCalendar()
    {
        // .NET's HijriCalendar (adjustment 0) is the same 30-year scheme on the astronomical epoch (its first day is
        // 18 July 622 Gregorian = 15 July Julian). Every day from AH 1 to 9999 CE.
        var hijri = new HijriCalendar { HijriAdjustment = 0 };
        var start = hijri.MinSupportedDateTime.Date.AddDays(1);
        for (var t = start; t.Year < 9999; t = t.AddDays(1))
        {
            var ours = IslamicCalendar.FromJdn(Greg(t.Year, t.Month, t.Day), IslamicEpoch.Astronomical)!;
            Assert.Equal((hijri.GetYear(t), hijri.GetMonth(t), hijri.GetDayOfMonth(t)), (ours.Year, ours.Month, ours.Day));
        }
    }

    [Fact]
    public void Islamic_round_trips()
    {
        foreach (var e in new[] { IslamicEpoch.Civil, IslamicEpoch.Astronomical })
            for (long jdn = IslamicCalendar.EpochJdn(e); jdn < 5_400_000; jdn += 13)
            {
                var i = IslamicCalendar.FromJdn(jdn, e)!;
                Assert.Equal(jdn, IslamicCalendar.ToJdn(i.Year, i.Month, i.Day, e));
            }
        Assert.Null(IslamicCalendar.FromJdn(IslamicCalendar.EpochJdn(IslamicEpoch.Civil) - 1));
    }
}
