# Field use, accessibility, live data and platform features in sky and outdoor apps

Survey slice for AstroTool (phone-first, .NET MAUI, Android first, then Windows). Main user: an archaeoastronomer working
in the field at night, often offline. Compiled 2026-12-17 (endpoint checks ran 2026-12-18 ~02:00 UTC from one Windows
machine with curl). This adds to `docs/research/live-data-sources.md` (2026-12-03); it does not repeat sources already
covered there except where today's check changes the verdict.

Legend: **OK** = endpoint answered with real data today. **Doc** = taken from the vendor's own page or store listing.
**UNVERIFIED** = from memory, a third-party summary, or not confirmed; treat as unknown. Store-listing claims are
marketing copy and may lag the app.

---

## 1. Night and field use

| Feature | Who has it (version if known) | How good | Notes / source |
|---|---|---|---|
| Red "night vision" theme | Nearly all: SkySafari 7/8, Stellarium Mobile (free tier), Sky Guide, Star Walk 2, Sky Tonight, Heavens-Above (Android), PhotoPills | Mostly a colour theme. SkySafari's is red-on-black with an optional inverse (dark-on-red) mode | SkySafari user guide "Night Vision Help" and "Appearance and Behavior"; Stellarium product page lists night mode in the free tier |
| True red (no green/blue anywhere, photos suppressed) | SkySafari 7 suppressed images in Night Vision; users report SkySafari 8's Info screen is "too much red" and no longer suppresses pictures | Regressions are common; a user found Android's system dark mode made SkySafari 7 Pro text render white instead of red | SkySafari community threads (support.simulationcurriculum.com). Lesson: test night mode with system dark mode on and off, and hide or red-tint every photo |
| Redden the keyboard / system UI | SkySafari "Redden Keyboard in Night Vision" option (platform not stated, UNVERIFIED for Android). Older Android reports: keyboard and nav bar stay white; one fix hides the nav buttons in night mode | An app cannot tint Android's soft keyboard or system bars; the only in-app fix is to hide the bars (immersive mode) and avoid the system keyboard at night (own red keypad) | SkySafari appearance help; Android forum threads |
| Whole-device red | Android: Accessibility colour filter (Samsung "Colour filter" can tint red; Pixel "Color correction" does not do red per an Android 13 AstroBin user); third-party overlays Red Moon (open source, F-Droid), Twilight; iOS: Accessibility Colour Filters + Reduce White Point (S&T, Sky at Night guides) | System overlays cover all apps incl. keyboard; menu names vary by vendor | AstroBin forum t74947; f-droid.org Red Moon; skyandtelescope.org red-light-filter-for-iphone |
| In-app brightness below system minimum | SkySafari "Screen Brightness" (iOS, in-app only); Android apps can set per-window brightness; Android 12+ "Extra dim" goes darker than the slider (UNVERIFIED per device) | Few apps go darker than the OS minimum; Sunset (Android) did, per Universe Today | SkySafari night-vision help; universetoday.com 103169 |
| Keep screen awake | SkySafari "Prevent Sleep" (Plus/Pro only) | Simple, valued | SkySafari appearance help |
| Hide UI / immersive full screen | Common in sky apps; rarely a documented setting | Needed so the white nav bar does not ruin night mode | General |
| Orientation lock inside app | SkySafari "Allow Auto Rotation" (on iPad overrides hardware lock) | Rare as an explicit setting | SkySafari appearance help |
| Offline star/DSO catalogues | Stellarium Mobile free: 3 M stars + DSO imagery offline; Plus: 1.8 G stars, 2.3 M DSOs; SkySafari 7/8 offline; Sky Guide, Star Walk 2 offline. Stellarium Web needs internet | Good across mainstream phone apps | stellarium.com/products; sterngucker.de comparison (2026-09-30) |
| Offline maps for site work | The Photographer's Ephemeris: 7 map types incl. 2 offline (tiles must be pre-downloaded); topo data only 60N to 47S. Sun Surveyor: offline coordinates and saved sites, but Map View and Street View need network. PhotoPills: offline widgets; offline maps UNVERIFIED | Weak spot in sky apps; photographers' planners do it better | apps.apple.com TPE id366195670; Sun Surveyor Lite id552754407 |
| GPS-less use | Sun Surveyor: enter coordinates, save/load sites with no data or GPS; SkySafari and Stellarium allow manual site entry | Standard but often buried | Sun Surveyor listing |
| KML/KMZ site import/export | Sun Surveyor (import/export Google Earth .kmz/.kml); PhotoPills (share a point of interest as KMZ) | Good, and matches how archaeologists hold site lists | Sun Surveyor listing; PhotoPills user guide |
| Magnetic declination correction | Sun Surveyor; many compass apps. Android has an offline WMM in `android.hardware.GeomagneticField` (UNVERIFIED which WMM epoch a given Android build carries); WMM2025 coefficients are free from NOAA NCEI, valid 2025-2030 | Usually invisible; few apps show the declination value used | ncei.noaa.gov world-magnetic-model; Android API reference |
| Compass calibration UX | Sky Guide support: sideways figure-8; Star Walk: drag the sky with two fingers to fix displacement; PhotoPills Night AR: calibration button that aligns the view to the real Sun, Moon or Milky Way | Calibration against a real body is the only approach that fixes magnetometer error; figure-8 only fixes sensor bias | support.fifthstarlabs.com art. 4; starwalk.space fix-sky-displacement tutorial; photopills.com user-guide night-ar |
| No-magnetometer phones | Sky Map and Star Walk fail on phones without a magnetometer (Redmi 9C, Galaxy M02s, J6 reports). Android's game rotation vector works without magnetometer but has an arbitrary north | No mainstream app offers "align on a known star/Sun to set north" as a fallback | Google Sky Map group; Android "Position sensors" doc |
| Sun-sighting for true north | Sunpass (research app, Applied Optics 61(6) 2022): typical 0.5 deg azimuth; with calibration and a mechanical jig better than 0.06 deg (0.03 deg averaged over 8). Solar Compass (shadow alignment, built on Astronomy Engine) | Far better than any magnetometer (several degrees); directly useful for measuring monument alignments | pubmed 35201021; opg.optica.org Applied Optics; apps.apple.com Solar Compass id509901059 |
| Sensor accuracy expectations | All AR apps: "within a few degrees" even calibrated; magnetometer disturbed by cars, mounts, metal | Few apps tell the user how accurate the current heading is | marcosbarbero viewpoint FAQ; sterngucker.de |
| Haptics | No mainstream sky app found that vibrates on target. Small project "n b ra" (iOS) encodes stars as haptic Morse; a DIY device uses hot/cold haptics | Open gap | producthunt n-b-ra; hackster.io ASTRA |
| Voice control | SkySafari: "Use Voice Control", iOS only; toolbar, panel and object commands; star names often fail (Apple dictionary). Night Sky: Siri command (a reviewer said it did not work). Vaonis Singularity LumENS: voice Q&A, needs internet + telescope | Weak everywhere; nothing on Android found | SkySafari appearance help; space.com 40998 |
| Spoken readouts / audio | SkySafari audio tours and pronunciations (paid add-on); ambient sounds and sound effects. Eclipse Soundscapes: GPS-timed narration of the eclipse as it happens | Nobody speaks live alt/az or "next event in 5 min" | SkySafari; eos.org eclipse multisensory article |
| Glove / one-hand use | Nothing documented in any sky app found. Apple Watch Night Sky: raise wrist to identify, crown scrubs time | Gap | apps.apple.com Night Sky id475772902 |
| Battery | SkySafari advises lower in-app brightness to save battery; nothing else documented | Gap: no "field mode" (sensors off, low frame rate) found | SkySafari appearance help |

