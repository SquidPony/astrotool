# Phone and tablet astronomy apps: competitor feature survey

Survey date: 2026-12-17. Scope: Android and iOS phone/tablet apps (planetaria, photo planners, weather,
satellite, eclipse, and a few 2025–2026 newcomers). Written for AstroTool, whose main user is an
archaeoastronomer, so deep time, horizons, azimuths and calendars get extra attention.

Method: App Store / Google Play listings and version histories, developer manuals, vendor support
forums, Cloudy Nights, Sky at Night Magazine (May 2026 roundup), and specialist sites. Reddit could
not be searched (blocked to the research tool). PhotoPills.com and Space.com refused direct fetches,
so those rows lean on store listings and the PhotoPills user guide. The web-search budget ran out near
the end, so a few cells stay "?" that more searching could fill. Anything not confirmed by a current
source is marked **unconfirmed** or `?`.

Important version note: **SkySafari 7 has been replaced by SkySafari 8** (8.0.0 on iOS, 10 Dec 2025;
8.1.2 in Nov 2026). The SkySafari 7 store listing now points users to version 8. In this survey "SS8"
means the current Plus/Pro editions. The free "Basic" tier still exists in the user guide's comparison
table.

---

## 1. Feature matrix

Key: ✓ = confirmed in a current source · ◐ = partial / paid add-on / limited · – = absent or excluded by
the source · ? = not confirmed either way.

App columns:
SS8 = SkySafari 8 Plus/Pro · StM = Stellarium Mobile (+Plus) · SW2 = Star Walk 2 · STn = Sky Tonight
(Vito) · SG = Sky Guide · NS = Night Sky (iCandi) · SV = SkyView · SC = Star Chart (Escape Velocity) ·
MO = Mobile Observatory 3 Pro · SP = Celestron SkyPortal · PP = PhotoPills · SSv = Sun Surveyor ·
PIt = Planit Pro · TPE = Photographer's Ephemeris (incl. TPE 3D) · AstS = Astrospheric · CO = Clear
Outside · HA = Heavens-Above · ISSD = ISS Detector · AV = AstraView (new, 2026) · OP = Observer Pro

