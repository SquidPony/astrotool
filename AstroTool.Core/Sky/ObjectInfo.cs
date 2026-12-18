using System.Globalization;
using CosineKitty;
using AE = CosineKitty.Astronomy;

namespace AstroTool.Core.Sky;

public sealed record InfoRow(string Label, string Value);

public sealed record InfoSection(string Title, List<InfoRow> Rows);

/// <summary>Everything the details sheet shows for one object, for one observer and instant.</summary>
public sealed record ObjectInfo(string Id, string Name, string Subtitle, string Kind, string Color,
    double AltitudeDeg, double AzimuthDeg, double RaJ2000Deg, double DecJ2000Deg, List<InfoSection> Sections);

/// <summary>Builds <see cref="ObjectInfo"/> for planets, the Sun and Moon, Galilean moons, catalogue stars and Messier objects.</summary>
public static class ObjectDescriber
{
    private const double AuKm = 149_597_870.7;
    private const double LightSecondsPerAu = 499.004783836;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;


    public static ObjectInfo? Describe(string id, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var body = SkyEngine.Bodies.FirstOrDefault(b => b.Id == id);
        if (body != null) return DescribeBody(body, utc, where, zone);
        if (SkyEngine.GalileanMoons.Any(m => m.Id == id)) return DescribeGalilean(id, utc, where, zone);
        if (SkyCatalog.Star(id) is { } star) return DescribeStar(star, utc, where, zone);
        if (FaintStars.Find(id) is { } faint) return DescribeFaintStar(faint, utc, where, zone);
        if (SkyCatalog.DeepSky(id) is { } dso) return DescribeDeepSky(dso, utc, where, zone);
        if (FamousDeepLooks.Find(id) is { } look) return DescribeLook(look, utc, where, zone);
        return null;
    }

    // ---------- solar system ----------

    private static ObjectInfo DescribeBody(SkyEngine.SolarSystemBody b, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var p = SkyEngine.Place(b, utc, where);
        var time = utc.Astro;
        var obs = where.ToObserver();
        var sections = new List<InfoSection> { PositionSection(p.AltitudeDeg, p.AltitudeAirlessDeg, p.AzimuthDeg,
            p.RightAscensionHours, p.DeclinationDeg, p.RaJ2000Hours, p.DecJ2000Deg, p.Constellation, utc, where) };
        sections.Add(VisibilitySection(b.Body, utc, obs, zone, b.Body == Body.Sun));
        if (DeltaTSection(b, utc, where, zone) is { } spread) sections.Add(spread);

        var phys = new List<InfoRow>();
        if (b.Body == Body.Moon)
        {
            phys.Add(new("Distance", $"{p.DistanceAu * AuKm:N0} km"));
            phys.Add(new("Light time", $"{p.DistanceAu * LightSecondsPerAu:F2} s"));
        }
        else
        {
            phys.Add(new("Distance", $"{p.DistanceAu:F4} AU ({p.DistanceAu * AuKm / 1e6:N1} million km)"));
            phys.Add(new("Light time", LightTime(p.DistanceAu)));
        }
        phys.Add(new("Magnitude", Mag(p.Magnitude ?? 0)));
        phys.Add(new("Apparent size", Size(p.AngularDiameterArcsec)));
        phys.Add(new("Radius", $"{b.RadiusKm:N0} km"));
        if (b.Body != Body.Sun)
        {
            phys.Add(new("Illuminated", $"{(p.IlluminatedFraction ?? 1) * 100:F1}%"));
            phys.Add(new("Phase angle", $"{p.PhaseAngleDeg ?? 0:F1}°"));
            phys.Add(new("Elongation", $"{AE.AngleFromSun(b.Body, time):F1}° from the Sun"));
        }

        string subtitle;
        if (b.Body == Body.Moon)
        {
            double phase = AE.MoonPhase(time);
            subtitle = $"{PhaseName(phase)} · {(p.IlluminatedFraction ?? 0) * 100:F0}% lit";
            var moon = new List<InfoRow>
            {
                new("Phase", PhaseName(phase)),
                new("Age", $"{phase / 360.0 * 29.530588:F1} days since new"),
            };
            var q = AE.SearchMoonQuarter(time);
            for (int i = 0; i < 4; i++)
            {
                string name = q.quarter switch { 0 => "New Moon", 1 => "First Quarter", 2 => "Full Moon", _ => "Last Quarter" };
                moon.Add(new($"Next {name}", TimeText.When(SkyTime.FromAstro(q.time), utc, zone)));
                q = AE.NextMoonQuarter(q);
            }
            var lib = AE.Libration(time);
            moon.Add(new("Libration", $"{lib.elon:+0.0;−0.0}° longitude, {lib.elat:+0.0;−0.0}° latitude"));
            sections.Add(new InfoSection("Moon", moon));
        }
        else if (b.Body == Body.Sun)
        {
            subtitle = "Our star · G2V";
            phys.Add(new("Spectral type", "G2V"));
        }
        else
        {
            var ill = AE.Illumination(b.Body, time);
            phys.Add(new("From the Sun", $"{ill.helio_dist:F4} AU"));
            phys.Add(new("Orbital period", $"{AE.PlanetOrbitalPeriod(b.Body) / 365.25:0.###} years"));
            if (b.Body == Body.Saturn) phys.Add(new("Ring tilt", $"{ill.ring_tilt:F1}°"));
            subtitle = (b.Kind == SkyObjectKind.DwarfPlanet ? "Dwarf planet" : "Planet") + $" in {p.Constellation}";
        }
        sections.Add(new InfoSection(b.Body == Body.Sun ? "The Sun" : "Physical", phys));
        return new ObjectInfo(b.Id, b.Name, subtitle, KindName(b.Kind), SkyScene.Colors.GetValueOrDefault(b.Id, "#fff"),
            p.AltitudeDeg, p.AzimuthDeg, p.RaJ2000Hours * 15, p.DecJ2000Deg, sections);
    }

