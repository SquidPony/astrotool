# Feature gaps: what others have, what people want, what to build next

Written 2026-12-17, at version 1.22.0. It compares AstroTool with about 60 sky, field and archaeoastronomy
tools on phones, tablets, desktops and the web. The evidence is in `app-survey-2026-12/` (see its README).
Short names used below for the survey files:

- **[inv]** `astrotool-features.md`: what AstroTool has.
- **[mob]** `mobile-apps.md`: phone and tablet apps.
- **[desk]** `desktop-web.md`: desktop and web programs.
- **[arch]** `archaeo-tools.md`: archaeoastronomy and field-survey tools, and practitioners' needs.
- **[cult]** `cultural-teaching.md`: sky cultures, calendars, teaching, data licences.
- **[field]** `field-live-platform.md`: night and field use, live data, platform features.
- **[lock]** `landscape-locks.md`: landscape layout, orientation and mode locks, full screen.
- **[wish]** `user-wishes.md`: what users ask for and complain about.

Sizes: **S** = a day or two of work, **M** = about a week, **L** = several weeks or more.

Some research sources were blocked and the search budget ran out (see the README). Items the survey marks
unconfirmed are still unconfirmed here.

I checked the surprising gaps against the code. There is no keep-screen-on, no heading-quality signal and no
calendar export (.ics) anywhere in the code. There is one saved site (one Preferences key). No user-defined sky
lines exist. No Maya calendar exists. Compass calibration uses the Sun only. A sightline record has a `Note` field,
but no screen lets you edit it.

---

## 1. Where AstroTool stands

