# What users ask for in sky apps (survey of wishes and frustrations)

Prepared 2026-12-17 for AstroTool (a phone-first sky app; main user is an archaeoastronomer).
This file covers **demand**: what people ask for, how often, and whether anyone meets it.
Other survey files cover what existing apps already do.

## How this was gathered, and its limits

- **Mined directly (good signal):** Stellarium desktop GitHub issues (keyword searches, sorted by comments) and all ~1,030 Stellarium GitHub Discussions (titles, plus bodies of the relevant ones); Stellarium Web Engine issues; Sky Map for Android (`sky-map-team/stardroid`) issues, which is the best open tracker for a *phone* sky app; KStars and Cartes du Ciel wishlists (little of use: almost all telescope or imaging requests).
- **App store reviews:** read through justuseapp.com review pages (about 20 to 24 reviews each) for Stellarium Mobile Plus, Sky Guide, Star Walk, Sky Tonight, SkySafari, SkyView Lite and PhotoPills. Search-engine summaries of App Store reviews were also used for Star Walk 2, SkyView and Night Sky. Google Play review pages were not loaded. Sun Surveyor's page had no review text.
- **Forums:** Cloudy Nights and Stargazers Lounge both return HTTP 403 to the fetch tool, so their content here comes from **search-engine summaries of the threads**, not from reading them. The thread URLs are listed so someone can check them by hand.
- **Not reached:** Reddit is blocked to these tools (both search and fetch), so **no Reddit thread was read**. Wishes typical of r/AskHistorians or r/archaeology ("what did the sky look like when...") show up only through Stellarium discussions and blogs.
- The shared web-search budget ran out partway through. Lunar-standstill community demand, PeakFinder/terrain-horizon apps, and instructor wish lists could not be searched further. Items marked **(unconfirmed)** rest on a single weak source or on inference.
- "Freq" means the number of **distinct sources** in which I saw the wish (an issue, a thread, a review page, a blog). It is a rough count, not a statistic. Store-review counts are small samples.

Gap scale: **None** = no app found that meets it; **Few** = only desktop/expert tools or one niche app; **Some** = a few mainstream apps; **Many** = common.

Fit = how well the wish suits an expert using a phone in the field (High / Med / Low).

---

## 1. Ranked wish table

Ranking weighs how often a wish appears, how strongly it is felt, how poorly it is met, and how well it suits AstroTool's main user. Frequency alone would put satellites and ads near the top; they are lower here because they fit the expert user less.