    /// <summary>
    /// Before <see cref="DeltaTSpread.ShownBeforeYear"/>: how far the body's place and its next rise and set move with
    /// ΔT ± 1σ (<see cref="DeltaTSpread"/>; the sky view draws the same spread as a faint arc). Null for later dates.
    /// </summary>
    private static InfoSection? DeltaTSection(SkyEngine.SolarSystemBody b, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        if (!DeltaTSpread.IsDeepTime(utc)) return null;
        double sigma = DeltaTSpread.Sigma(utc);
        if (!(sigma >= 1)) return null;
        var spread = DeltaTSpread.Of(b.Body, b.Id, utc, where, sigma, samples: 3);
        var rows = new List<InfoRow>
        {
            new("ΔT", $"{HistoricalEclipses.Secs(DeltaT.Seconds(utc.Ut))} s ± {DateReliability.Span(sigma)} (1σ, {DeltaT.ShortName(DeltaT.Current)})"),
        };
        rows.Add(new("Place at this clock time", PlaceText(b, spread, utc, where)));
        foreach (var (dir, label) in new[] { (Direction.Rise, "Rises"), (Direction.Set, "Sets") })
        {
            var e = DeltaTSpread.RiseSet(b.Body, utc, where, dir, sigma);
            if (e == null) continue;
            string text = DeltaTSpread.EventShiftText(e);
            if (text.Length == 0) continue;
            var az = new[] { e.MinusAzimuthDeg, e.PlusAzimuthDeg, e.NominalAzimuthDeg }.OfType<double>().ToList();
            double lo = az.Min(), hi = az.Max();
            string azText = hi - lo >= 0.05 ? $" · azimuth {lo.ToString("0.0", Inv)}°–{hi.ToString("0.0", Inv)}°" : "";
            rows.Add(new($"{label} {TimeText.When(e.Nominal, utc, zone)}", text + azText));
        }
        rows.Add(new("Why", "At a given clock time the Earth has turned the same whatever ΔT is, so the stars and the horizon stay " +
            "put; ΔT moves the Moon, Sun and planets along their paths. The sky view draws the spread as a faint arc " +
            "(Layers › ΔT uncertainty)."));
        return new InfoSection("ΔT uncertainty", rows);
    }