| Feature | SS8 | StM | SW2 | STn | SG | NS | SV | SC | MO | SP | PP | SSv | PIt | TPE | AstS | CO | HA | ISSD | AV | OP |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| **Sky display** | | | | | | | | | | | | | | | | | | | | |
| Planetarium sky chart | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | – | – | – | – | – | – | ◐ sats | ◐ | ✓ | ◐ |
| Red night-vision mode | ✓ | ✓ | ✓ | ◐ "night" | ? | ✓ watch | ? | ? | ? | ✓ | ? | ? | ? | ? | ? | ? | ✓ | ? | ? | ✓ |
| UI colour themes | ✓ 5 | – | – | – | ✓ dark | ? | ? | ? | ? | ? | ? | ✓ | ? | ? | ? | ? | ? | ? | ? | ✓ light |
| Atmospheric refraction | ? | ✓ | ? | ✓ 2.6 | ? | ? | ? | ? | ✓ scattering | ? | ? | ? | ? | ✓ | – | – | – | – | ? | ? |
| Sky cultures (non-Western) | ? | ✓ | – | ◐ asterisms | – | – | – | – | – | – | – | – | – | – | – | – | – | – | – | – |
| Hide constellation artwork | ✓ | ✓ | ◐ asked for | ? | ? | ? | ? | ? | ? | ? | – | – | – | – | – | – | – | – | ? | – |
| 3D planets / orbit mode | ✓ | ✓ | ✓ | ? | ? | ✓ orrery | ? | ◐ AR app | ✓ top-down | ? | – | – | – | – | – | – | – | – | – | – |
| **AR and sensors** | | | | | | | | | | | | | | | | | | | | |
| Point-to-identify (gyro/compass) | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ? | ✓ | ✓ | ✓ | ✓ | ✓ | – | – | ? | ? | ✓ | – |
| Camera AR overlay | ✓ | ✓ 1.14 | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ? | ? | ✓ Night AR | ✓ | ✓ VR/AR | ✓ | – | – | ? | ? | ✓ | – |
| Manual AR offset / alignment | ◐ AR only | ? | ✓ calib. guide | ✓ 2.6 | ? | ◐ manual | ? | ? | ? | ✓ scope align | ? | ✓ swipe horizon | ? | ? | – | – | – | – | ? | – |
| Touchless / glove use | ? | ? | ✓ centre caption | ? | ? | ✓ wrist raise | ? | ? | ? | ✓ tilt-to-slew | ? | ✓ sensors off | ? | ? | – | – | – | – | ? | – |
| Spatial audio guidance | – | – | – | – | – | ✓ AirPods | – | – | – | – | – | – | – | – | – | – | – | – | – | – |
| **Time travel** | | | | | | | | | | | | | | | | | | | | |
| Any date/time | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | – | – | ? | – | ◐ tonight | ? |
| BCE dates | ✓ | ✓ (−year) | ? | ? | ? | ? | ? | ✓ | – | ? | ? | ? | ? | ? | – | – | – | – | – | – |
| Julian Date entry | ✓ | ? | – | – | – | – | – | – | ? | – | – | – | – | – | – | – | – | – | – | – |
| Published range | see §2.3 | none | none | none | none | none | none | ±10 000 y | 1900–2100 (unconf.) | ? | none | none | none | none | – | – | – | – | – | – |
| **Horizon / terrain** | | | | | | | | | | | | | | | | | | | | |
| Built-in horizon panoramas | ✓ | ✓ | ? | ? | ? | ? | ? | ? | ? | ? | – | – | – | – | – | – | – | – | – | – |
| Custom horizon import (phone) | ✓ PNG | – | – | – | – | – | – | – | ? | – | – | – | – | – | – | – | – | – | – | ✓ export |
| Measure own horizon with phone | – | – | – | – | – | – | – | – | – | – | – | ◐ | – | – | – | – | – | – | ✓ AR | ✓ |
| Terrain (DEM) horizon profile | – | – | – | – | – | – | – | – | – | – | ◐ | ✓ | ✓ 3D | ✓ 30 m | – | – | – | – | – | – |
| Horizon-aware visibility / lists | ◐ altitude slider | – | – | – | – | – | – | – | – | – | – | – | ✓ | ✓ | – | – | – | – | ✓ | ✓ |
| Multiple sites compared | ? | – | – | – | – | – | – | – | ✓ 400 obs. | – | ✓ plans | ✓ | ✓ | ✓ | ✓ | ✓ | ? | – | ✓ | ✓ |
| **Events and alerts** | | | | | | | | | | | | | | | | | | | | |
| Events calendar | ✓ | ✓ | ? | ✓ | ✓ | ✓ | ✓ | ? | ✓ | ? | ✓ | ✓ | ✓ | ? | ✓ | – | ✓ | ✓ | ✓ | – |
| Event *search* (appulse, occultation, transit) | ✓ | ◐ | – | ◐ GRS, retrograde | – | – | – | – | ✓ conjunctions | – | – | ◐ position search | ✓ | ✓ visual search | – | – | – | – | – | – |
| Eclipse finder / simulation | ✓ | ✓ | ? | ✓ | ✓ | ✓ tour | ? | ? | ✓ | ? | ✓ | ? | ✓ | – (3D) | – | – | – | – | – | – |
| Meteor showers (rates, radiant) | ✓ anim. | ✓ ZHR | ? | ✓ | ? | ✓ | ? | ◐ IAP | ✓ | ? | ✓ radiant AR | – | ? | ? | – | – | – | – | ✓ | – |
| Push notifications | ✓ | ? | ✓ DND | ✓ | ✓ DND | ✓ | ✓ | ? | ? | ? | ? | ? | ? | ? | ✓ | ? | ◐ calendar | ✓ | ✓ | – |
| Satellite passes / ISS | ✓ | ✓ | ◐ IAP | ✓ | ✓ ISS | ✓ | ◐ IAP | ◐ IAP | ? | ? | – | – | – | – | ◐ Pro | ✓ ISS | ✓ | ✓ | ? | – |
| Starlink trains / radio sats | ? | ◐ hide sats | ? | ? | ? | ? | ? | ? | ? | – | – | – | – | – | – | – | ✓ radio | ◐ IAP | ? | – |
| **Planning and logging** | | | | | | | | | | | | | | | | | | | | |
| "Tonight's best" list | ✓ | ✓ Plus | ✓ | ✓ | ? | ✓ | ✓ | ? | ? | ✓ | – | – | – | – | – | – | ✓ | – | ✓ | ✓ |
| Observing lists | ✓ | ◐ | ? | ✓ favs | ✓ smart lists | ◐ favs | ? | ? | ? | ✓ | ◐ plans | – | – | – | – | – | – | – | ✓ | ✓ |
| Observation log (notes, sessions) | ✓ | – | – | – | – | ✓ Sky Tags | – | – | ? | ? | – | – | – | – | – | – | – | – | – | ✓ |
| Equipment profiles / FOV | ✓ rotatable | ✓ | – | – | ✓ Seestar/Dwarf | – | – | – | ? | ✓ | ✓ FoV calc | – | ✓ | – | – | – | – | – | ✓ | ✓ |
| Altitude / visibility charts | ✓ | ✓ Plus | ? | ✓ | ? | ? | ? | ? | ✓ | ? | ✓ | ✓ | ✓ | ✓ | – | – | – | – | ? | ✓ |
| Calendar export (ICS) | ✓ 8.x | ? | – | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ✓ | ? | ? | – |
| **Telescope / camera** | | | | | | | | | | | | | | | | | | | | |
| GoTo telescope control | ✓ Alpaca, INDI, SkyFi, StarSense | ✓ Plus: NexStar/SynScan/LX200 | – | – | – | – | ◐ push-to device | – | ? | ✓ Celestron Wi-Fi | – | – | – | – | – | – | – | – | – | – |
| Camera control / plate solving | ✓ Pro (Alpaca cam, plate solve) | – | – | – | – | – | – | – | – | ◐ StarSense | – | – | – | – | – | – | – | – | – | – |
| Live broadcast of sessions | ✓ SkyCast | – | – | – | – | ◐ connected | – | – | – | – | – | – | – | – | – | – | – | – | – | – |
| **Data** | | | | | | | | | | | | | | | | | | | | |
| Stars (max) | 25 M (Pro) | ~1.8 bn (Plus, online) | ? | ? | ? | ? | ? | ◐ IAP | 2.5 M dl | 120k objects | – | – | – | – | – | – | – | – | 10k+ obj | 14k DSO |
| Comets/asteroids updated | ✓ 630k | ✓ 10k ast | ✓ | ✓ graphs | ✓ | ? | ? | ◐ IAP | ✓ | ? | – | – | – | – | ✓ comets | – | ✓ comets | ◐ IAP | ? | – |
| **Weather / seeing** | | | | | | | | | | | | | | | | | | | | |
| Cloud forecast | ✓ Premium | – | – | ✓ in index | ? | ✓ WeatherKit | – | – | – | – | ✓ | – | ✓ | – | ✓ 84 h | ✓ 7 d layers | – | ✓ check | ✓ | ✓ 7Timer |
| Seeing / transparency | ✓ Premium | – | – | – | – | – | – | – | – | – | – | – | – | – | ✓ + smoke | ? | – | – | ? | ✓ |
| Light pollution | ? | ✓ Plus | – | ✓ in index | – | ✓ map + sim | – | – | – | – | ? | – | ✓ | ? | ? | – | – | – | ? | – |
| Aurora (Kp) | ? | – | – | – | ◐ visual | – | – | – | – | – | – | – | ✓ | – | ✓ alerts | – | – | – | – | – |
| **Platform** | | | | | | | | | | | | | | | | | | | | |
| Android | ? (SS7 yes; SS8 unconf.) | ✓ | ✓ | ✓ | – | – (unconf.) | ✓ (unconf.) | ? | ✓ only | ✓ | ✓ | ✓ (unconf.) | ✓ | ✓ | ✓ | ✓ | ✓ only | ✓ | – | – |
| Home-screen widgets | ? | – | ? | ? | ✓ Moon | ✓ interactive | ? | ? | ✓ (unconf.) | – | ✓ 3 | ✓ 4 | ? | ? | ? | ? | ? | ◐ old | ✓ | – |
| Watch app | – | – | ? | ? | ✓ complication | ✓ AR, crown time | ? | ? | – | – | ? | – | ? | ? | ? | ? | – | – | ? | – |
| Tablet split screen / iPad | ✓ | ✓ | ✓ | ✓ split | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ split | ✓ | ✓ | ✓ | ✓ | ? | ✓ | ✓ | ✓ |
| Offline core function | ? | ✓ reduced data | ◐ dl content | ? | ✓ | ✓ 27.2 | ? | ? | ✓ | ? | ? | ◐ no map | ✓ preload | – (3D needs net) | – | – | ? | ? | ? | ✓ |
| Cloud sync | ✓ LiveSky/iCloud | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | – | ? | ✓ (web) | ✓ account | – | ? | – | ? | – |
| Sharing (social, links) | ✓ OneSky | ? | ? | ✓ photo editor | ? | ✓ iMessage tags | ? | ? | ? | ? | ✓ | ✓ | ✓ | ✓ | ? | ? | ? | ? | ? | ◐ |
| Voice / AI assistant | – | – | ◐ voice search (tablet) | – | – | ✓ Aura, Siri | – | – | – | ✓ audio descr. | – | – | – | – | – | – | – | – | – | – |
| Accessibility declared (VoiceOver etc.) | ◐ AppleVis reports | – (not declared) | ? | ? | ✓ | ✓ | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? | ? |
| Pricing model | paid + Premium sub | free + Plus | paid + IAP | free + sub | free + subs | free + subs | free + IAP | free + IAP | paid | free | paid | paid | paid + subs | paid / sub | free + Pro sub | free | free + Pro | free + IAP | free + one-time Pro | paid |