| # | Wish (one line) | Freq | Who meets it now | Gap | Fit | Example sources |
|---|---|---|---|---|---|---|
| 1 | **Steady pointing you can trust:** smooth out jitter, correct drift, sync on a known star or the Sun, explain calibration, warn about magnetic cases and metal | 14+ | SkEye and AstroHopper (manual star align); most AR apps only offer a figure-8 calibration | Some (smoothing and sighting-based correction are rare) | High | Sky Map #1001, #963, #533, #19; Stellarium disc #5073; CN compass threads 297747, 642224, 880197; reviews of Star Walk, SkyView Lite, Sky Guide, Sky Tonight, SkySafari |
| 2 | **Real horizon for a site** (terrain from elevation data, a traced or photographed skyline, or a typed profile) that **changes rise/set times and azimuths** | 15+ | Stellarium desktop (polygonal/panorama landscapes, built by hand); SkySafari (imports a horizon); Observer Pro (camera trace, iOS); Cartes du Ciel and NINA (horizon files); TPE (one elevation per direction); HeyWhatsThat (web profile only) | Few on a phone, **none on a phone with past dates** | High | Stellarium disc #3574 (PeakFinder-style horizon), #4422 (camera as landscape), #3279, #3892, #1207; issues #697, #740, #4810; CN 1005210 (2026 horizon-trace prototype), 726640, 672629, 827652, 684747, 703079, 666397; Sky Map #466; proyectotarha.org; sherrytowers.com |
| 3 | **Rise/set azimuth and declination for a given site, past date and horizon altitude**, without going through a script | 9 | Stellarium desktop (by hand, with ArchaeoLines); skyscapeR (R package); Horizon (Windows); USNO calculator (recent dates, flat horizon only) | Few; **none on a phone** | High (core task) | Stellarium #4488 (Giza solstice azimuth), #4489 (Thuban), disc #3554, #3571 (solstice sunrise century by century), #4017 (Silbury Hill), #5017 (8000 BCE solstice); sherrytowers.com; skyscapeR docs |
| 4 | **Deep-time accuracy that is stated and citeable:** which ephemeris and ΔT model, the valid date range, an uncertainty shown next to results | 9 | Stellarium desktop (DE440/441 optional; User Guide Appendix F); JPL Horizons | Few; mobile apps say nothing | High | Stellarium #4670 (ΔT outside 3000 BC–1620 wrong), disc #2338, #4295 (citeable moon phases, 3rd c. BCE), #5017 (VSOP87 drifts before −4000), #4488, #4489, #4187; Zotti 2016 note that older Stellarium was not for historical work |
| 5 | **Clear ancient-date handling:** Julian vs Gregorian (proleptic), BCE vs astronomical year numbering, date shown in the right calendar | 7 | Stellarium (Julian before 1582, with a calendars plugin); most apps silent | Some, but often confusing | High | Stellarium disc #3911, #4017 (a 16° "error" that is probably date-convention confusion), issue #2165 (BC years bug, macOS), #2028; Stellarium Web #47 (year stepping before 1883); disc #1666 (Babylonian calendar) |
| 6 | **Night mode that really protects dark adaptation:** dims below the system minimum, never raises brightness, every panel and card follows it, red text still readable | 9 | SkySafari, Sky Guide, Star Walk (red mode); few go below the system brightness floor | Some (red mode is common; done well is rare) | High | Sky Map #515 (red mode raises brightness), #643 (cards ignore night mode); CN 449649, 660843, 489367, 577682, 510111; SGL (red text hard to read in SkEye); Star Walk reviews (red labels dim) |
| 7 | **Desktop-grade depth on the phone:** archaeoastronomy tools (lines, ephemeris choice, custom landscapes, ephemeris tables) that desktop Stellarium has and Stellarium Mobile lacks | 8 | Desktop Stellarium has it; Stellarium Mobile is a separate code base without it | **None** for archaeoastronomy on a phone | High | Stellarium disc #5141 (Android port), #3957, #2831, #3252, #3952; Stellarium Mobile reviews (missing PC features, ephemeris tracking); CN "planetarium for desktop and mobile" 1000182 |
| 8 | **Heliacal rising/setting dates with a stated visibility model** (arcus visionis or Schaefer-style extinction), for stars and planets, at a site and epoch | 6 | Stellarium Observability plugin (desktop; users find its two dates confusing); Swiss Ephemeris routines (developers only); IMCCE web page (Sirius only, narrow area); Alcyone PLSV (desktop) | Few; none on a phone found (an iOS "Heliacal Rise" beta is **unconfirmed**) | High | Stellarium #3092, #3724, #1088 (step to sunrise each day to watch risings); proyectotarha.org; IMCCE Promenade; Swiss Ephemeris swehel.c |
| 9 | **Lunar standstill lines, lunar nodes and lunistice markers,** including topocentric parallax at transit vs at the horizon | 5 | Stellarium ArchaeoLines (desktop); Espenak tables | Few; none on a phone | High | Stellarium #3672 (nodes and lunistices), disc #3331 (topocentric standstill lines), #4187 (standstill mismatch vs Espenak), disc #1917 (node marks in the Moon's orbit) |
| 10 | **Jump to events and step the clock sensibly:** next solstice, equinox or standstill; same event each day or year (e.g. sunrise) so risings can be compared; small fine steps | 6 | Stellarium (partial, keyboard shortcuts); Sky Guide and Star Walk have awkward time controls | Some | High | Stellarium #1394 (jump to next solstice/equinox), #1088 (sunrise each day); disc #3571; CN snippet (hard to change time in small steps); Sky Guide review (advancing the clock is awkward); Star Walk review (cannot use the compass and change time together) |
| 11 | **Field measurement:** point the phone at a horizon feature or structure, record azimuth and altitude with a photo, correct for magnetic declination, check against a Sun sighting | 6 | FieldMove Clino and other geology apps (no sky); Observer Pro (horizon trace); Sun Surveyor (magnetic correction); research prototype reached 0.06° after calibration | Few; none tied to past skies | High | Reijs "skyline azimuth and altitude tools" slides; proyectotarha (declination about 5° W in the Canaries); CN compass threads (13° default offset confusion); Stellarium #2672, disc #2670 (compass heading of the crosshair), disc #2974 (angle measure hard to place) |
| 12 | **Align a landmark with a sky event:** pick a camera spot and a target on a map; show when the Sun, Moon or a star sits on it | 4 | TPE (Geodetics), PhotoPills, Sun Surveyor (present-day dates, photo-oriented) | Some for photographers; **none for past epochs** | High | Stellarium disc #2003 (align objects with landscape), #3554; TPE elevation-at-horizon help page; PhotoPills reviews (pin workflow gaps) |
| 13 | **Saved sites, typed coordinates, offline use** (no GPS, no network in the field) | 6 | SkySafari, Stellarium (location lists); some apps lock offline use behind a subscription | Some | High | Sky Map #404 (switch quickly between 3–5 saved spots), #946; Stellarium disc #3279 (load site from one file); PhotoPills review (typed coordinates get overwritten by GPS); Star Walk reviews (offline needs a subscription); Stellarium Web #42 |
| 14 | **Uncluttered, readable interface:** turn off tips, sounds and intros; font size; labels that stay readable; a quick way back to "now, overhead" | 9 | Varies; SkySafari criticised as cluttered, PhotoPills as confusing | Some | High | SkySafari reviews (3 say cluttered/overwhelming; no quick re-centre); PhotoPills reviews (4 say confusing; unlabelled icons); Sky Map #494 (font size); Star Walk reviews (tiny grey labels, slow intro); Sky Guide review (search lock lost on touch); SkyView review (cannot turn off music) |
| 15 | **Lists, logs and sharing:** target lists, observation log, export/import, sync between devices; share a view as a link or image with its date, place and settings | 9 | SkySafari (lists, logs, sharing); Stellarium (observing lists, desktop) | Some | Med–High (useful for papers and teaching) | CN 984171, 966383 (SkySafari lists praised; Stellarium lists need JSON); Observer Pro review (sync iPad to iPhone); SkySafari review (import/export with desktop); Stellarium #976, #2232, #3165, #3256, #3705, disc #3094 (SVG export); Stellarium Web #233, #60 (share view as URL) |
| 16 | **Sky cultures and historical star names** (non-Western asterisms, lunar mansions, native names), accurate and sourced | 10 | Stellarium (desktop best; mobile partial) | Some | Med–High | Stellarium #4197, #1646 (Almagest culture incomplete), #437 (Vedic nakshatra longitudes), #3872, #4789, disc #1964, #2212, #4977 (Maya), #5005 (Māori), #4840 (Tithi), #5232 |
| 17 | **Camera AR overlay** (sky drawn over the live camera), and use of the camera image as the horizon | 6 | Many mainstream apps (SkyView, Star Walk 2, Sky Guide, Night Sky); not Stellarium Mobile | Many (but not combined with past dates or measured horizons) | Med–High | Stellarium Mobile reviews (3 expected a camera overlay); Sky Map #463, #140; Stellarium disc #4422 |
| 18 | **Horizon dip from observer height** (hilltop, tower, ship): lower horizon, earlier sunrise | 3 | TPE (partial); Stellarium does not apply it to landscapes | Few | Med (hilltop sites) | Stellarium #740, #4810; TPE help |
| 19 | **"What's visible tonight" that respects the local horizon and obstructions** | 5 | Cartes du Ciel, SkyTools, NINA (desktop, with a horizon file); most phone apps use a flat horizon | Few on a phone | Med | Stellarium disc #2311; CN 726640, 703079; Stellarium Mobile reviews (2 want a best-tonight view); Sky Tonight review (nebulae missing from the list) |
| 20 | **Historical eclipses** (local circumstances, magnitude, lists by site) | 5 | Stellarium (desktop); Espenak/NASA tables | Some | Med | Stellarium disc #217, #3637, #2370, #3520, #2584; proyectotarha (the 1478 eclipse) |
| 21 | **Grids and coordinates of a chosen epoch** (ecliptic or equatorial of date; a fixed-epoch sidereal grid) | 4 | Stellarium (of date and J2000 only) | Few | Med | Stellarium #1369, #4892, #1518, disc #2976 |
| 22 | **Light on structures:** Sun shadows and light beams on a 3D model or a doorway at a given date | 4 | Stellarium Scenery3D (desktop; importing OBJ files is hard); Sun Surveyor (present-day shadows); ArchaeoAR (iOS, book-tied, no reviews) | Few | Med (heavy for a phone) | Zotti papers; Google Groups (architect cannot import OBJ); ArchaeoAR listing; proyectotarha |
| 23 | **Object info cards and history** (what it is, why it matters, links out), including in night mode | 5 | Sky Guide, SkySafari, Star Walk | Many | Med | Sky Map #553, #645, #594, #641; Sky Guide review (no star history); SkyView review (no Wikipedia link) |
| 24 | **Alerts for events** (ISS, conjunctions, risings) | 7 | Many (Sky Guide, SkyView, Star Walk, AstraView) | Many | Low–Med | Stellarium Mobile reviews (2); Sky Guide reviews (ISS timing, Iridium); Sky Map #478, #318, #18 |
| 25 | **Satellites** (ISS, Hubble, naked-eye lists) | 7 | Many | Many | Low | Sky Map #478, #318, #18, #1210; Sky Guide and Sky Tonight reviews |
| 26 | **Other vantage points** (surface of Mars or the Moon; Earth from elsewhere) | 3 | Stellarium desktop, SkySafari | Some | Low | Stellarium disc #4932; SkyView and Sky Guide reviews |