    private static string PlaceText(SkyEngine.SolarSystemBody b, BodySpread s, SkyTime utc, GeoLocation where)
    {
        string text = $"{DeltaTSpread.AngleText(s.SpreadArcmin)} along its path from ΔT −1σ to +1σ " +
            $"(−1σ: {DeltaTSpread.AngleText(s.MinusArcmin)}, +1σ: {DeltaTSpread.AngleText(s.PlusArcmin)} from the drawn place)";
        if (b.Body is Body.Moon or Body.Sun)
        {
            double diamArcmin = SkyEngine.Place(b, utc, where).AngularDiameterArcsec / 60;
            if (diamArcmin > 0) text += $"; {(s.SpreadArcmin / diamArcmin).ToString(s.SpreadArcmin / diamArcmin < 10 ? "0.0" : "0", Inv)} disc widths";
        }
        return text;
    }

    private static ObjectInfo DescribeGalilean(string id, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var all = SkyEngine.PlaceGalileanMoons(utc, where).ToList();
        var p = all.First(m => m.Id == id);
        var jupiter = SkyEngine.Place(SkyEngine.Bodies.First(b => b.Id == "jupiter"), utc, where);
        var sections = new List<InfoSection> { PositionSection(p.AltitudeDeg, p.AltitudeAirlessDeg, p.AzimuthDeg,
            p.RightAscensionHours, p.DeclinationDeg, p.RaJ2000Hours, p.DecJ2000Deg, p.Constellation, utc, where) };

        // Offset from Jupiter in the sky, east/west and north/south (arcseconds).
        double dRa = (p.RightAscensionHours - jupiter.RightAscensionHours) * 15;
        if (dRa > 180) dRa -= 360; if (dRa < -180) dRa += 360;
        double east = dRa * Math.Cos(jupiter.DeclinationDeg * Math.PI / 180) * 3600;
        double north = (p.DeclinationDeg - jupiter.DeclinationDeg) * 3600;
        double sep = Math.Sqrt(east * east + north * north);
        var (_, _, radius, _) = SkyEngine.GalileanMoons.First(m => m.Id == id);
        double jupiterRadii = sep / (jupiter.AngularDiameterArcsec / 2);
        bool behind = p.DistanceAu > jupiter.DistanceAu;
        sections.Add(new InfoSection("Around Jupiter", new List<InfoRow>
        {
            new("Separation", $"{sep:F0}″ {(east >= 0 ? "east" : "west")} of Jupiter ({jupiterRadii:F1} Jupiter radii)"),
            new("Side", behind ? "Beyond Jupiter (farther from us)" : "In front of Jupiter (nearer to us)"),
            new("Magnitude", Mag(p.Magnitude ?? 0)),
            new("Apparent size", Size(p.AngularDiameterArcsec)),
            new("Radius", $"{radius:N0} km"),
            new("Distance", $"{p.DistanceAu:F4} AU"),
        }));
        sections.Add(new InfoSection("Note", new List<InfoRow>
        {
            new("Rise and set", "Same as Jupiter"),
            new("Model", "L1.2 theory; transits, shadows and eclipses by Jupiter are not shown"),
        }));
        return new ObjectInfo(id, p.Name, "Moon of Jupiter", "Moon of Jupiter", SkyScene.Colors.GetValueOrDefault(id, "#fff"),
            p.AltitudeDeg, p.AzimuthDeg, p.RaJ2000Hours * 15, p.DecJ2000Deg, sections);
    }

    // ---------- stars and deep sky ----------