---

## 2. Notes by category

### 2.1 Sky display
- **SkySafari 8** (Dec 2025) added five UI colour themes, lunar surface outlines (maria, craters,
  mountains), a "Galaxy View" placing deep-sky objects within the Milky Way, "Draw Full Length Lines"
  for constellations (8.1.1), and better search (Bayer Greek letters, Gaia IDs, moons by Roman
  numeral). Catalogue: Basic 120k stars; Plus 2.5 M stars and 31k DSOs; Pro 25 M stars, 740k+
  galaxies, 630k+ solar-system objects.
- **Stellarium Mobile** free: about 3 M stars, magnitude limit 8; **Plus**: magnitude 22, about
  1.8 bn stars online, 2.3 M DSOs; offline Plus data is reduced (2.5 M stars). Sky cultures with
  constellation art from many cultures: the only phone app in this set with real multi-culture
  support. Camera AR arrived only in 1.14.1. Refraction and sunrise/sunset light are simulated.
  1.16.x (Jun–Nov 2026) expanded the catalogue and fixed bugs.
- **Mobile Observatory** claims physically based sky rendering with atmospheric scattering (only app
  on Android to do so, per its listing; unconfirmed for the current version).
- **Sky Tonight** added atmospheric refraction in 2.6.0 (Nov 2026), Great Red Spot transit times,
  retrograde-motion events, and Split Screen.
- **Night Sky** is the most "consumer-polished": glass 3D constellations, AR "sky window" on a ceiling,
  planetary portals, a walkable orrery, Liquid Glass UI.
- **GoSkyWatch** (iOS, niche): keeps the sky upright however the device is held (not just portrait or
  landscape), with a 180° display. A reviewer said it is hard to use when the device lies flat on a
  table and asked for a more configurable view.

### 2.2 AR and sensors
- Almost every planetarium has gyro/compass point-to-identify. Camera-overlay AR is now standard
  (Stellarium added it in 2025).
- **Compass error is the most common complaint** across apps (see §3). SkySafari offers an offset in
  AR view but not in Compass view. Its staff said iOS gives bad compass data and the app can't fix
  that. Star Walk 2 (2.22) added calibration guidance. Sky Tonight (2.6) improved AR alignment. Sun
  Surveyor lets you swipe to adjust the horizon in Live View.