### Wishes that few or no apps meet (the opportunity list)

Combining a High fit with a Gap of None or Few gives this short list. It is where AstroTool can stand apart:

1. A measured horizon (from elevation data, a camera trace or a typed table) applied to **past** skies on a **phone** (#2, #3, #18).
2. Rise/set azimuth and declination answers on site, with the stated ephemeris, ΔT and uncertainty (#3, #4).
3. Archaeoastronomy reference lines on a phone: solstices, equinoxes, cross-quarters, lunar standstills with topocentric handling, nodes (#7, #9).
4. Heliacal rising and setting with a stated visibility model (#8).
5. Stepping by event, and the same event day after day or year after year (#10).
6. Field measurement tied to the sky: sight a feature, record azimuth/altitude and a photo, correct with a Sun sighting rather than trusting the compass (#1, #11).
7. "When does it sit on that landmark?" for a past epoch (#12).
8. Unambiguous calendar handling for ancient dates (#5).

---

## 2. Recurring frustrations (UX lessons)

Each line: the frustration, where it shows up, and the lesson for AstroTool.

1. **Compass error and drift.** This is the most common complaint about AR sky apps. Phone compasses are only specified to about ±10°. Magnetic cases, metal mounts and power lines add more error. Calibration "does not stick". Users on Cloudy Nights re-align on a bright star in each new area of sky. Sources: CN 297747, 642224, 880197, 849553; SkyView Lite (calibration unreliable, magnetic cases), Star Walk (heading wrong), Sky Guide (180° flip; case offset), Sky Tonight (calibration hard), SkySafari (overlay misaligned). *Lesson:* show how good the heading is; offer a one-tap "this is the Sun / that star" correction; warn about cases and metal; let the user keep a manual offset.
2. **Jitter.** Raw sensor noise makes labels unreadable when you hold the phone still. Sources: Sky Map #1001, #963, #533; Stellarium disc #5073 (a port developer asking how to avoid drift without lag). *Lesson:* add a smoothing level setting, plus a dead-band that ignores tiny movements.
3. **True vs magnetic north confusion.** Apps quietly apply declination, and users see a 13° "error". Sources: CN compass threads; proyectotarha. *Lesson:* say which north is in use, and show the declination applied.
4. **Ads, paywalls and subscriptions,** especially when features people already paid for move behind a subscription. Also intrusive audio promotions. Sources: Star Walk reviews (4 about subscriptions, 4 about ads, 6 about removed features); Night Sky (one-time purchase turned into a subscription; ads every few seconds); Sky Tonight (ads; tracking); SkyView Lite (3 about paywalls; a promo covers the Moon view); SGL (Stellarium Mobile nags for purchases); SkySafari (confusing editions, price). *Lesson:* AstroTool's lack of ads is a real advantage worth keeping.
5. **Cluttered or confusing interface,** with pop-up tips, unlabelled icons, controls that are hard to find again, sounds you cannot turn off and slow intros. Sources: SkySafari reviews (3), PhotoPills reviews (4 confusing; 3 forget how to do things; 2 unlabelled icons), Star Walk (slow intro), SkyView (music). *Lesson:* label the icons; keep expert panels one tap away but out of the sky.
6. **Night mode done badly:** it raises brightness, info cards stay white, red text is too dim to read, and LCD screens leak light. Sources: Sky Map #515, #643; CN night-vision threads (dim below the system floor; AMOLED black helps); SGL (SkEye night text). *Lesson:* use pure black backgrounds, an in-app dimmer below the system minimum, one switch that covers every screen, and larger text in red mode.
7. **Portrait vs landscape problems and missing rotation lock.** Panels fit one orientation but not the other. Some users want the screen to rest on a table, a 90° or mirrored view for a mount, or a fixed orientation while the phone tilts. Sources: Sky Map #641 (cards mismatched in landscape); SkEye Google Group (tablet flipped; the developer notes rotation features need a locked orientation); SkySafari settings (an auto-rotate switch that overrides the iPad lock); GoSkyWatch review (rest on a table); Sky Guide review (90° or mirrored view); CN (landscape with a 20° field to absorb compass error). *Lesson:* add an in-app orientation lock, compact landscape layout and a flat-on-table mode. This matches what the owner asked for.
8. **Mode switching friction.** Users cannot use the compass and change time at once. A touch drops the search lock. There is no quick jump back to the live overhead sky. Auto and manual modes behave differently. Sources: Star Walk review; Sky Guide review; SkySafari review (no re-centre to zenith); Sky Map #594. *Lesson:* make modes explicit and lockable (live / table / sky-only / auto), keep time travel available in every mode, and provide a single "back to now and live" button.
9. **Wrong or unclear results for past dates.** Users find azimuth differences against published tables, sunrise points far off in 3500 BC, and the Sun leaving the solstice line in 8000 BCE. The cause is usually ephemeris range, ΔT or calendar convention, and the app does not explain it. Sources: Stellarium #4488, #4489, #4187, disc #4017, #5017, #4670. *Lesson:* print the model, ΔT, calendar and valid range beside every past-date result, and warn outside the range.
10. **Battery and GPS drain,** from continuous GPS, background location and rendering. Sources: Stellarium Web #141; PhotoPills (widget heat); SkyView (location use in background); Sky Map #404 (GPS drains battery). *Lesson:* take one GPS fix, then stop; use saved sites; lower the frame rate when the view is still.
11. **Mobile is weaker than desktop.** "The phone version is missing what the PC version has" is a common complaint. Sources: Stellarium Mobile reviews; CN 1000182; Stellarium disc #3957, #5141. *Lesson:* expert depth on the phone is itself a selling point.
12. **Hard to place and measure precisely:** distant stars cannot be tapped, the angle tool is hard to pin down, and there is no crosshair heading readout. Sources: Sky Guide review; Stellarium disc #2974, #2670. *Lesson:* add a centre reticle with live azimuth/altitude and RA/Dec readouts, and snap to the nearest object.
13. **Horizon and zenith not marked clearly; too-bright Milky Way.** Sources: Star Walk reviews (2 each). *Lesson:* draw clear horizon, cardinal and altitude marks; let the user adjust the brightness of background layers.
14. **Location problems:** typed coordinates get overwritten by GPS; network location gives the VPN's location; there is no way to save sites. Sources: PhotoPills review; Stellarium disc #3279; Sky Map #404, #946. *Lesson:* let a typed site stay put until the user changes it.

---

## 3. Notes on fit for an expert phone user in the field

- The wishes with the strongest archaeoastronomy pull (#2 to #5, #8, #9, #11, #12) are now met almost only by **desktop** Stellarium (configured by hand), R or Python scripts, or Windows-only tools. Users in Stellarium discussions are often researchers who want to check published numbers (Magli, Belmonte, Ruggles). Their main need is **numbers they can cite** with the method stated, more than pretty pictures.
- Field reality: no network, sun glare by day, cold hands by night, and a compass that cannot be trusted near stone walls or vehicles. This argues for: offline data; a Sun-sighting or star-sighting heading correction; large touch targets; a table mode; and readouts that can be copied or exported into notes.
- Teaching: the sources found say little about what instructors lack. One paper says students rarely collect their own data, which suggests that an app able to **record** field measurements and replay the sky could help with teaching. This is inference **(unconfirmed)**.

---

## 4. Sources

### GitHub (read directly)
- Stellarium issues: https://github.com/Stellarium/stellarium/issues/4488, /4489, /3672, /740, /4810, /697, /3092, /3724, /1088, /1394, /1369, /4670, /4187, /976, /2232, /3165, /3256, /3705, /2165, /2028, /4892, /1518, /4197, /1646, /437, /2672
- Stellarium discussions: https://github.com/Stellarium/stellarium/discussions/3574, /3554, /3331, /4422, /3369, /3911, /5073, /4932, /3279, /4017, /3571, /2003, /5017, /4295, /5115, /5141, /3252, /3957, /2311, /2974, /2670, /1917, /2338, /1666, /3094, /217, /3637, /1964, /4977, /5005
- Stellarium Web Engine issues: https://github.com/Stellarium/stellarium-web-engine/issues/233, /60, /141, /47, /42, /81
- Sky Map (Android): https://github.com/sky-map-team/stardroid/issues/1001, /963, /533, /19, /641, /515, /643, /466, /404, /946, /494, /463, /140, /553, /594, /478, /318
- KStars wishlist (bugs.kde.org) and Cartes du Ciel Mantis: checked; nothing relevant to field or archaeoastronomy use.

### App reviews (aggregator pages, about 20 reviews each)
- Stellarium Mobile Plus: https://justuseapp.com/en/app/1458716890/stellarium-plus/reviews
- Sky Guide: https://justuseapp.com/en/app/576588894/sky-guide/reviews
- Star Walk: https://justuseapp.com/en/app/295430577/star-walk-find-stars-planets/reviews
- Sky Tonight: https://justuseapp.com/en/app/1570594940/sky-tonight-carte-du-ciel-ar/reviews
- SkySafari: https://justuseapp.com/en/app/1257281849/skysafari/reviews
- SkyView Lite: https://justuseapp.com/en/app/413936865/skyview-lite/reviews
- PhotoPills: https://justuseapp.com/en/app/596026805/photopills/reviews
- Star Walk 2, SkyView and Night Sky: search-engine summaries of App Store reviews and developer replies (https://apps.apple.com/app/id1112481571, https://apps.apple.com/app/id404990064, https://apps.apple.com/us/app/475772902). Treat these as weaker evidence.

### Forums (search-engine summaries only; pages returned 403)
- Cloudy Nights, compass and pointing: https://www.cloudynights.com/forums/topic/297747-compassgyro-accuracy-for-iphone-astronomy-apps/ ; https://www.cloudynights.com/topic/642224-real-compass-vs-phone-real-compass-is-bad/ ; https://cloudynights.com/topic/880197-astro-hopper-i-am-disappointed
- Cloudy Nights, horizons: https://www.cloudynights.com/forums/topic/1005210-feasibilityinterest-app-to-map-local-horizon-altaz-for-stellarium/ ; /726640-best-way-to-determine-what-to-view-in-a-backyard-with-obstructed-view/ ; /672629-sky-safari-building-your-own-panorama/ ; /827652-stellarium-creating-visual-dead-zones/ ; https://cloudynights.com/topic/684747-does-an-app-exist-to-create-visual-boundries-for-stellarium-etc ; https://www.cloudynights.com/topic/703079-software-that-gives-custom-rise-and-set-times/ ; https://cloudynights.com/topic/666397-superimpose-my-horizon-onto-planetarium-software
- Cloudy Nights, night vision: https://www.cloudynights.com/forums/topic/449649-smartphonetablet-apps-destroying-night-vision/ ; https://cloudynights.com/topic/660843-preserving-night-vision-with-a-phone-or-tablet ; https://www.cloudynights.com/forums/topic/489367-sky-safari-and-dark-adaptation/
- Cloudy Nights, software comparisons: https://www.cloudynights.com/forums/topic/984171-planetarium-softwarewhich-do-you-use-and-why/ ; /966383-best-virtual-planetarium-software/ ; /1000182-planetarium-software-that-supports-desktop-and-mobile/ ; SkySafari 7 thread /795080-skysafari-7-release/ (complaints about removed features and toolbar settings that do not save)
- Stargazers Lounge: https://stargazerslounge.com/topic/334668-best-telephone-app-for-astronomy/ ; https://stargazerslounge.com/topic/375162-stargazing-apps/ ; https://stargazerslounge.com/topic/430071-mobile-app-recommendations/
- SkEye Google Group (rotation and orientation lock): https://groups.google.com/g/skeye/c/a4KVYlOVnCs

### Archaeoastronomy practice and teaching
- Using Stellarium in archaeoastronomy (Canaries; panoramas, declination, heliacal): https://proyectotarha.org/en_GB/?p=1677
- Free tools compendium and flat-horizon limits: https://sherrytowers.com/?p=1418 ; https://sherrytowers.com/2014/04/13/archeoastronomy-where-on-horizon-do-stars-sun-moon-rise-and-set/
- skyscapeR (horizon profiles, magnetic declination): https://rdrr.io/cran/skyscapeR/f/vignettes/skyscapeR.Rmd
- Reijs, skyline azimuth/altitude tools: https://de.slideshare.net/vreijs1/skyline-azimuth-and-altitude-tools-for-archaeoastronomy
- Zotti 2016 (open-source virtual archaeoastronomy): https://zenodo.org/records/207260 ; Zotti et al. 2021, "The Simulated Sky": https://journal.equinoxpub.com/JSA/article/view/17822 ; https://arxiv.org/abs/2104.01019
- Teaching cultural astronomy to undergraduates: https://arxiv.org/abs/2009.01695 (abstract only)
- Heliacal tools: https://promenade.imcce.fr/en/pages6/724.html (Sirius only); Swiss Ephemeris swehel.c (derived from Reijs' ARCHAEOCOSMO)
- TPE elevation at horizon: https://photoephemeris.com/en/help/tpe-for-ios/elevation-at-horizon
- ArchaeoAR (iOS): https://apps.apple.com/au/app/archaeoar/id1487444444

### Not reached
- Reddit (r/Astronomy, r/telescopes, r/astrophotography, r/stellarium, r/AskAstronomy, r/archaeology, r/AskHistorians, r/Android): blocked to these tools. A manual pass over Reddit threads such as "app to see the sky in year X" is worth doing if time allows.
- Google Play reviews pages (not loaded); Stellarium Mobile's own feedback channel (none public found).