    private static ObjectInfo DescribeStar(CatalogStar s, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var proj = new SkyEngine.StarProjector(utc, where);
        var r = proj.Project(s);
        var (raNow, decNow) = s.PositionAt(utc.Astro.tt / 365.25);
        var sections = new List<InfoSection>
        {
            PositionSection(r.AltDeg, r.AltAirlessDeg, r.AzDeg, r.RaHours, r.DecDeg, raNow / 15, decNow, r.Constellation, utc, where),
            FixedObjectVisibility(raNow / 15, decNow, s.ParallaxMas > 0 ? 3261.563777 / s.ParallaxMas : 1000, utc, where, zone),
        };
        var star = new List<InfoRow>
        {
            new("Magnitude", Mag(s.VMag) + (s.HipparcosVMag is { } mean
                ? $" at its brightest, as drawn (GCVS maximum; Hipparcos measured {mean.ToString("0.00", Inv)} on average)" : "")),
        };
        if (s.VariabilityText is { } variable) star.Add(new("Variable star", variable));
        if (s.SpectralType.Length > 0) star.Add(new("Spectral type", s.SpectralType));
        if (s.BV is { } bv) star.Add(new("Colour index B−V", bv.ToString("0.00", Inv)));
        if (s.ParallaxMas > 0)
        {
            double ly = 3261.563777 / s.ParallaxMas, pc = 1000 / s.ParallaxMas;
            string uncertain = s.ParallaxMas < 2 ? " (uncertain)" : "";
            star.Add(new("Distance", $"{ly:N1} light-years ({pc:N1} pc){uncertain}"));
            star.Add(new("Absolute magnitude", Mag(s.VMag + 5 + 5 * Math.Log10(s.ParallaxMas / 1000))));
            star.Add(new("Parallax", $"{s.ParallaxMas:F2} mas"));
        }
        star.Add(new("Proper motion", $"{Math.Sqrt(s.PmRaMas * s.PmRaMas + s.PmDecMas * s.PmDecMas) / 1000:F3}″ per year"));
        if (s.RadialVelocityKms is { } rv)
            star.Add(new("Radial velocity", (rv > 0 ? "+" : rv < 0 ? "−" : "") + Math.Abs(rv).ToString("0.#", Inv) + " km/s"
                + (rv > 0 ? " (receding)" : rv < 0 ? " (approaching)" : "")));
        star.Add(new("Catalogue", s.CatalogueIds));
        if (!s.HasHip) star.Add(new("Source", "Not in the Hipparcos Catalogue: position and motion from Tycho-2, no distance"));
        sections.Add(new InfoSection("Star", star));
        if (ObservingSection(s.Id) is { } obsStar) sections.Add(obsStar);
        string subtitle = string.Join(" · ", new[] { s.ProperName.Length > 0 ? s.Designation : null, $"Star in {r.Constellation}" }.Where(x => x != null));
        return new ObjectInfo(s.Id, s.DisplayName, subtitle, "Star", StarColor(s.BV ?? 0.6), r.AltDeg, r.AzDeg, raNow, decNow, sections);
    }

    /// <summary>A star of the faint list (Tycho-2): where it is, how bright, and that its V and colour are approximate.</summary>
    private static ObjectInfo DescribeFaintStar(FaintStar s, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var proj = new SkyEngine.StarProjector(utc, where);
        var r = proj.Project(s.RaDeg / 15, s.DecDeg, s.PmRaMas, s.PmDecMas, 0);
        var (raNow, decNow) = s.PositionAt(utc.Astro.tt / 365.25);
        var sections = new List<InfoSection>
        {
            PositionSection(r.AltDeg, r.AltAirlessDeg, r.AzDeg, r.RaHours, r.DecDeg, raNow / 15, decNow, r.Constellation, utc, where),
            FixedObjectVisibility(raNow / 15, decNow, 1000, utc, where, zone),
        };
        var star = new List<InfoRow> { new("Magnitude", Mag(s.VMag) + " (V, from Tycho VT and BT)") };
        if (s.BV is { } bv)
            star.Add(new("Colour index B−V", bv >= 2.0 ? "2.0 or redder" : bv <= -0.5 ? "−0.5 or bluer"
                : $"{(bv < 0 ? "−" : "")}{Math.Abs(bv).ToString("0.00", Inv)} (approximate)"));
        star.Add(new("Proper motion", $"{Math.Sqrt(s.PmRaMas * s.PmRaMas + s.PmDecMas * s.PmDecMas) / 1000:F3}″ per year (rounded)"));
        star.Add(new("RA / Dec (J2000, epoch 2000)", $"{Hms(s.RaDeg / 15)}  {Dms(s.DecDeg, true)}"));
        star.Add(new("Catalogue", s.Name));
        star.Add(new("Source", "Tycho-2 Catalogue (Høg et al. 2000), CC BY-NC 3.0 IGO. Credit: ESA"));
        sections.Add(new InfoSection("Star", star));
        return new ObjectInfo(s.Id, s.Name, $"Star in {r.Constellation} · magnitude {s.VMag.ToString("0.0", Inv)}", "Star",
            StarColor(s.BV ?? 0.6), r.AltDeg, r.AzDeg, raNow, decNow, sections);
    }