- **Touchless use:** Star Walk 2 names the object at screen centre. Night Sky's watch app identifies
  objects when you raise your wrist and shows a compass list when you lower it, and turning the
  Digital Crown moves through time. SkyPortal's "tilt-to-slew" moves the mount as you tilt the phone.
  Sun Surveyor's 3D compass can turn sensors off for finger-only control.
- **Night Sky** uses AirPods spatial audio: objects "chirp" from their direction to guide you.
- **Photo planners** (PhotoPills Night AR, Sun Surveyor Live View, Planit VR/AR, Sun/Moon Seeker)
  draw sun, moon and galactic-centre **paths with hour marks** over the camera image. Planit adds a
  simulated viewfinder (VR, photo or Street View background), and Sun Surveyor overlays Street View.

### 2.3 Time travel and deep time
| App | Range / notes |
|---|---|
| SkySafari 8 Pro | Store listing: up to **5 million years** either way. User guide: 500,000 years in Pro, 10,000 years in Plus (Advanced tab); normal pickers reach about ±100 years. Julian Date entry; automatic DST by simulated date; local sidereal time shown. |
| SkySafari 8 Plus | ±10,000 years. |
| Star Chart | ±10,000 years ("Time Shift"). |
| Stellarium Mobile | Any date; BCE entered as a negative year. The FAQ says to type "−30" for 30 BC, but in astronomical year numbering (which desktop Stellarium uses) −30 is 31 BC. Either the FAQ is loose or the app counts differently; mobile docs don't say which (my inference, unconfirmed). No published limit. |
| Mobile Observatory | 1900–2100 for accurate calculations (beta-era listing; unconfirmed now). |
| Heliacal Rise (iOS, indie) | Sirius heliacal rising/setting azimuths to **13,000 BC**; Sun conjunction and noon culmination to 4713 BC (v2.1.1, Feb 2026). Camera and map overlays. Sirius only. |
| Star Walk 2, Sky Tonight, Sky Guide, Night Sky, SkyView, PhotoPills, Sun Surveyor, Planit | Time travel exists; **no published range**. |

- **Historical accuracy is poorly documented on phones.** SkySafari support threads cover
  equinox sunrise at 3000 BC, Delta T (they once used Waddington's formulae, and a bug in 6.2–6.4.3
  affected 500 BC–500 AD), and Julian vs Gregorian labelling ("a red herring", per staff). A user
  reported BC weekday and lunar-phase mismatches in 6.7.8. Stellarium's own guide tells scientific users
  to cross-check, and its forum notes the best public ephemeris only goes back to −13000. A Stellarium
  Launchpad bug reported BCE dates off by one (the year-zero issue).
- **No phone app found offers:** a selectable Delta T model, explicit Julian/Gregorian switch date,
  historical calendars (Egyptian civil, Maya, Babylonian, etc.), or heliacal-visibility models
  (arcus visionis) beyond the single-star Heliacal Rise app. Lunar standstill planning on phones is
  done indirectly (TPE publishes a lunar declination table for its Visual Search; no app found with a
  dedicated "standstill moonrise azimuth" tool). Niche calendar apps exist (e.g. "Kemetic Calendar"
  on iOS), but they are calendar converters, not sky simulators.

### 2.4 Horizons and terrain (the area most relevant to archaeoastronomy)
- **SkySafari** is the only major planetarium with **custom horizon panoramas on the phone**: a
  2048×1024 RGBA PNG (equirectangular, north at left, +90° to −90°), dropped into Files (iOS) or the
  SD-card Panoramas folder (Android). It also has a horizon-altitude slider (Plus/Pro) that changes
  rise/set times. Display styles: transparent line, translucent, opaque, panoramic image.
- **Stellarium Mobile** has built-in landscapes but **no documented way to import a custom one**. A
  Stellarium Google Group thread (Jul 2026) said import is desktop-only. Desktop Stellarium's
  polygonal and spherical landscapes (used in SEAC 2025 course notes) have no mobile equivalent.
- **Observer Pro** (iOS, updated Mar 2025): measure your horizon with the iPhone in minutes. Each site
  has its own profile, all visibility charts respect it, and you can sort by "hours of unobstructed
  visibility". It **exports the profile as a PNG for SkySafari**.
- **AstraView** (iOS 26+, new Jan 2026): capture the horizon by AR or by hand, with several "vantage
  points" per site. Recommendations are filtered by obstructions and equipment, and you can compare
  sites. Its pitch is that other apps "assume a perfect 360-degree view".
- **TPE / TPE 3D**: horizon profile from terrain elevation (about 30 m DEM, 83°N–83°S). It has
  sightlines between two pins, elevation offsets for buildings or towers, and terrain shadows. TPE
  Web 4.9 extends terrain hundreds of km to include distant peaks. TPE 3D needs internet and
  **does not simulate eclipses**. Lunar declination help for standstill moonrises.
- **Planit Pro**: 3D terrain, Milky Way "Seeker" alignment search, works offline with preloaded
  elevation and mbtiles.
- **PeakFinder**: names mountains on the real horizon and draws sun/moon trajectories over them (users
  call this one of its best features). Peak-alignment complaints exist.
- **2026 Spain eclipse tools** (Sun only a few degrees up at totality) show that **terrain-aware
  event visibility** is a real need. eclipses.app (web) traces hundreds of rays over Copernicus
  GLO-30 DEM out to tens of km, corrects for Earth curvature and refraction, gives visible / marginal /
  hidden per contact, draws a panoramic horizon silhouette with depth bands and the Sun's path with
  times, and adds a cloud line-of-sight check. "Total Solar Eclipse 2026" (iOS) calculated the real
  western skyline from DEM and GPS. IGN's official app had no terrain.