## 2. Accessibility

| Feature | Who has it | How good | Source |
|---|---|---|---|
| Screen reader (VoiceOver) | SkySafari 7 Pro: AppleVis reviewer calls it "fully accessible with VoiceOver" | Single user review; Android TalkBack not covered | applevis.com/apps/ios/reference/skysafari-7-pro |
| Screen reader (desktop) | Stellarium desktop: a developer said text is drawn as graphics so screen readers fail | Poor | groups.google.com/g/stellarium QijNK3m7yCw |
| Screen reader (Stellarium Mobile) | No accessibility declared on the App Store; 1.15.3 fixed "freezes on Android with accessibility features" | Unknown, probably weak | apkmirror 1.15.3 notes |
| Sky sonification apps | Astreos (AR + sonification + haptics for blind users, UQ 2018); Audio Universe (pitch maps star colour); Eclipse Soundscapes (eclipse narration) | Niche, mostly research or event apps | news.uq.edu.au node/122909; ncl.ac.uk Audio Universe; eos.org |
| Sonification libraries | Astronify (STScI, Python, light curves and spectra, pitch mapping; BSD-style, ascl 2408.005); STRAUSS (Python); NASA/Chandra data sonifications (media, not an API) | Good for 1-D data such as a light curve or a horizon profile; nothing for a live sky | astronify.readthedocs.io; chandra.si.edu |
| Low-vision display | SkySafari: monochrome and inverse-monochrome chart modes, font choice | Better than most | SkySafari appearance help |
| Colour-blind palettes | No sky app found with a colour-blind setting | Gap; use luminance and line style, not hue alone (Esri, BC Cancer palettes) | mk.bcgsc.ca/colorblind; esri.com blog |
| Tactile output | No planetarium found that exports STL/tactile charts. Printable or 3D-printable files exist: Star Coin Project (100 mm constellation discs), Chandra "Touch the Cosmos", CU Boulder BBB constellation models | Gap in apps | pathstoliteracy.org; chandra.si.edu/tactile |
| Printed charts | KStars Printing Wizard (finder charts, vector export); Cartes du Ciel print and CSV lists; dcf21 star-charter (open source, PDF/SVG/PNG) | Desktop only | api.kde.org PrintingWizard; github.com/dcf21/star-charter |