    private static ObjectInfo DescribeDeepSky(DeepSkyObject d, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var proj = new SkyEngine.StarProjector(utc, where);
        var r = proj.Project(d.RaDeg / 15, d.DecDeg);
        var sections = new List<InfoSection>
        {
            PositionSection(r.AltDeg, r.AltAirlessDeg, r.AzDeg, r.RaHours, r.DecDeg, d.RaDeg / 15, d.DecDeg, r.Constellation, utc, where),
            FixedObjectVisibility(d.RaDeg / 15, d.DecDeg, 1e6, utc, where, zone),
        };
        var rows = new List<InfoRow> { new("Type", d.TypeName) };
        if (d.Magnitude is { } m) rows.Add(new("Magnitude", Mag(m)));
        if (d.SizeArcmin.Length > 0) rows.Add(new("Size", d.SizeArcmin.Replace("x", "′ × ") + "′"));
        if (d.PositionAngle is { } pa) rows.Add(new("Position angle", $"{pa:F0}°"));
        if (d.Ngc.Length > 0) rows.Add(new("Also", d.Ngc));
        rows.Add(new("Source", d.Ngc.Length > 0 || d.Id.StartsWith("NGC") || d.Id.StartsWith("IC") ? "OpenNGC (Mattia Verga), CC BY-SA 4.0" : "Messier catalogue"));
        sections.Add(new InfoSection("Deep sky", rows));
        if (ObservingSection(d.Id) is { } obsDeep) sections.Add(obsDeep);
        return new ObjectInfo(d.Id, d.DisplayName, $"{d.TypeName} in {r.Constellation}", "Deep sky", "#9fd0ff",
            r.AltDeg, r.AzDeg, d.RaDeg, d.DecDeg, sections);
    }

    /// <summary>Kind of a famous deep picture's sheet (<see cref="FamousDeepLooks"/>): the sheet adds the picture button.</summary>
    public const string LookKind = "Famous deep look";

    private static ObjectInfo DescribeLook(DeepLook l, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        var proj = new SkyEngine.StarProjector(utc, where);
        var r = proj.Project(l.RaDeg / 15, l.DecDeg);
        var sections = new List<InfoSection>
        {
            new("Famous picture", new List<InfoRow>
            {
                new("Year", l.Year.ToString(Inv)),
                new("Telescope", l.Telescope),
                new("Instrument", l.Instrument),
                new("Field", l.FieldText),
                new("About the field", l.SizeNote),
                new("Why it is famous", l.Facts),
                new("Source", l.FactsSource),
                new("Position from", l.PositionSource),
            }),
            PositionSection(r.AltDeg, r.AltAirlessDeg, r.AzDeg, r.RaHours, r.DecDeg, l.RaDeg / 15, l.DecDeg, r.Constellation, utc, where),
            FixedObjectVisibility(l.RaDeg / 15, l.DecDeg, 1e6, utc, where, zone),
        };
        return new ObjectInfo(l.Id, l.Name, $"{l.Year} · {l.Telescope} · in {r.Constellation}", LookKind, "#c4a8ff",
            r.AltDeg, r.AzDeg, l.RaDeg, l.DecDeg, sections);
    }

    // ---------- shared sections ----------

    /// <summary>For a showpiece (Data/showpieces.csv): what equipment shows it well and what to look for.</summary>
    private static InfoSection? ObservingSection(string id)
    {
        if (Showpieces.Find(id) is not { } s) return null;
        return new InfoSection("Observing", new List<InfoRow>
        {
            new("Showpiece", s.CategoryName),
            new("Shows well in", s.EquipmentName),
            new("What to see", s.Note),
        });
    }