### 2.5 Events and alerts
- **SkySafari 8 Events Finder**: appulses (Moon/planets near Pleiades, planets, or stars of a chosen
  magnitude), transits, occultations, ISS transits, eclipse finder, and downloadable calendar views
  of lists (8.x). It is the deepest event search on a phone.
- **Sky Tonight**: calendar with Events/Moon/Meteors/Sky tabs, twilight calendar, reminders for any
  event or "star-planet configuration", and a **Stargazing Index** combining Moon, light pollution,
  cloud and visibility time. Free tier limits events.
- **Sky Guide / Star Walk 2**: notifications with a do-not-disturb timer. Sky Guide says how much
  notice you get before an event becomes visible.
- **Night Sky**: interactive widgets (favourite an object, get told when it rises), StandBy display,
  live-event indicator, event pages.
- **Heavens-Above**: adds passes to the device calendar. **ISS Detector** sounds an alarm before a
  pass and checks weather.

### 2.6 Planning and logging
- **SkySafari**: observing lists, observations, and sessions; filter by session; cloud backup to
  LiveSky. Known gaps from its feature board: an "observed in any list" indicator, an "unobserved"
  filter. Version 8.1.1 fixed observing lists corrupted by data updates.
- **Night Sky Sky Tags**: pin notes and astrophotos to sky objects, share by iMessage.
- **Observer Pro, AstraView**: per-site horizon plus equipment profiles (naked eye, binoculars,
  telescope), with recommendations ranked accordingly.
- **Telescopius** (iOS app 2024+): framing and mosaic simulation, CSV export of target lists.
- **Seestar app**: Plan Mode (session of targets with timings), one-tap Auto Plan from conditions,
  "Tonight's Best" filter, Sky Atlas framing. Smart-telescope apps now set user expectations for
  automatic planning.
- **OAL (OpenAstronomyLog) export**: no iOS app found that exports OAL. Android "StarLog" does. iOS
  loggers ("Observing Notebook", "Astronomy Logbook") export CSV/JSON only.

### 2.7 Telescope and camera control
- **SkySafari 8 Pro**: ASCOM Alpaca and INDI natively (mounts, cameras, guiders), SkyFi, StarSense
  Explorer, Alpaca **camera** control, SmartEye, **plate solving** of imported images (then align and
  GoTo, restored in 8.1.2), an image gallery that imports from AstroBin/FITS/URL, and "Image Casting"
  of live sessions.
- **Stellarium Plus**: NexStar/SynScan/LX200 over Wi-Fi (bridged via the SynScan app on
  127.0.0.1:11882 for Az-GTi). Polar-scope simulator and camera/ocular simulation.
- **SkyPortal**: Celestron-only, built on SkySafari, mount modelling, StarSense AutoAlign/AutoGuider,
  tilt-to-slew.
- Phone-on-scope push-to: SkyHopper, SkEye (Cloudy Nights). Forum replies say phone sensors in
  planetarium mode are not accurate enough for good push-to.

### 2.8 Weather and seeing
- **Astrospheric**: 84-hour hourly forecast, seeing, transparency **with smoke forecast** (claims to
  be the only one), Kp aurora with Pro alerts, ensemble cloud model (Pro), weather alerts when your
  thresholds are met (Pro). Pro around US$2.99/month.
- **Clear Outside**: 7-day hourly, low/medium/high cloud layers, ISS passes, Sun/Moon rise and
  darkness times, new universal app (2025–26). Free.
- **SkySafari 8 Premium**: hourly conditions, best viewing windows, seeing index, sky-quality metrics.
- **Night Sky**: WeatherKit-based "best viewing times", forecasts kept offline (27.2).
- **Observer Pro**: 7Timer! forecasts in-app.
- Opinion (Astronomy.com 2025): weather apps rarely agree with each other, so users keep several.

### 2.9 Platform features
- **Widgets**: Night Sky (interactive, StandBy), Sky Guide (Moon, Moon-phase calendar), PhotoPills
  (Sun/Moon, Galactic Centre, next 5 plans), Sun Surveyor (Sun, Moon, Milky Way, photo
  opportunities), Sun Seeker, AstraView (one review says it refreshed rarely). Big planetaria
  (SkySafari, Stellarium) have **no widgets** that we could find.
- **Watch**: Night Sky (watch AR, crown time-scrub, ISS), Sky Guide (Moon complication), Sun Seeker.
  **Wear OS** has almost nothing: StarHalo and a 2025 app with about 3 installs.
- **Tablet / desktop / headset**: SkySafari 8 runs on iPhone, iPad, Apple-silicon Mac and Vision Pro.
  Sky Guide on iPhone, iPad, Mac, Vision, Watch. Stellarium Mobile on Vision Pro. Split screen in Sky
  Tonight (2.5.3) and Sun Surveyor. Reviewers flagged SkySafari's Mac version for bad trackpad zoom by
  default.
- **Orientation**: little evidence of orientation-lock controls in the big apps. GoSkyWatch's
  "any angle" rotation is praised as a feature. The Seestar app had a bug where buttons stopped
  working after rotating on Android tablets. SkEye's rotation feature needs the screen locked to
  portrait or landscape.
- **AI / voice**: Night Sky "Aura" (spoken Q&A, personalised tours, "Aura Live" guidance while you
  look up; US$69.99/yr), Siri ("Where is Mars?") and Spotlight indexing. Constellation Guide (2026)
  and Stargazing Hub (on-device sky-photo recognition) are small newcomers with AI features.