1. **No other phone app puts a real terrain horizon under a past sky.** Phone horizon tools work only for
   present-day dates (Observer Pro and AstraView on iOS, TPE, PeakFinder). Stellarium needs outside tools to
   build a horizon ([mob] §2.4, [desk] §2.3, [wish] #2).
2. **It states its deep-time accuracy, which no other program does.** It shows the ΔT model with its σ, has a
   date-reliability notice, and uses DE441-based corrections. "No program shows an uncertainty band" ([desk] §2.2,
   [mob] §2.3, [wish] #4).
3. **It is the only phone archaeoastronomy toolkit.** It has sightline-to-declination with error bars, standstill
   lines, a curvigram with a Monte Carlo test, Schaefer heliacal visibility and crescent criteria. Elsewhere these
   need desktop Stellarium plugins or R ([wish] #3, #7, #8; [desk] §3 "gaps nobody fills" 1–6).
4. **Its ancient-culture tools are ahead.** Stellarium dropped its Egyptian set as unreliable, and nobody else has
   the decans. AstroTool's MUL.APIN certainty tags (firm, probable, uncertain) go further than Stellarium or the
   IAU's encyclopaedia ([cult] §2.4, §5 #1 and #3).
5. **It suits field use.** It works offline and has no ads. It calibrates the compass on the Sun, which only
   PhotoPills also does. It has an "On a table" mode, which reviewers ask for and no other app has. It exports to
   KML, GeoJSON and CSV ([mob] §3 #1–2, [field] §6.1, [wish] frustration 4).

**Known weak spots** (from the surveys and the code): you cannot see how far to trust the compass. A sightline
records little about how it was measured. Only one site can be saved. There is no map. The night screen has no
dimmer and no keep-awake setting.

---

## 2. Others have, we don't

One line each: what it is · who has it · why it matters (or doesn't) for an archaeoastronomer in the field · size.

### Pointing and the compass
- Calibrate on a star, the Moon or a planet, not only the Sun · PhotoPills (Sun, Moon, Milky Way); Cloudy Nights users re-align on stars · night work has no Sun · **S** ([field] §1, [wish] frustration 1)
- Live heading quality and magnetic-interference warning · almost nobody · stone walls, cars and magnetic phone cases throw the compass off without warning · **S–M** ([field] §6.4, [arch] §3 #3)
- Gyro-only mode with a one-tap "this is the Sun / that star" alignment · Sun Seeker (gyro mode, set by hand) · for iron-rich ground and phones without a magnetometer · **M** ([field] §6.2, [lock] Sun Seeker)
- Adjustable smoothing and a dead band against jitter · asked for of Sky Map · AstroTool has fixed light smoothing; steadier labels help reading · **S** ([wish] frustration 2)

### Night and screen
- Keep the screen awake in the sky view · SkySafari "Prevent Sleep", Sky Map · a dark-adapted user should not have to unlock the phone · **S** ([field] §1)
- Dim below the system's minimum brightness · SkySafari, the old Sunset app · protects dark adaptation better than red alone · **S** ([field] §1, [wish] #6)
- Tap empty sky to hide or show all controls · Sky Map v1/v2 · quicker than the new hide button; frees the whole sky · **S** ([lock] §2.1)
- Sky drawn under the notch and bars in full screen, with only the controls kept clear · Sky Map v2 · the page is padded at the edges today (`SafeAreaEdges.Container`), so a black strip can show in landscape · **S–M** ([lock] §4)
- A small mode label that stays visible when controls are hidden, and a "freeze rotation here" button · recommended in [lock] §2.3–2.4 · shows Auto's choice at a glance · **S**

### Sites, horizons and maps
- Many saved sites, each with its own horizon · SkySafari, Sun Surveyor, Observer Pro, AstraView, Mobile Observatory · she visits many sites; today each visit means re-entering or recomputing · **M** ([mob] §1, [wish] #13)
- Trace the horizon by sweeping the phone or camera · Observer Pro, AstraView (iOS) · a fast near-field horizon where elevation data is coarse · **M** ([mob] §2.4, [desk] §3 #4)
- Import or export Stellarium landscapes, HeyWhatsThat panoramas and PeakFinder horizons · Horizon, HeyWhatsThat, horiZONE, skyscapeR · the field's common exchange format · **S–M** ([arch] §2.5, [desk] §2.3)
- KML/KMZ site-list import · Sun Surveyor, PhotoPills · archaeologists keep their site lists this way · **S** ([field] §1)
- A map for picking sites and drawing sightlines and eclipse paths · TPE (offline tiles), Sun Surveyor, PhotoPills · useful, but offline map tiles are heavy and carry licence terms · **L** ([field] §6.5)
- Photo-panorama horizons · Stellarium, SkySafari (PNG import) · good for teaching and checking; measured numbers matter more · **M–L** ([mob] §2.4)
- 3D site models with shadows · Stellarium Scenery3D (desktop) · lovely, but heavy on a phone · **L** ([arch] §1a, [wish] #22)
- Peak names on the skyline · PeakFinder · low value for alignment work · **M**

### Archaeoastronomy aids
- User-defined declination, azimuth and altitude lines, with labels · Stellarium ArchaeoLines (two of each) · to test a claimed target such as a star's declination at an epoch · **S** ([desk] §2.4)
- Bearing to a distant place, with distance · Stellarium 26.3 · for intervisibility between monuments, and great-circle qiblas · **S** ([desk] §2.4)
- Step time by synodic month, tropical year, sidereal day or saros; jump to rise or set · Stellarium Time Navigator (in its source, release unconfirmed) · lets you watch the same event year on year · **S–M** ([desk] §2.4, [wish] #10)
- Calendar converters: Maya, Egyptian civil, Roman, Hebrew, Islamic and others · Stellarium (about 45 calendars), Fourmilab · she can date texts and inscriptions in the app itself · **M** ([desk] §2.4, [arch] §1c)
- World map of where a star is visible at an epoch · Stellarium Object Visibility (26.3) · useful for cultural questions ("could they see Canopus?") · **M** ([desk] §2.4)
- More sky cultures (Chinese xiu, Vedic nakshatras, Almagest, Arabic manazil) · Stellarium (about 60) · useful, but many sets are licensed no-derivatives (ND) or non-commercial (NC) · **M each** ([cult] §2.4, §6)
- Altitude-against-time graphs and ephemeris tables to CSV · Stellarium, KStars, SkySafari · handy for papers · **S–M** ([desk] §1a)

### Events, data and planning
- Calendar (.ics) export of computed events · SkySafari 8, Heavens-Above · plan site visits for solstice sunrises · **S** ([field] §6.11)
- Meteor showers (dates, radiant, ZHR) · most apps · minor for her; a small bundled table · **S** ([field] §3)
- Cloud forecast for a site · Clear Outside, Astrospheric, Night Sky; Open-Meteo is free · decides whether a trip is worth it, but needs the network · **M** ([field] §5)
- Comets and asteroids · most big apps; the COBS API is free · low value for archaeo work · **M**
- Occultation predictions · Guide, Occult · relevant to ancient records only through the existing Normal Stars card · **M** ([desk] §1a)
- Observing log and target lists · SkySafari, Observer Pro · the field log covers her real need · **M**
- Light-pollution map · Light Pollution Map app, lightpollutionmap.info · "Match my sky" is set by hand; the atlas data is non-commercial (NC) · **M** ([field] §5)
- Satellites, ISS, Starlink · most apps · consumer feature · **M**

### Platform, sharing and access
- Home-screen widget (twilight, Moon, next solstice at the saved site) · PhotoPills, Sun Surveyor, Night Sky · a quick glance with no app open · **M** ([field] §4)
- Share a view as a link or picture that carries date, place, ΔT model and horizon · SkySafari SkyCast, TPE URLs · for reproducible figures; Stellarium users ask for it (issue #4888) · **S–M** ([desk] §2.10, [field] §6.10)
- Backup and sync between devices · SkySafari LiveSky · a lost phone means a lost field log · **S** (export all) to **L** (sync)
- Screen reader, text size, colour-blind-safe lines · Sky Guide, Night Sky, SkySafari · good practice, and text size helps in the cold · **M** ([field] §2)
- Spoken readouts and haptic "on target" buzz · none on Android · hands busy with a ranging pole or notebook · **M** ([field] §6.7)
- Telescope control, plate solving, camera control · SkySafari 8 Pro, Stellarium Plus, KStars · not her work · **L**

---

## 3. People ask for, few or none have

One line each: the wish · who has it now · how close AstroTool is.

- **A compass you can trust** (the commonest complaint) · nobody does it well · **Close**: Sun sight and Match horizon exist; star sights, a quality signal and gyro-only are missing ([wish] #1, [mob] §3 #1)
- **A usable view with the phone flat on a table** · no other app found · **Done**: "On a table" mode ([mob] §3 #2)
- **A real horizon applied to past skies, on a phone** · nobody · **Done** for one site: terrain and typed profiles ([wish] #2)
- **Terrain-aware event visibility (an eclipse behind a hill)** · eclipses.app (web, Spain only) · **Mostly done**: eclipse and crescent statements use the skyline ([mob] §3 #4)
- **Deep-time accuracy stated, with uncertainty** · nobody · **Done** ([desk] §2.2, [wish] #4)
- **Rise and set azimuth to declination with the real horizon, on a phone** · nobody · **Done** (Sightline) ([wish] #3)
- **Heliacal dates from a stated visibility model** · an iOS beta for Sirius only · **Done** ([wish] #8)
- **Lunar standstill tools with parallax handling** · desktop Stellarium · **Done** ([wish] #9)
- **Measurement metadata recorded automatically** (instrument, method, declination value and source, datum) · nobody · **Partial**: time, place, az/alt ±, weather and a source text are stored; device, sensor quality, GPS accuracy and method type are not ([arch] §3 #1)
- **Stating which north (true, magnetic or grid), with grid convergence** · nobody · **None** ([arch] §3 #2)
- **Phone warns of a local magnetic anomaly** · nobody · **None**; Android already gives the expected field to compare against ([arch] §3 #3)
- **Mixed-source horizon with per-segment source and ±** · nobody · **Partial**: terrain or pasted profile, not both ([arch] §3 #4)
- **"Which other days?" for a sightline, and "a few steps away?"** · skyscapeR (R) for dates only · **None**; the sightline lists targets but not dates ([arch] §3 #6)
- **Probabilistic orientation statistics against a proper null** · skyscapeR (R) · **Close**: curvigram with Monte Carlo random azimuths ([arch] §3 #7)
- **A guard against picking only the aligned structures** · nobody · **None** ([arch] §3 #8)
- **Azimuths measured on satellite images, repeated, with the image date** · Google Earth by hand · **None** (needs a map) ([arch] §3 #9)
- **Azimuth from two GNSS points, with error** · nobody · **None** ([arch] §3 #10)
- **Reducing theodolite or total-station Sun shots in the field** · skyscapeR (R) · **Partial**: readings can be typed in; no Sun-shot reduction ([arch] §3 #11)
- **Where a star first becomes visible, allowing for extinction** · nobody · **Partial**: Schaefer extinction exists in the heliacal tool ([arch] §3 #12)
- **Dates set by season ("solstice of 2500 BCE") and the Sun's longitude shown** · Stellarium in part · **Partial**: Epoch card; no go-to-solstice ([arch] §3 #15)
- **Calendar conversions that show their evidence and uncertainty** · Shanati (alpha) · **Partial**: Babylonian has it; no Maya correlation choice ([arch] §3 #16, [cult] §5 #8)
- **A self-describing site bundle to deposit or share** · nobody · **Partial**: KML, GeoJSON and CSV; no horizon or metadata in the bundle ([arch] §3 #17)
- **A certainty label on each star identification** · nobody · **Done** for MUL.APIN and decans; extend to any new culture ([cult] §5 #3)
- **Cross-culture star names, parapegma builder, historical qiblas, nakshatra drift, Dresden Venus check** · nobody · **None**; the heliacal code makes the parapegma close ([cult] §7)
- **Uncertain historical events shown as areas, not points** · nobody · **None** ([arch] §3 #13)
- **When the Sun or Moon sits on a landmark, in a past epoch** · photo planners (present day only) · **Close**: Sightline and "look there" ([wish] #12)
- **Night mode that truly protects** (dimmer, all screens, photos too) · done well by few · **Partial**: red filter covers everything; no dimmer ([wish] #6)
- **Desktop-grade depth on the phone** · nobody · **Done**; this is the app's point ([wish] #7)
- **Android widgets and Wear OS** · iOS apps only · **None** ([mob] §3 #12)

---

## 4. Shortlist: the 15 best next features for her

Ranked for an expert working in the field, often offline. Accuracy and honesty come first. Fixes for known weak
spots come high.

**1. Compass trust pack** · S–M · [field] §6.1, §6.4; [arch] §3 #3, #19; [wish] #1
Calibrate on any object in the crosshair: a star, the Moon, a planet or the Sun. Show live heading quality, and
warn when the measured magnetic field differs from the model. Show the declination and correction in use.
Data: Android's `GeomagneticField` gives the expected field strength and dip, free and offline.

**2. Methods recorded by default, with a "methods paragraph"** · S · [arch] §3 #1, §2.4 (Romain 2025)
Store the following with every sightline:
- phone model and method (phone sensor, Sun-calibrated, typed instrument reading, map);
- the magnetic model, the declination applied and the correction;
- GPS accuracy, datum and horizon source.
One tap writes a methods paragraph for a paper. Reviewers ask for this, and most papers leave it out.

**3. Notes and photos on each sightline** · S (notes) to M (photos) · [arch] §2.4 (BAJR 2024); [inv] obs. 10
The note field already exists but cannot be edited. Field guides ask for a photo looking each way along the line.
Photos stay on the phone and go into the export.

**4. Saved sites, each with its own horizon** · M · [mob] §1; [wish] #13; [field] §7.5
A list of sites, with a terrain or measured horizon kept for each, and import and export as KML or CSV. Today
there is one site, and visits last only for the session. This is the biggest daily friction for a multi-site worker.

**5. "Which days?" and season-based dates** · S · [arch] §3 #6, #15; [wish] #10
For a sightline at a chosen epoch, list the dates the Sun meets its declination, and say whether the Moon's
extremes reach it. Add "go to the solstice, equinox or cross-quarter of year X", and show the Sun's longitude
beside ancient dates. Julian month names drift, so this avoids confusion.

**6. Night field basics** · S · [field] §1, §7.4; [lock] §2, §5; [wish] frustrations 6–8
- Keep the screen awake in the sky view.
- Add an in-app dimmer that goes below the system minimum.
- Tap empty sky to hide the controls.
- Keep a small mode label that stays visible when the rest is hidden.
- Draw the sky edge to edge in full screen.
These are cheap, and they follow on from the 1.22.0 screen work.

**7. Instrument mode for theodolite, total-station and compass readings** · S–M · [arch] §3 #11; Romain 2025
Enter horizontal-circle readings with times. Sight the Sun to set the zero, and get true azimuths with ±.
Professionals use real instruments when the phone is not good enough. This makes the app the reduction tool too.

**8. North type on typed azimuths** · S–M · [arch] §3 #2
Mark each typed azimuth as true, magnetic (with its date), UTM grid or national grid. The app converts it and
keeps the original. Published errors came from grid convergence and wrong declinations.
Constraint: Android carries only the current magnetic model (WMM). Older surveys need IGRF coefficients
(public domain, small).

**9. Gyro-only fallback** · M · [field] §6.2; [lock] Sun Seeker
When the magnetometer is disturbed or missing, hold the heading from the gyroscope after a one-tap alignment on
the Sun or a star. Show the drift since the last alignment honestly.

**10. Horizon and site exchange** · S–M · [arch] §2.5, §3 #17; [desk] §2.3
- Import Stellarium polygon landscapes, HeyWhatsThat panoramas and PeakFinder horizons.
- Export the skyline as a Stellarium landscape and a skyscapeR-ready CSV.
- Export a site bundle (measurements, horizon and metadata) suitable for a Zenodo deposit.
Desktop work and papers use these formats.

**11. User-defined sky lines and bearings to places** · S · [desk] §2.4 (ArchaeoLines)
Add labelled declination, azimuth and altitude lines that are kept between sessions, and great-circle bearings
with distance to another site. This lets her test a specific claimed target on the sky view.

**12. Mixed-source horizon with stated sources** · M · [arch] §3 #4, #5
Measured near-field points override terrain segments. Each azimuth segment records where it came from and its ±,
and that ± feeds the declination range. Experts say "state the method" because horizon methods disagree up close.

**13. Event-stepping time controls** · S–M · [wish] #10; [desk] §2.4
Step by synodic month, tropical year or sidereal day. Jump to the next or previous solstice, equinox or
standstill, and to the same rising year after year. Today there is a 30-day jump list only.

**14. Survey-set mode** · S–M · [arch] §3 #8, #7
Before measuring, write down what counts as a structure to be measured. Keep every structure, aligned or not.
Flag any that are excluded later, and feed the whole set to the curvigram. This guards against the field's best
known failure.

**15. Calendar converters with stated choices** · M · [desk] §2.4; [cult] §3.4, §5 #8; [arch] §3 #16
- Maya Long Count and Calendar Round, with the correlation selectable (584283 or 584285).
- Egyptian civil and Sothic, and Roman (with the early leap-year error).
- Hebrew and Islamic, using the crescent tools already in the app.
Each result shows its convention and ±.
Licence: the *Calendrical Calculations* code has restrictions and Stellarium's code is GPL. Write these from the
published algorithms.

**Near misses** (worth doing after the 15): calendar (.ics) export of site events · a home-screen widget ·
star-name view across cultures · parapegma builder · cloud forecast (Open-Meteo, cached, time-stamped) · map view
with sightlines (L) · spoken readouts and haptics · where-visible world map for a star.

---

## 5. Probably not for us

- **Telescope or mount control, plate solving, camera control**: imaging-hobby features. Large work. SkySafari and KStars do them well.
- **Satellites, ISS, Starlink**: consumer features. The data changes daily, and CelesTrak limits downloads.
- **Social sharing, live "who is observing", AI voice assistants**: they need a network and accounts, and add nothing for research.
- **Constellation artwork, 3D glass figures, orrery theatrics**: clutter. Users complain that artwork blocks the view.
- **Billion-star catalogues**: stars to magnitude 10 are plenty for naked-eye archaeoastronomy, and the size cost is large.
- **Dome output, VR, gamepads, TV casting**: not field tools.
- **Subscriptions and in-app purchases**: having no ads or paywall is a strength worth keeping.
- **Seeing and transparency forecasts**: their accuracy is disputed, and the best source (Astrospheric) has a closed API.
- **Aurora and space-weather alerts**: not relevant to her work.
- **Wear OS app**: an open niche, but a lot of work for little field value over the phone.
- **Light-pollution atlas**: the data is non-commercial (NC) or unlicensed, and "Match my sky" covers the need.
- **All 45 Stellarium calendars**: build only the ones with archaeoastronomy use (item 15).
- **Indigenous sky cultures without the community's consent**: Ojibwe and Lakota were withdrawn from Stellarium, and the Hawaiian star compass needs permission ([cult] §5 #2, §6).
- **3D site models with shadows**: large work. Revisit if phone LiDAR scans become part of her work.

---

## 6. Open questions for the owner

Each has the answer I would assume if there is no reply.

1. Does she measure with a real compass, theodolite or total station, or only with the phone?
   *Default: both, so instrument mode (item 7) stays in the 15.*
2. About how many sites does she work at in a season? *Default: dozens, so build a full site list, not a few slots.*
3. Should photos live inside the app and go out with the export, or stay in the phone's gallery?
   *Default: inside the app, included in exports.*
4. Which calendars matter to her beyond Babylonian and Egyptian? *Default: Maya and Egyptian civil first, then Roman.*
5. Which grid systems appear on the plans she uses? *Default: UTM and the British and Irish national grids.*
6. May the app use the network for an optional cloud forecast? *Default: not now; it stays a near miss.*
7. Does she also use Stellarium or skyscapeR on a computer? *Default: yes to Stellarium, so the landscape exchange (item 10) stays.*
8. Is file export enough, or does she want backup or sync to a cloud account? *Default: file export, plus an "export everything" backup.*
9. Does she teach with the app? *Default: no, so teaching features (sky journal, exercises) stay off the list.*
10. Should the methods paragraph follow a journal's style? *Default: plain English, close to the Journal of Skyscape Archaeology's methods sections.*