    private static InfoSection PositionSection(double alt, double altAirless, double az, double raHoursDate, double decDate,
        double raHoursJ2000, double decJ2000, string constellation, SkyTime utc, GeoLocation where)
    {
        double lst = AE.SiderealTime(utc.Astro) + where.LongitudeDeg / 15;
        double ha = ((lst - raHoursDate) % 24 + 36) % 24 - 12;
        var rows = new List<InfoRow>
        {
            new("Altitude", $"{Dms(alt, false)}" + (alt > -1 ? $" (airless {altAirless:F2}°)" : "")),
            new("Azimuth", $"{Dms(az, false, unsigned: true)} {Compass(az)}"),
            new("RA / Dec (of date)", $"{Hms(raHoursDate)}  {Dms(decDate, true)}"),
            new("RA / Dec (J2000)", $"{Hms(raHoursJ2000)}  {Dms(decJ2000, true)}"),
            EclipticRow(raHoursJ2000, decJ2000, utc),
            new("Hour angle", $"{(ha < 0 ? "−" : "+")}{Hms(Math.Abs(ha))}"),
            new("Constellation", ConstellationName(constellation)),
        };
        if (alt > 0) rows.Add(new("Air mass", $"{AirMass(alt):F2}"));
        return new InfoSection("Position now", rows);
    }

    /// <summary>Ecliptic longitude/latitude on the mean ecliptic and equinox of date (Vondrák et al. 2011 precession).</summary>
    private static InfoRow EclipticRow(double raHoursJ2000, double decJ2000, SkyTime utc)
    {
        var (lon, lat) = Precession.EclipticOfDate(SkyScene.UnitVector(raHoursJ2000 * 15, decJ2000), Precession.JulianEpoch(utc.Astro.tt));
        return new("Ecliptic λ / β (of date)", $"{Dms(lon, false, unsigned: true)}  {Dms(lat, true)}");
    }

    private static InfoSection VisibilitySection(Body body, SkyTime utc, Observer obs, ObserverClock zone, bool isSun)
    {
        var time = utc.Astro;
        var rows = new List<InfoRow>();
        var rise = AE.SearchRiseSet(body, obs, Direction.Rise, time, 2);
        var set = AE.SearchRiseSet(body, obs, Direction.Set, time, 2);
        var transit = AE.SearchHourAngle(body, obs, 0, time, +1);
        AddRiseSet(rows, rise is null ? null : SkyTime.FromAstro(rise), set is null ? null : SkyTime.FromAstro(set),
            SkyTime.FromAstro(transit.time), transit.hor.altitude, utc, zone,
            () => AE.Horizon(time, obs, AE.Equator(body, time, obs, EquatorEpoch.OfDate, Aberration.Corrected).ra,
                AE.Equator(body, time, obs, EquatorEpoch.OfDate, Aberration.Corrected).dec, Refraction.Normal).altitude > 0);
        if (isSun)
        {
            // Day length on the observer's current calendar day.
            var midnight = zone.FromLocal(zone.Local(utc) with { Hour = 0, Minute = 0, Second = 0 });
            var r = AE.SearchRiseSet(body, obs, Direction.Rise, midnight.Astro, 1);
            if (r != null)
            {
                var s = AE.SearchRiseSet(body, obs, Direction.Set, r, 1);
                if (s != null)
                {
                    var len = TimeSpan.FromDays(s.ut - r.ut);
                    rows.Add(new("Day length", $"{(int)len.TotalHours} h {len.Minutes} min"));
                }
            }
        }
        return new InfoSection("Rise and set", rows);
    }

    private static InfoSection FixedObjectVisibility(double raHoursJ2000, double decJ2000, double distanceLy, SkyTime utc, GeoLocation where, ObserverClock zone)
    {
        // Star1 is global library state; serialise access.
        lock (StarSlot.Gate)
        {
            AE.DefineStar(Body.Star1, raHoursJ2000, decJ2000, Math.Max(distanceLy, 1));
            return VisibilitySection(Body.Star1, utc, where.ToObserver(), zone, false);
        }
    }