### 2.10 Accessibility
- Declared on the store: Sky Guide and Night Sky (VoiceOver, 200% text, dark UI, differentiate
  without colour, contrast, captions). SkySafari: AppleVis users report good VoiceOver support (not
  declared on the store). Stellarium: not declared, and 1.14.5 fixed a crash when accessibility
  settings were on.
- Dedicated: **SpaceOver** (iOS, for blind and low-vision users): VoiceOver, spatial sound, haptics,
  AR guidance to solar-system objects. Night Sky's spatial-audio chirps also help here.
  Sonification and haptic constellation apps exist mostly as research projects.

### 2.11 Pricing trends
- Subscriptions spread in 2025–26: SkySafari 8 Premium (US$49.99/yr or US$5.99/mo), Night Sky +
  Aura, Sky Guide (IAPs up to £224.99), Sky Tonight Premium, Planit "Location Explorer". One-time
  purchases are now a selling point (AstraView Pro US$14.99, Stellarium Plus lifetime option, Sky
  Tonight lifetime US$12.99).

---

## 3. Users ask for, few apps have

| # | Wish / complaint | Evidence (source) | Who has it today |
|---|---|---|---|
| 1 | **Fix compass error: manual offset / re-align in every view, or a gyro-only mode** | SkySafari feature board: compass/gyro offset is the most-commented request (24 comments). Gyro-only mode requested because phone compasses are off by about 10–12° after calibration. Staff: "iOS supplies bad data" [S1, S2]. Sky Tonight review: compass about 20° off, could not find Orion [S3]. Night Sky review: map a few degrees off the compass [S4]. | SkySafari AR view only. Star Walk 2 and Sky Tonight added calibration and alignment tweaks. **No app offers "align on a known star or the Sun/Moon" as the standard fix.** |
| 2 | **Usable view when the phone lies flat on a table** (configurable view, not just held up) | GoSkyWatch review asking for a more configurable view when flat on a table [S5]. | None found. Most apps assume the phone is held up. |
| 3 | **Real horizon (trees, buildings, terrain) used in rise/set and visibility** | AstraView's whole pitch is that others "assume a perfect 360-degree view" [S6]. Observer Pro builds on per-site horizons [S7]. Stellarium Mobile has no custom landscape import (Google Group Jul 2026) [S8]. | SkySafari (PNG import, no measuring tool), Observer Pro, AstraView (iOS only). Photo planners use DEM terrain. **No planetarium combines DEM terrain, a measured horizon and deep time.** |
| 4 | **Terrain-aware event visibility (sunrise/eclipse behind mountains)** | Spain 2026 eclipse: web tools eclipses.app and TresEclipses were built for it because the official app ignored terrain [S9, S10]. TPE 3D explicitly can't simulate eclipses [S11]. | eclipses.app (web, Spain only), TPE/PeakFinder (sun/moon paths only). |
| 5 | **Trustworthy deep-time accuracy, with the method stated** (Delta T, Julian/Gregorian, year 0) | SkySafari support threads on 3000 BC equinox sunrise, Delta T bug 500 BC–500 AD, BC lunar-phase mismatch [S12]. Stellarium BCE off-by-one bug [S13]. | Nobody documents this on mobile. SkySafari gives Julian Date entry only. |
| 6 | **Heliacal risings, lunar standstills, solstice azimuths as first-class tools** | Heliacal Rise exists only as a one-star (Sirius) indie iOS app, still in beta [S14]. Lunar standstill planning used TPE's declination table workaround [S15]. ArchaeoAR (iPad) is a book companion [S16]. | Very few. **Open niche.** |
| 7 | **User-defined objects and TLE import** | SkySafari feature board [S1]. | Desktop apps. Few phone apps. |
| 8 | **"Observed" flags across lists, open log formats (OAL)** | SkySafari board: indicator plus "unobserved" filter [S1]. No iOS OAL exporter found [S17]. | StarLog (Android) OAL. SkySafari partial. |
| 9 | **Typed numeric input instead of sliders/spinners** | Stellarium review: entering a 1377 mm focal length with two sliders is slow. Developer will "look into it" [S18]. | Most apps use spinners. |
| 10 | **Full names, less clutter** (full constellation names; hide mythological art) | SkySafari 8 Plus review: labels show "UMa" abbreviations [S19]. Star Walk 2 review: art blocks the view [S20]. | Partly configurable in SkySafari and Stellarium. |
| 11 | **No subscription / fair upgrade pricing** | SkySafari 8 reviews: no reason to upgrade without subscribing [S21]. Sky Tonight reviews: ads, most features paywalled [S3]. Star Walk 2: paid app then IAPs [S20]. Sky at Night: SkySafari has "no upgrade path" Plus→Pro [S22]. | One-time-purchase apps get praise (AstraView, Stellarium Plus lifetime). |
| 12 | **Android watch (Wear OS) and Android widgets** | Wear OS has only StarHalo and a near-empty 2025 app [S23]. Widgets on all the big Android planetaria unconfirmed or absent. | Apple-side only (Night Sky, Sky Guide). |
| 13 | **Gloves-on / touchless operation** | GoSkyWatch markets it. Night Sky Watch's raise and lower wrist [S5, S4]. | Rare. |
| 14 | **Phone EAA / plate solving on the phone** | Cloudy Nights EAA thread: "no app does EAA with a smartphone" [S24]. | SkySafari 8 Pro now plate-solves imports. |
| 15 | **Smoke-aware transparency, aurora alerts** | Astrospheric claims to be the only one integrating smoke [S25]. | Astrospheric only. |
| 16 | **Accessibility beyond VoiceOver labels** (sonification, haptics) | SpaceOver, research projects [S26]. | Almost none in mainstream apps. |
| 17 | **Planning time override** (plan imaging sessions for another date) | Cloudy Nights beginner thread [S24b]. | Common in big apps. A gap only in small ones. |