## 3. Live and near-live data

| Feature | Who has it | How good | Source |
|---|---|---|---|
| Satellite passes + calendar add | Heavens-Above (Android): ISS, visible sats, timeline, sky chart + ground track, add pass to calendar, night mode; Pro shows all sats | Strong, long-running | heavens-above.com/Mobile.aspx; Wikipedia |
| Bright passes in "tonight" | Sky Tonight 2026 update: all bright satellite passes in "Visible Tonight"; Night Sky widget shows flyovers; Sky Guide ISS alerts | Good | Sky Tonight listing |
| Starlink trains | Find Starlink (web since 2019, apps): "Remind me" 30 min before; warns times are approximate. Star Walk's own schedule page stopped at Aug 2026 | Few do it; data source is CelesTrak SupGP from SpaceX ephemerides, incl. pre-launch state vectors | apps.apple.com id1501517711; celestrak supplemental |
| Aurora | My Aurora Forecast (Kp + solar wind + cloud), Aurora Alerts (cloud map, light pollution map, webcams), AuroraMe (claims DSCOVR Bz alerts 15-60 min ahead; self-promoting comparison); Light Pollution Map - Dark Sky (aurora widget) | Best apps combine Kp, Bz, cloud and darkness | auroraforecast.me guide (vendor); store listings |
| Meteor showers | Sky Tonight calendar; Night Sky "Live Sky Event" indicator; Light Pollution Map app meteor alerts. IMO publishes ZHR, radiant drift tables and a live ZHR graph (updates every 15 min from submitted counts) | Apps show peak dates; very few show radiant drift or live ZHR | imo.net Perseid pages; IMO calendar (URL now 404, see sources) |
| Comets | COBS: free API for comet list, observations (ICQ/JSON), fitted light curves on site; cite COBS | COBS is the best open source of real comet brightness | cobs.si/help/cobs_api |
| New transients / novae | TNS (account/bot key, UNVERIFIED terms); AAVSO Alert Notices (page moved, 404 today) | No phone sky app found that pushes nova alerts | wis-tns.org |
| Variable stars | AAVSO VSP chart API works anonymously (JSON + PNG charts with comparison-star photometry); VSX still Cloudflare-blocked (earlier note) | Useful for a "variable star with comparison stars" card | app.aavso.org/vsp/api/chart |
| Occultations | IOTA: Occult 4 (desktop) makes predictions; Occult Watcher Cloud with Android/iOS apps "in progress"; GRAZPREP for grazes; PhosphorOccult (iOS, local compute, UNVERIFIED link to OW) | Specialist tools; mainstream apps barely cover lunar occultations | occultations.org/observing/software/ow; 2026 IOTA predictions PDF |
| Weather / cloud | Clear Outside (iOS listings, hourly low/mid/high cloud; developer says no seeing because none is reliable enough); Astrospheric (Canadian model, seeing + transparency; API Pro-only, personal use, 100 credits/day); meteoblue seeing (3 days free on web); 7Timer ASTRO (seeing + transparency, free JSON) | Seeing forecasts are contested; cloud cover is the useful part | apps.apple.com Clear Outside; astrospheric api_info; meteoblue help |
| "Stargazing index" | Sky Tonight: score from Moon phase, light pollution, cloud, object visibility time | Popular summary feature | Sky Tonight listing |
| Light pollution map | Light Pollution Map - Dark Sky app; lightpollutionmap.info (web; VIIRS, World Atlas, SQM readings); Lorenz atlas 2025 (PNG maps) | Good; Bortle is often misused (Lorenz: maps show zenith brightness, not Bortle) | djlorenz.github.io/astronomy/lp |
| Sky brightness with phone | Dark Sky Meter (iOS; Pro claims SQM-L-grade; Android build experimental because cameras vary); Loss of the Night (Android, counts faintest visible stars; feeds GLOBE at Night; single observation sd ~1.2 mag); Light-Pollution-Meter (open source, Moon as calibrator) | Camera methods need per-model calibration; star-count method is device-independent | darkskymeter.com/apps.html; PMC3655480; github.com/jeqcho/Light-Pollution-Meter |
| Citizen science | GLOBE at Night (web app auto-fills date/time/location; printable magnitude charts by J. Hollan per latitude); Zooniverse app (only some project types); SunSketcher 2024 (~40,000 phones timed Baily's beads); Unistellar (telescope-based) | GLOBE at Night is the natural fit for a field app | globeatnight.org/resources; science.nasa.gov |

## 4. Platform features

| Feature | Who has it | How good | Source |
|---|---|---|---|
| Home-screen widgets | PhotoPills (iOS: Sun/Moon, Night = Milky Way times, Plans; Android: sunrise/set, golden/blue hour, astro twilight, moonrise/set, phase; all offline); Night Sky (multi-size; flyovers, conditions, favourites; interactive on macOS); Sun Seeker; MoonPane (Android); AstroClock (F-Droid, open source) | Offline widgets are the standard to meet | photopills.com widgets video; Night Sky listing; f-droid de.goraran.astroclock |
| Watch | Night Sky on Apple Watch (raise wrist to identify, crown scrubs time, Red Vision, planet or light-pollution complication). Wear OS: almost nothing; StarHalo watch face (sky map + 1 complication, API 34+, UNVERIFIED) | Wear OS is an open gap | Night Sky listing; similarweb StarHalo |
| Tablet / desktop | SkySafari 8 Pro on iPad and Apple-silicon Mac; Night Sky Mac synced with iOS; Stellarium desktop (free) separate from Mobile (no sync; user complaint about 3 devices not syncing) | Sync across own devices is a common wish | SkySafari 8 listing; Stellarium Mobile reviews |
| Cloud sync of logs, lists, sites | SkySafari LiveSky: observations, sessions, lists, equipment, sites, FOV, settings; web access at LiveSky.com; one user reported Android tablet data not syncing | Best in class, with reliability complaints | SkySafari 7 Pro listing; skysafari LiveSky features page |
| Observing log | Stellarium Web (free account log book); SkySafari; many standalone logbook apps | Common | stellarium.com/products |
| Share a live view | SkySafari SkyCast: share-sheet link; recipients' apps open with arrows to your object; also reaches SkySafari Web users. OneSky: shows how many users observe each object. SkySafari 8 adds live astrophoto viewing via SkyCast | Unique and well liked | userguide.skysafariastronomy.com social-stargazing-help |
| Deep links / URL state | The Photographer's Ephemeris documents URL parameters (location, date). Stellarium Web: no documented URL parameters found (2020 thread: not possible). WorldWide Telescope documents view URLs | Few sky apps do it; TPE is the model | photoephemeris.com tpe-url-parameters; docs.worldwidetelescope.org |
| Calendar export (.ics) | Heavens-Above (add pass to calendar); in-the-sky.org yearly iCal (`newscalyear_ical.php?year=YYYY&maxdiff=7`, now behind a bot check for scripts); Sky & Telescope `?ical=1`; lkorth/space-calendar (open-source ICS feed) | Few apps export their own computed events | in-the-sky.org/newscal.php; github lkorth/space-calendar |
| Reminders / notifications | Sky Tonight (any time/date), Find Starlink (30 min before), Night Sky (favourite object rising), aurora apps | Common | listings |
| TV / casting | Night Sky on Apple TV (tvOS 14/15+); nothing found for Chromecast or Android TV | Gap on Android | Night Sky listing |
| Android Auto, multi-window, foldables | Nothing sky-specific found | Not a differentiator | - |
| Telescope-camera integration | SkySafari 8: AstroBin/FITS image import with plate solving onto the chart | Pro feature | SkySafari 8 listing |

---

## 5. Data sources: terms and status (new or changed since the repo note)

| Source | Gives | Checked 2026-12-18 | Auth | Terms | Verdict for a free open app |
|---|---|---|---|---|---|
| 7Timer ASTRO | 3-hourly cloud, **seeing**, **transparency**, lifted index, wind, RH, 72 h | **OK** 1.0 s. `https://www.7timer.info/bin/api.pl?lon=..&lat=..&product=astro&output=json` 302-redirects to `/bin/astro.php?...` (follow redirects) | none | No official licence text found (UNVERIFIED); widely used by open-source tools (pyastroweatherio, Perl Weather::Astro7Timer). One directory calls it deprecated, but it answered today | Use as optional seeing/transparency; corrects the repo note's "no source offers seeing". Coarse (GFS-based) |
| Open-Meteo | hourly low/mid/high cloud, visibility | **OK** 0.19 s (the earlier note had timeouts) | none | CC-BY 4.0, non-commercial free tier (repo note) | Primary cloud source |
| MET Norway Locationforecast | cloud | **OK** 1.3 s with identifying User-Agent | none | CC-BY 4.0 (repo note) | Fallback |
| meteoblue | astronomy seeing (web) | not called | free key for non-commercial (5,000 calls included, key valid 1 year, renewable) | non-commercial = no direct or indirect income; seeing in free API UNVERIFIED | Ask before relying on it |
| Astrospheric | seeing, transparency, smoke | not called | Pro subscription | personal projects only; public apps must email developer@astrospheric.com; transparency 5 credits/call, 100 credits/day | Not usable without agreement |
| RainViewer | radar tiles | not called | none | personal/educational only, attribution; since 2026-01-01 no satellite IR, no nowcast, max zoom 7 | Low value at night (no IR cloud) |
| NOAA SWPC | Kp observed + forecast, 3-day text forecast, OVATION | **OK**: `products/noaa-planetary-k-index-forecast.json` 0.37 s; `text/3-day-forecast.txt` 0.16 s; OVATION 0.42 s / 919 KB | none | US public domain | Use |
| CelesTrak SupGP Starlink | SpaceX-derived elements incl. pre-launch | **OK** `sup-gp.php?FILE=starlink&FORMAT=json` 1.1 s / 5.1 MB | none | CelesTrak usage policy; limits enforced on Starlink list; one download per update | Use only if adding Starlink; cache hard |
| COBS | comet list, observations, magnitudes | **OK** `https://cobs.si/api/comet_list.api?cur-mag=12` 2.4 s | none | free; cite COBS | Use for "comets visible now" with real magnitudes |
| AAVSO VSP | variable-star comparison charts + photometry JSON | **OK** `https://app.aavso.org/vsp/api/chart/?star=SS+Cyg&fov=60&maglimit=12&format=json` 1.8 s | none | AAVSO data policy (not re-read; cite AAVSO) | Use; unlike VSX, not bot-blocked today |
| AAVSO Alert Notices | novae, campaigns | page `aavso.org/aavso-alert-notices` 404 today | - | - | UNVERIFIED; find new URL |
| TNS | transients | homepage 200 | bot account + key (UNVERIFIED) | restrictive (repo note) | Skip |
| IMO meteor calendar | ZHR, radiant, drift tables, live ZHR | `imo.net/resources/calendar/` and `/calendar/2026` return **404** today (site restructured); PDFs for older years exist | none | copyright IMO; no open licence found | Bundle a curated table of major showers with radiant drift; cite IMO |
| in-the-sky.org | event iCal | yearly iCal link found on page; direct fetch now returns a bot check (Anubis) | none | site terms not read | Do not depend on; generate .ics in-app |
| lightpollutionmap.info | VIIRS, World Atlas, SQM points; raster query API | help page OK | API key by email to the maintainer | World Atlas 2015 data CC BY-NC 4.0; VIIRS VNP46A4 CC0; base maps Microsoft (own terms) | Ask maintainer; or bundle VIIRS (CC0) |
| Lorenz Light Pollution Atlas 2025 | world and regional PNG maps of artificial zenith brightness | **OK** pages and PNG links | none | no licence stated on page (UNVERIFIED); contact dlorenz@wisc.edu | Ask before bundling |
| Falchi 2016 World Atlas | artificial sky brightness raster | not fetched | none | CC BY-NC 4.0 (dataset record) | Non-commercial only; fine for a free app with attribution, but not for any paid build |
| NOAA WMM2025 | declination coefficients | NCEI page OK | none | "free and publicly available" | Bundle (5 KB) or use Android `GeomagneticField` |
| GLOBE at Night | report form, magnitude charts, data | site 301 (redirect) | none | no explicit open licence found | Link out to its report page; bundle no data |

---

## 6. Few apps do this well (opportunities)

1. **Fixing true north from the Sun or a star instead of the magnetometer.** Only PhotoPills (visual calibration of the
   AR view to the real Sun/Moon/Milky Way) and research apps such as Sunpass (0.5 deg typical, 0.06 deg with a jig) do
   it. Every mainstream sky app trusts the magnetometer ("a few degrees"). Sources: photopills.com night-ar;
   pubmed 35201021.
2. **No-magnetometer fallback.** Sky Map and Star Walk simply fail on such phones; nobody uses the game rotation vector
   plus a one-tap "this is the Sun / Polaris" alignment. Source: Google Sky Map group; Android position-sensor docs.
3. **True red that survives everything** (photos, keyboards, system bars, OS dark mode). SkySafari is the reference and
   still regressed in 8. Sources: SkySafari community threads.
4. **Telling the user how good the pointing is right now** (heading accuracy, magnetic interference warning,
   declination applied). Rare. Sources: sterngucker.de; viewpoint FAQ.
5. **Offline site maps together with the sky.** Sky apps lack them; TPE has offline tiles; Sun Surveyor's map needs
   network. Source: TPE and Sun Surveyor listings.
6. **Seeing/transparency with honest caveats.** Clear Outside refuses to show seeing; Astrospheric's API is closed;
   7Timer is open but coarse. Sources: Clear Outside developer reply; astrospheric api_info.
7. **Haptic pointing and spoken alt/az readouts.** No mainstream app; Android has no sky app with voice control at all.
   Sources: SkySafari (iOS-only voice); n b ra.
8. **Screen-reader-friendly sky data.** SkySafari on iOS is the only one praised; Stellarium fails by design. Sources:
   AppleVis; Stellarium group.
9. **Wear OS.** Night Sky shows what a watch can do (raise to identify, crown = time); Wear OS has nothing comparable.
   Source: Night Sky listing.
10. **Deep links that restore a full view (place, date, direction, object).** TPE documents its URL scheme; SkySafari
    SkyCast shares live views; Stellarium Web has none documented. Sources: photoephemeris.com; SkySafari guide.
11. **Exporting the app's own computed events to .ics.** Heavens-Above does it for passes; most others only notify.
12. **Light-pollution and sky-quality honesty.** Lorenz's warning that atlas colours are zenith brightness, not Bortle,
    is ignored by most apps. Source: djlorenz.github.io.
13. **Colour-blind and tactile output.** None found in any sky app.

---

## 7. Most useful for a field archaeoastronomer (ranked)

1. Sun/star sighting to fix true north and measure azimuths (Sunpass shows 0.5 deg is achievable with a phone camera;
   magnetometers give a few degrees). Show the error estimate.
2. Explicit declination display and WMM2025 offline (Android `GeomagneticField` or bundled 5 KB coefficients), with a
   warning near cars, metal and rock with high magnetite.
3. No-magnetometer mode: gyroscope-only orientation plus one-tap alignment on the Sun, Moon or a bright star.
4. True red mode across every screen, photos suppressed or red-mapped, immersive full screen so system bars vanish, no
   system keyboard at night, in-app dimming below the OS minimum, keep-awake.
5. Offline site packs: map tiles + DEM horizon + KML/KMZ import/export of site lists, plus manual coordinates when GPS
   is absent.
6. Offline home-screen widget like PhotoPills: tonight's twilight times, Moon rise/set/phase, next solstice or lunar
   standstill event for the saved site.
7. Cloud cover (Open-Meteo, MET Norway) with optional 7Timer seeing/transparency, plus Kp/OVATION; all cached for
   offline use and clearly time-stamped.
8. .ics export of computed site events (sunrise on solstice at site X, major lunar standstill moonrise) and shareable
   deep links that restore site + date + direction.
9. Spoken readouts and haptics for hands-busy use ("azimuth 117.4, altitude 1.2"; buzz when on target), using Android
   offline TTS.
10. Accessibility basics: TalkBack labels on every control, colour-blind-safe overlays, printable/SVG charts; a GLOBE
    at Night link for sky-brightness reporting.

---

## Sources

Night and field use
- https://userguide.skysafariastronomy.com/app-specific/night-vision-help
- https://userguide.skysafariastronomy.com/app-specific/settings-help/display-options-help/appearance-and-behavior-help
- https://support.simulationcurriculum.com/hc/en-us/community/posts/39531799783063/comments/42846082680087 (SkySafari 7 Android dark-mode report; thread list in search, exact post UNVERIFIED)
- https://www.space.com/stargazing/skywatching-kit/red-light-white-light-how-to-preserve-your-night-vision-while-using-stargazing-apps
- https://ssr.app.astrobin.com/forum/topic/74947/how-to-create-a-red-screen-on-android-tablet
- https://f-droid.org/wiki/page/com.jmstudios.redmoon
- https://skyandtelescope.org/stargazing-and-observing/stargazers-corner/red-light-filter-for-iphone/
- https://www.universetoday.com/103169/new-android-app-makes-it-easier-to-use-your-phone-while-stargazing/
- https://stellarium.com/products/
- https://www.sterngucker.de/en/astronomy-app/
- https://apps.apple.com/us/app/the-photographers-ephemeris/id366195670
- https://apps.apple.com/us/app/sun-surveyor-lite/id552754407
- https://www.photopills.com/user-guide/night/night-ar
- https://photopills.com/videos/how-enable-and-use-photopills-widgets
- https://support.fifthstarlabs.com/article/4-objects-are-not-lining-up-with-their-true-positions-in-the-sky
- https://starwalk.space/en/tutorials/fix-sky-displacement-tutorial
- https://marcosbarbero.github.io/viewpoint-docs/faq/
- https://groups.google.com/g/google-sky-map/c/IAjKD--SPe0
- https://developer.android.com/develop/sensors-and-location/sensors/sensors_position
- https://www.ncei.noaa.gov/products/world-magnetic-model
- https://www.pubmed.gov/35201021/ and https://opg.optica.org/ao/upcoming_pdf.cfm?id=450501 (Sunpass)
- https://apps.apple.com/us/app/id509901059 (Solar Compass)
- https://www.producthunt.com/products/n-b-ra ; https://www.hackster.io/tristan-graham/astra-autonomous-stellar-transit-reconnaissance-assistant-fb0354
- https://www.space.com/40998-personal-astronomer-smartphone-mobile-apps.html

Accessibility
- https://applevis.com/apps/ios/reference/skysafari-7-pro
- https://groups.google.com/g/stellarium/c/QijNK3m7yCw
- https://www.apkmirror.com/apk/noctua-software/stellarium-mobile-star-map/stellarium-mobile-star-map-1-15-3-release/
- https://news.uq.edu.au/node/122909 (Astreos)
- https://www.ncl.ac.uk/press/articles/latest/2021/11/audiouniversetourofthesolarsystem
- https://eos.org/articles/making-an-eclipse-an-inclusive-multisensory-experience
- https://astronify.readthedocs.io/ ; https://ascl.net/2408.005
- https://chandra.si.edu/tactile/ministar.html ; https://www.pathstoliteracy.org/resource/star-coin-project-making-astronomy-accessible/
- https://mk.bcgsc.ca/colorblind/palettes.mhtml ; https://www.esri.com/about/newsroom/arcuser/design-your-maps-for-color-blind-readability
- https://api.kde.org/kstars/html/classPrintingWizard.html ; https://github.com/dcf21/star-charter

Live data
- https://heavens-above.com/Mobile.aspx ; https://en.wikipedia.org/wiki/Heavens-Above
- https://apps.apple.com/app/id1501517711 (Find Starlink)
- https://celestrak.org/NORAD/elements/supplemental/ ; https://www.celestrak.org/usage-policy.php
- https://auroraforecast.me/guides/best-aurora-app (vendor-written)
- https://www.imo.net/perseids-2011/ (live ZHR graph description); https://www.imo.net/files/meteor-shower/cal2012.pdf
- https://cobs.si/help/cobs_api/comet_list_api ; https://cobs.si/help/cobs_api/observation_list_api
- https://app.aavso.org/vsp/api/chart/
- https://occultations.org/observing/software/ow/ ; https://occultations.org/publications/rasc/2026/2026iotapredictions.pdf
- https://apps.apple.com/us/app/clear-outside/id921555752
- https://www.astrospheric.com/dynamiccontent/api_info.php
- https://content.meteoblue.com/en/business-solutions/weather-apis/free-weather-api ; https://content.meteoblue.com/en/about-us/legal/commercial-non-commercial-use
- https://www.7timer.info/ (live call above); https://github.com/afxefx/pyastroweatherio
- https://rainviewer.com/api/transition-faq.html
- https://www.lightpollutionmap.info/help.html ; https://djlorenz.github.io/astronomy/lp/ ; https://b2find.eudat.eu/dataset/df8cd562-df6a-51bf-ad64-7421cf8c8623 (Falchi CC BY-NC)
- https://darkskymeter.com/apps.html ; https://www.ncbi.nlm.nih.gov/pmc/articles/PMC3655480/ ; https://github.com/jeqcho/Light-Pollution-Meter
- https://globeatnight.org/resources ; https://amper.ped.muni.cz/jenik/astro/maps/GaN/
- https://science.nasa.gov/citizen-science/eclipse-megamovie-2024 ; https://blog.zooniverse.org/2020/11/06/zooniverse-mobile-app-release-v2-8-2/

Platform
- https://apps.apple.com/app/id475772902 (Night Sky: watch, widgets, Apple TV)
- https://apps.apple.com/app/id1570594940 (Sky Tonight)
- https://apps.apple.com/app/id1567658979 (SkySafari 7 Pro, LiveSky); https://apps.apple.com/us/app/-/id6752672420 (SkySafari 8 Pro)
- https://userguide.skysafariastronomy.com/app-specific/social-stargazing-help (SkyCast, OneSky)
- https://photoephemeris.com/en-GB/help/general/tpe-url-parameters
- https://docs.worldwidetelescope.org/data-guide/1/data-file-formats/sharing-views
- https://in-the-sky.org/newscal.php ; https://github.com/lkorth/space-calendar
- https://play.google.com/store/apps/details?id=app.moonpane ; https://f-droid.org/en/packages/de.goraran.astroclock/
- https://android-developers.googleblog.com/2025/08/building-complication-data-sources-wear-os.html