    private static void AddRiseSet(List<InfoRow> rows, SkyTime? rise, SkyTime? set, SkyTime transit, double transitAlt,
        SkyTime now, ObserverClock zone, Func<bool> isUp)
    {
        if (rise == null && set == null)
        {
            rows.Add(new("Rise / set", isUp() ? "Circumpolar: above the horizon all day" : "Does not rise today"));
        }
        else
        {
            if (rise is { } r) rows.Add(new("Rises", $"{TimeText.When(r, now, zone)} ({TimeText.Relative(r, now)})"));
            if (set is { } s) rows.Add(new("Sets", $"{TimeText.When(s, now, zone)} ({TimeText.Relative(s, now)})"));
        }
        rows.Add(new("Highest", $"{TimeText.When(transit, now, zone)} at {transitAlt:F1}°"));
    }

    // ---------- formatting ----------

    public static string PhaseName(double phaseDeg) => phaseDeg switch
    {
        < 6 or >= 354 => "New Moon",
        < 84 => "Waxing crescent",
        < 96 => "First quarter",
        < 174 => "Waxing gibbous",
        < 186 => "Full Moon",
        < 264 => "Waning gibbous",
        < 276 => "Last quarter",
        _ => "Waning crescent",
    };

    private static string KindName(SkyObjectKind k) => k switch
    {
        SkyObjectKind.Sun => "Star", SkyObjectKind.Moon => "Moon", SkyObjectKind.DwarfPlanet => "Dwarf planet",
        _ => "Planet",
    };

    public static string Hms(double hours)
    {
        hours = ((hours % 24) + 24) % 24;
        int h = (int)hours; double m = (hours - h) * 60; int mi = (int)m; double s = (m - mi) * 60;
        if (s >= 59.95) { s = 0; mi++; if (mi == 60) { mi = 0; h = (h + 1) % 24; } }
        return $"{h}h {mi:00}m {s.ToString("00.0", Inv)}s";
    }

    public static string Dms(double deg, bool signed, bool unsigned = false)
    {
        string sign = deg < 0 ? "−" : signed ? "+" : "";
        if (unsigned) sign = "";
        double a = Math.Abs(deg);
        int d = (int)a; double m = (a - d) * 60; int mi = (int)m; int s = (int)Math.Round((m - mi) * 60);
        if (s == 60) { s = 0; mi++; } if (mi == 60) { mi = 0; d++; }
        return $"{sign}{d}° {mi:00}′ {s:00}″";
    }

    public static string Compass(double az)
    {
        string[] names = { "N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW" };
        return names[(int)Math.Round(((az % 360) + 360) % 360 / 22.5) % 16];
    }

    private static string Mag(double m) => (m < 0 ? "−" : "") + Math.Abs(m).ToString("0.00", Inv);

    private static string Size(double arcsec) => arcsec >= 120
        ? $"{(int)(arcsec / 60)}′ {arcsec % 60:00}″"
        : arcsec >= 1 ? $"{arcsec:F1}″" : $"{arcsec * 1000:F0} mas";

    private static string LightTime(double au)
    {
        double s = au * LightSecondsPerAu;
        return s >= 3600 ? $"{(int)(s / 3600)} h {(int)(s % 3600 / 60)} min" : $"{(int)(s / 60)} min {(int)(s % 60)} s";
    }

    /// <summary>Pickering (2002) air mass from apparent altitude in degrees.</summary>
    public static double AirMass(double altDeg) =>
        1.0 / Math.Sin((altDeg + 244.0 / (165.0 + 47.0 * Math.Pow(Math.Max(altDeg, 0), 1.1))) * Math.PI / 180);

    public static string StarColor(double bv) => bv switch
    {
        < -0.2 => "#9bb2ff", < 0.0 => "#aabfff", < 0.3 => "#cad7ff", < 0.5 => "#f8f7ff",
        < 0.8 => "#fff4ea", < 1.2 => "#ffe1b5", < 1.5 => "#ffd29c", _ => "#ffc078",
    };

    private static string ConstellationName(string name) => name;
}