**Wishes that few or no apps meet (the strongest openings):** 2 (flat-on-table mode), 3+4
(terrain-aware horizon in a planetarium, especially with deep time), 5 (documented deep-time accuracy),
6 (heliacal and standstill tools), 1 (star-based alignment to fix compass error), 12 (Wear OS and
Android widgets), 8 (open log export).

---

## 4. Sources

Store listings and developer pages
- SkySafari 8 Pro, App Store: https://apps.apple.com/us/app/-/id6752672420
- SkySafari 8 Plus, App Store: https://apps.apple.com/us/app/skysafari-8-plus/id6752672698
- SkySafari 7 Pro (superseded notice): https://apps.apple.com/app/id1567658979
- SkySafari user guide (index, horizon, date/time, observations): https://userguide.skysafariastronomy.com/llms.txt ·
  https://userguide.skysafariastronomy.com/app-specific/settings-help/display-options-help/horizon-and-sky-help.md ·
  https://userguide.skysafariastronomy.com/app-specific/settings-help/time-and-coordinates-help/date-and-time-help.md ·
  https://userguide.skysafariastronomy.com/app-specific/observe-help/observations-help.md
- SkySafari Android / INDI-Alpaca: https://skysafariastronomy.com/skysafari-7-professional-astronomy-telescope-control-software-for-android.html
- Stellarium Mobile, App Store: https://apps.apple.com/app/id1458716890 · products page https://stellarium.com/products/#mobile ·
  telescope control https://stellarium-labs.com/telescope-control-in-stellarium-mobile-plus/ · FAQ https://www.stellarium-labs.com/blog/faq ·
  RASC comparison PDF https://rasc.ca/sites/default/files/Stellarium%20Mobile%20Product%20Comparison.pdf
- Star Walk 2 Pro: https://apps.apple.com/app/id892279069 · comparison https://starwalk.space/en/news/star-walk-2-or-sky-tonight-app
- Sky Tonight: https://apps.apple.com/US/app/id1570594940
- Sky Guide: https://apps.apple.com/gb/app/id576588894
- Night Sky: https://apps.apple.com/us/app/night-sky/id475772902
- SkyView Lite: https://apps.apple.com/gb/app/skyview-lite/id413936865
- Star Chart: https://apps.apple.com/us/app/id345542655
- Mobile Observatory (third-party listings): https://apkpure.net/mobile-observatory-3-0-beta-unreleased/com.kreappdev.mobileobservatorybeta · https://apps.appfollow.io/android/mobile-observatory-3-pro-astronomy/com.zima.mobileobservatorypro?country=ee
- Celestron SkyPortal: https://www.celestron.com/pages/skyportal-mobile-app · https://optcorp.com/blogs/astronomy/need-to-know-celestron-skyportal
- PhotoPills user guide: https://www.photopills.com/user-guide · Night AR https://www.photopills.com/user-guide/night/night-ar · Space.com review https://www.space.com/photopills-app-review
- Sun Surveyor: https://www.sunsurveyor.com/ · https://apps.apple.com/us/app/-/id525176875
- Sun Seeker / Moon Seeker (ozPDA): https://apps.apple.com/us/app/id330247123 · https://apps.apple.com/app/id375612556
- Planit Pro: https://apps.apple.com/app/id898876435 · forum https://www.fredmiranda.com/forum/topic/1957627/
- TPE: horizon https://photoephemeris.com/en/help/photo-ephemeris-web/using-photo-ephemeris-web-part-4-horizon · TPE 3D https://apps.apple.com/app/id1152829925 · 4.9 https://photoephemeris.com/en/news/whats-new-4-9 · lunar declination https://photoephemeris.com/en/help/photo-ephemeris-web/lunar-declination · AR https://photoephemeris.com/en-GB/help/tpe-for-ios/using-ar-in-tpe
- PeakFinder: https://apps.apple.com/app/id357421934
- Astrospheric: https://apps.apple.com/us/app/astrospheric/id1166046863 · tiers https://astrospheric.com/parts/Feature_Table.html
- Clear Outside: https://apps.apple.com/gb/app/clear-outside/id921555752 · https://apps.apple.com/app/id6755946435
- Heavens-Above: https://heavens-above.com/Mobile.aspx · https://apps.appfollow.io/android/heavens-above-pro/com.heavens_above.viewer_pro?country=lt
- ISS Detector: https://apps.apple.com/us/app/iss-detector/id1198597805
- AstraView: https://apps.apple.com/app/astraview/id6757986860
- Observer Pro: https://apps.apple.com/gb/app/observer-pro/id462392803
- GoSkyWatch: https://apps.apple.com/us/app/goskywatch-planetarium/id284980812
- Cosmic-Watch: https://apps.apple.com/ca/app/cosmic-watch/id971231853 · https://www.space.com/34761-clocks-and-calendars-cosmic-watch-app.html
- Seestar: https://apps.apple.com/us/app/seestar/id6447429891 · https://scopetrader.com/using-the-seestar-app/
- Telescopius: https://apps.apple.com/us/app/telescopius/id6479415751
- Totality 5.0 (AAS): https://aas.org/press/american-astronomical-society-big-kid-science-release-totality-50
- eclipses.app simulator: https://eclipses.app/en/ayuda/simulador · TresEclipses https://www.treseclipses.es/en/how-it-works · Total Solar Eclipse 2026 https://apps.apple.com/app/id6778520438 · IGN app https://datos.gob.es/en/applications/app-ign-eclipses
- Heliacal Rise: https://appshunter.io/ios/app/heliacal-rise/id6756533236 · https://developer.apple.com/forums/thread/810452
- ArchaeoAR: https://apps.apple.com/us/app/id1487444444
- Kemetic Calendar: https://apps.apple.com/us/app/kemetic-calendar/id1528450397
- SpaceOver: https://apps.apple.com/us/app/-/id6444027977 · AppleVis SkySafari 7 Pro https://applevis.com/apps/ios/reference/skysafari-7-pro
- StarHalo (Wear OS): https://www.appbrain.com/app/starhalo-astronomy-watch/com.videotropic.starhalo
- Sky at Night Magazine roundup (May 2026): https://www.skyatnightmagazine.com/top-astronomy-kit/best-astronomy-stargazing-apps
- Astronomy.com best apps 2025: https://www.astronomy.com/observing/best-astronomy-apps-for-stargazing/

User requests and complaints
- [S1] SkySafari Feature Requests board: https://support.simulationcurriculum.com/hc/en-us/community/topics/201239307-SkySafari-Feature-Requests (and ?page=2…20)
- [S2] SkySafari compass/gyro threads: https://support.simulationcurriculum.com/hc/en-us/community/posts/115000872787/comments/115000981227 · https://userguide.skysafariastronomy.com/app-specific/compass-and-ar-help
- [S3] Sky Tonight reviews: https://apps.apple.com/US/app/id1570594940
- [S4] Night Sky reviews: https://apps.apple.com/us/app/night-sky/id475772902
- [S5] GoSkyWatch listing and review: https://apps.apple.com/us/app/goskywatch-planetarium/id284980812
- [S6] AstraView listing: https://apps.apple.com/app/astraview/id6757986860
- [S7] Observer Pro listing: https://apps.apple.com/gb/app/observer-pro/id462392803
- [S8] Stellarium Google Group on landscapes: https://groups.google.com/g/stellarium/c/jOVZcF7w8c4/m/Mo_U5hESAgAJ · SEAC 2025 notes https://www.archeoastronomy.org/assets/downloads/slides/ast/ast-12_seac2025-stellarium-landscape-course-notes.pdf
- [S9] eclipses.app: https://eclipses.app/en/ayuda/simulador
- [S10] TresEclipses: https://www.treseclipses.es/en/how-it-works
- [S11] TPE 3D listing: https://apps.apple.com/app/id1152829925
- [S12] SkySafari deep-time threads: https://support.simulationcurriculum.com/hc/en-us/articles/231534607/comments/209630407 · https://support.simulationcurriculum.com/hc/en-us/articles/231537447/comments/209633587
- [S13] Stellarium BCE off-by-one: https://bugs.launchpad.net/bugs/1791441 · accuracy guide https://sources.debian.org/src/stellarium/25.4-1/guide/app_accuracy.tex
- [S14] Heliacal Rise: https://appshunter.io/ios/app/heliacal-rise/id6756533236
- [S15] TPE lunar declination: https://photoephemeris.com/en/help/photo-ephemeris-web/lunar-declination
- [S16] ArchaeoAR: https://apps.apple.com/us/app/id1487444444
- [S17] OAL tools: https://github.com/alexanderkrutov/openastronomylog · StarLog https://apkpure.com/starlog/jvc.starlog/amp · Observing Notebook https://apps.apple.com/app/id6775144000
- [S18] Stellarium Mobile review (slider input): https://apps.apple.com/app/id1458716890
- [S19] SkySafari 8 Plus review: https://apps.apple.com/us/app/skysafari-8-plus/id6752672698
- [S20] Star Walk 2 Pro reviews: https://apps.apple.com/app/id892279069
- [S21] SkySafari 8 Pro reviews and dev reply: https://apps.apple.com/gb/app/id6752672420 · Google group https://groups.google.com/g/sf-bay-tac/c/Yo8R247PuvA
- [S22] Sky at Night roundup: https://www.skyatnightmagazine.com/top-astronomy-kit/best-astronomy-stargazing-apps
- [S23] Wear OS search: https://www.appbrain.com/app/starhalo-astronomy-watch/com.videotropic.starhalo · https://appgoblin.info/apps/com.ikworks.skyscopeswear
- [S24] Cloudy Nights EAA thread: https://www.cloudynights.com/forums/topic/829839-mobile-phone-eaa-app-idea/ · [S24b] "Does this app exist?": https://www.cloudynights.com/forums/topic/786804-does-this-app-exist/ · SkySafari push-to: https://cloudynights.com/topic/870718-skysafari-push-to
- [S25] Astrospheric listing: https://apps.apple.com/us/app/astrospheric/id1166046863
- [S26] SpaceOver: https://apps.apple.com/us/app/-/id6444027977 · ESO accessible astronomy https://eso.org/public/blog/accessible-astronomy-2/
- Seestar rotation bug: https://bbs.zwoastro.com/d/22260-inquiry-regarding-touch-malfunction-after-screen-rotation · SkEye orientation: https://groups.google.com/g/skeye/c/a4KVYlOVnCs
