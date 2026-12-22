# Decisions

Newest first. Why a decision was made and when, so later sessions don't re-litigate it.

## 2026-12-18 Field geometry: per-site curvigram skylines, azimuth from two points, "a few steps away" (W21)

Review 2026-12-18 Part 2 items 11-13; feature gaps 2026-12 §3 #6 (second half, after Zotti et al.) and #10.

- **Curvigram: each sightline on the skyline of the site it was measured at.** The random-orientation test used the
  current site's skyline for structures within 0.01° (about 1 km) of it and their own altitude for the rest. Now the
  "skyline" options take, for each saved sightline, the saved site nearest its recorded position within 15 m
  (`Curvigram.SiteMatchM` = `SavedSites.SamePlaceM`, the GPS snap distance: stones tens of metres apart keep their own
  skylines; a sightline saved at a site has that site's exact position). Two fallbacks, as two options: its own altitude
  all round (as before) or a level horizon at 0°. A matched site with no skyline saved takes the fallback rather than
  being called level, because "no profile" means nothing was measured. Pasted rows have no position, so they take the
  fallback too; before, they took the current site's skyline (a guess that the paste was from there). Each row says which
  horizon it used (`OrientationInput.NullHorizonNote`: hover over the name; the copied table's new last column
  `test_horizon`; a summary line under the option). Saved skylines are parsed once and the same object reused, because a
  finished test is kept only while its inputs (skylines compared by object) are unchanged.
- **Azimuth from two points.** `PointPair.Solve`: Vincenty's inverse on WGS84 (the existing `Geodesy.Inverse`, already
  checked against Karney 2013 and GeodSolve) for the azimuth at A and the distance. ± is σ_az = atan(√(σA² + σB²)/d), each
  point's horizontal ± taken as its error across the line; a GNSS "accuracy" is a 68 % radius (about 1.5 per-axis σ), so
  this errs wide, which is the safe side. Above ±2° a warning says the points are too close for their ±. With both
  heights and both height ± stated, the apparent altitude of B from A's eye (A's ground + eye height, default 1.6 m): the
  exact two-point geometry on a sphere of the ellipsoid's radius of curvature along the line (Euler, R = MN/(N cos²α +
  M sin²α)) plus terrestrial refraction k·d/(2R) with k = 0.13 (Gauss's standard). Its ± is the height part
  atan(√(σhA² + σhB²)/d) and the distance part (the altitude's change for d ± √(σA² + σB²)) in quadrature; the day-to-day
  change of k is not added but stated (how much 0.1 in k moves the altitude), since any σ_k would be invented. The
  formulas use the 2 sin²(θ/2) form so short lines are exact. Heights are not guessed: a saved site's height is filled in,
  but its ± must be typed, and without both ± there is no altitude. A saved site's horizontal ± is its GPS accuracy when
  it has one, else blank to be stated (never carried over from the point picked before).
- **Method kind "two-points"** ("Two GNSS or surveyed points"), with a `PointPair` record on the method (both points with
  their ±, heights and labels; distance; whether the altitude came from the heights, with k and the eye height). Saved
  only while the azimuth and its ± are as filled and north is true (the altitude flag only while the altitude is as
  filled), like "Use view centre". The kind is set for that sightline but not remembered for the next. Older builds read
  the kind as Other and keep it (the field-log editor's rule). Four CSV columns at the end of the method columns
  (`point_from`, `point_to`, `point_distance_m`, `altitude_from_heights`); the full record is in the JSON and GeoJSON
  `measurement`. The methods paragraph has its own group (after map): how, the ± formula, the distances, and for altitudes
  the curvature/refraction model with k and the eye height.
- **The declination is for the place shown.** If A is more than 15 m from it, the card says so (switch to A's site to
  reduce it there) instead of silently changing the latitude.
- **"A few steps away?"** (`Archaeo.StepAway`/`FewSteps`): a foresight at distance D (typed, or filled from two points),
  seen from N m to the left/right of the line and N m back/forward (default N = 2 and 10 m): the azimuth turns by
  atan2(−across, D − along), the foresight's height above the eye is kept from the altitude and D (same curvature and k as
  above; inverse `PointPair.HeightFor`), the eye stays at the same height (level ground, stated), the latitude moves with
  the step, and δ is reduced with the panel's pressure and temperature. Shown as Δδ from the sightline (left·back,
  right·fwd) with Δaz in the row label; no ± (it is a sensitivity, not a measurement). A step reaching the foresight
  shows "—".
- No Preferences key was added (D and N are not remembered between sessions), so `BackupKeys.Settings` is unchanged.

## 2026-12-18 Flaky Core test fixed; QA polish (W20)
- **The flaky test** was `DeepLookImageTests.A_slow_server_times_out_as_needs_internet_and_cancelling_throws` (2 of 6
  runs before the fix, both "No exception was thrown"). Its cancel half used a caller token of 50 ms while the
  source's own 100 ms time-out was still set. Both timers are due by the time a loaded machine gets round to them, and
  the thread pool may run the time-out's callback first; the source then (correctly) reports a time-out, since only a
  cancelled caller token may throw. The cancel half now runs with a 10-minute limit, so only the caller can end it.
  The product code was right and is unchanged. Also: `DecanLayerSaveCompatTests` and `SavedSitesTests` clear the
  shared in-memory Preferences stand-in, so they joined the `FieldLogStore` collection (no parallel runs; their own
  locks only guarded their own class), and the decan test compares the AppLog error count before and after instead
  of expecting the shared log empty. After: 8 of 8 full runs clean.
- **Night red and the Milky Way.** app.css's filter (grayscale, sepia, hue-rotate −50°, saturate 6, brightness 0.75)
  maps a dark grey of luminance L to a red of about 2.27 L, up to L ≈ 84, where the red channel caps at about 191. So
  the dark sky and the faint Milky Way are lifted while bright stars are capped, and the band stood out more than in
  colour. Changing the global filter would dim every page; instead the sky view lays the Milky Way on at 1/2.27 of
  its strength under night red, so its red is no brighter than its grey was in colour.
- **Typed sites' time zone.** The app has no coordinates-to-zone lookup (no zone map is shipped), so a typed site
  starts from this device's zone, with a note under the list, instead of the zone of the site in use. Edit keeps a
  site's saved zone in its list (labelled) even when the device's list lacks it (an IANA id on Windows, LMT, a fixed
  offset), so it can be chosen again after trying another.
- **My lines labels** use a new placement (mode 3): beside the mark, else beside the line itself further along its
  screen direction, never on a leader slid sideways. Archaeo lines keep their leader placement.
- **Skyline ± band**: quads are skipped only within ~18° of the point straight behind the view (cos < −0.95, about 20
  screen radii out), not from 107° on, which is on screen in a wide view looking steeply down.

## 2026-12-18 Photos on sightlines (feature gap 3)
Gap report item 3 (`docs/research/feature-gaps-2026-12.md`: field guides ask for a photo looking each way along the
line). Owner default (§6 question 3): photos live inside the app and go out with the export. Code:
`AstroTool.Core/Sky/SightlinePhotos.cs` (records, names, export columns, safe file handling), `ImageFacts.cs` (EXIF
and size read from the bytes), `FieldBundle.cs` (ZIP layout and limit), `AstroTool/Services/SightlinePhotoService.cs`
(camera, picker, files), the field-log row editor, the two export panels and the sky page's Record toast.
Tests: `SightlinePhotoTests` (synthetic JPEGs built in the test, both byte orders).
- **Storage.** Files in the app's own data folder, `photos/`, named `sl-<UT yyyyMMddTHHmmss>-a<azimuth in 0.001°>-<n>.jpg`
  (the sighting's identity, as `FieldData.SameSighting` sees it; years outside 1–9999 use the JD in seconds). The
  number is one more than any used with that key in the folder or on the record, so a kept photo of a deleted
  sightline is never overwritten; saving refuses an existing name. Only names matching that pattern, directly in that
  folder and not links, are ever read or deleted (`SightlinePhotos.OwnPath`, `DeleteOwnCopy`).
- **Size.** MediaPicker's own processing (.NET 10): long side 2048 px, JPEG quality 85, turned upright with the
  orientation flag reset, metadata kept (not on Windows, where MAUI does not copy it). No image library added. Kept
  formats: JPEG, PNG, WebP (sniffed from the bytes; a HEIC that MediaPicker hands back unconverted is refused with a
  message); at most 25 MB a photo.
- **Record** (`Measurement.Photos`, left out of the JSON when null, so old logs load and save exactly as before):
  file, label, added time, taken time with its source (EXIF with its UTC offset; EXIF local clock only, kept as
  written, no UTC guessed; the phone's clock for a photo taken in the app; else "not recorded"), position with its
  source (EXIF GPS; for a photo taken in the app without GPS, the sightline's site; a picked photo without GPS: not
  recorded), size, bytes, camera or picked.
- **Labels:** "looking along the line" (default), "looking back", "the feature", or the user's words (one line, 80 chars).
- **Edits and survey sets.** Photos change only through AddPhoto/RemovePhoto; `Replace` keeps the stored photos, so a
  note edit begun before a photo was added cannot drop it. A photo finds its sightline by instance or same sighting, so
  editing the row while the camera is open is fine. Photos may be *added* to a member of a closed survey set (a photo
  changes no number) but not removed (its record stays as closed).
- **Deleting.** Removing a photo asks first, then deletes only the app's copy (a picked image's original is never
  touched). Deleting a sightline that has photos asks: "Delete, keep the photos" (first button, the default) or "Delete
  with its photos". Kept ones go to an orphaned list (`photoorphans.v1`, saved before the log so a photo is never in
  neither) shown under the field log, viewable, cleared one by one or all after a second confirmation. Clear() keeps
  photos the same way. Survey-set members still cannot be deleted.
- **Imports** bring no photo records (their files are not on this device); the files are not imported. A ZIP bundle
  cannot be imported yet (its GeoJSON can, as sightlines without photos).
- **Export.** A ZIP option in the field log ("ZIP: all three with the photos", `astrotool-export-field-data-bundle.zip`)
  and in each survey set (`astrotool-export-survey-set-bundle.zip`): CSV, GeoJSON, KML, `photos/`, README.txt and
  `photos-missing.txt` when a file was gone. The CSV gets `photo_files` and `photo_labels` after every other column
  (after the survey-set columns for a set); the GeoJSON gets `photoFiles` and a `photos` array after each sightline's
  other properties. The plain CSV/GeoJSON/KML exports are unchanged. Photos are stored in the ZIP, text deflated. Refused
  above 200 MB with a message (estimated from the file sizes before writing). Written with a new
  `ExportFiles.WriteStream` (same names, same temp-then-move rule, temp deleted on failure) so the ZIP is never held in
  memory; `WriteBytes` now goes through it.
- **Showing.** Thumbnails only in the open row's editor and full size in a viewer, as data URLs (the last 12 cached);
  the orphaned list shows labels, not thumbnails, to keep memory down. The collapsed row says "📷 N photos: labels".
- **Quick capture.** After ● Record in the sky view the toast carries "📷 Add photo": the camera opens for the sightline
  just recorded, label "looking along the line" (relabelling is not offered there; it can be done by deleting and
  adding in the field log).
- **Android:** `<queries>` for `android.media.action.IMAGE_CAPTURE` added to the manifest (Android 11+ package
  visibility); CAMERA permission was already declared; MAUI Essentials brings its own FileProvider.
- **Left:** importing a ZIP bundle with its photos; editing a photo's label; photos in the KML (a KMZ with images);
  thumbnails made smaller than the stored photo.

## 2026-12-18 Night basics: dimmer, night mode everywhere, tap sky to hide, sky edge to edge (feature gaps "Night and screen")
Gap report `docs/research/feature-gaps-2026-12.md` (Night and screen), `app-survey-2026-12/field-live-platform.md` §1,
`landscape-locks.md` §2–4, `user-wishes.md` #6. Code: `Services/ScreenDimmer.cs`, `Components/Sky/NightControls.razor`,
`Services/ScreenSettings.cs` (insets, tap setting, bars), `MainPage.xaml.cs`, `wwwroot/js/screen.js`, `app.css`, Home.
- **Dimmer: one level, two parts.** Any level above 0 puts the window's backlight at its lowest
  (`LayoutParams.ScreenBrightness = 0.01`, not 0: a few older devices switch the backlight off at 0); further steps add
  a black veil over the whole page, at most 85% so something always stays readable. The window value is only ever the
  platform minimum, never a computed "system level minus x", so the dimmer cannot raise brightness above the system's
  (reading the real level is unreliable with auto-brightness). Android drops a window's override when another app is
  in front, so leaving the app restores the phone's own brightness; it is set again on resume. Windows: veil only.
- **Dimmer independent of night vision**, persisted (`screen.dim`). Controls: ◐ in the sky view (a low strip with
  the night switch and the slider, so the sky shows the effect) and Settings › Display. Owner question queued: should
  it switch itself off by day or with night vision? Default: no, it stays as set.
- **Night vision completeness.** The CSS filter on `.astro-app` covers everything Blazor draws (panels, sheets,
  menus, toasts, tour card, photos, the camera `<video>`). Outside it: `<html class="night">` (js/screen.js) makes the
  root black and filters the error strip; remembered in localStorage so the next start's first paint is already
  black/red. The system bars cannot be tinted: in night vision they get dark icons on the page's black (MainPage
  background black, three-button scrim off), so a bar that shows gives off almost no light. Web view background black
  from creation (Android `SetBackgroundColor`, WebView2 `WEBVIEW2_DEFAULT_BACKGROUND_COLOR`) plus an inline style in
  index.html: no white flash. App theme forced dark (`UserAppTheme = Dark`) so the web view's system pickers
  (`<select>`, date, time) are dark rather than white; they and the keyboard still cannot be red.
- **Tap empty sky.** A tap with nothing under it first closes what is open (details sheet, a panel, the mode list);
  with nothing open it hides or shows the buttons. Not while the live sky asks something (calibration, bearing, gyro
  offer, skyline match). A touch that slid more than 6 px (now also in the live sky, where it was counted as a tap
  before) or was cancelled by the system (edge swipes) is never a tap. Setting `screen.tapsky` in Preferences, not in
  `SkyOptions`, default on (Settings › Display).
- **Clean view label.** In the live sky, "Live sky · Auto: held up" (· camera) faint at the bottom left; the compass
  ± chip was already in the heading line, which stays.
- **Edge to edge in full screen.** MainPage uses `SafeAreaEdges.None` while full screen is on (Android), `Container`
  otherwise (unchanged). The cutout comes from `ViewCompat.GetRootWindowInsets(decor).GetInsets(DisplayCutout)` in dp
  (= CSS px), read by js/screen.js through a static `[JSInvokable("ScreenInsets")]` at start, on full-screen changes
  and after every resize (again 350 ms later), into `--cut-l/t/r/b`; env(safe-area-inset-*) is not trusted in the
  Android web view. Rather than moving every control, `.astro-main` is padded by the insets on the sides the tab bar or
  rail does not cover (`--edge-*`), so all controls stay where they were relative to the page, and only the sky canvas
  and camera picture reach out under the cutout (negative offsets, `overflow: clip` with a clip margin). sky.js keeps
  names out of the strips outside the page's box. The unused `.status-bar-safe-area` is hidden so a web view that does
  report env() cannot push the app down.

## 2026-12-17 Gyro heading: anchored game rotation vector with an honest drift (feature gap 9)
Gap report item 9 (`docs/research/feature-gaps-2026-12.md`; `app-survey-2026-12/field-live-platform.md` §6.2: no
mainstream app falls back when the magnetometer is missing or disturbed). Code: `AstroTool.Core/Sky/GyroHeading.cs`
(pure maths, `GyroHeadingTests`), `SensorService` (game rotation vector, anchor, hand-over samples), Home's ☉, heading
panel and live bar, Settings' live-sky card.
- **Source switch** (`sensor.headingSource`, persisted): Compass (default, as before) / Gyro / Auto. Shown only where
  Android has a `TYPE_GAME_ROTATION_VECTOR` (gyro + accelerometer, no magnetometer); Windows never shows it. Auto is the
  compass; while the field check is at Warning it offers the gyro in the live bar (hand-over, ☉ anchor, bearing, Not
  now); nothing switches on its own. Not now waits until the field is back to "as expected". A phone with a game
  rotation vector but no compass (no `TYPE_ROTATION_VECTOR`) now gets the live sky, always on the gyro; until it is
  anchored north is unknown, the chip says "gyro: north not set" and ● refuses to record.
- **Anchor** = offset between the game frame's azimuth and true azimuth (true = game + offset), for the session only:
  dropped when the live sky stops, and when the game readings pause for more than 10 s (the app went to the
  background; the frame may have reset). Ways to anchor: (1) ☉ on the Sun, Moon, a planet or a bright star (the
  calibration flow; objects are looked for around the heading shown, or, with no usable heading, at the crosshair's
  altitude within 4° in any azimuth, and the user confirms the name; same refusals for > 70° altitude and tilt; sight
  sigma as the compass flow); (2) a known bearing: aim, Mark (game azimuth frozen), type the true azimuth and its ±
  (default ±0.5°, assumed); sigma = sqrt(±² + (aim / cos alt)²); (3) hand-over from the compass: the compass's offset
  against the game frame is sampled once a second while the field check says "as expected" (raw and shown) and the
  phone turns under ~10°/s; the hand-over takes the newest sample from at least 5 s before the raw check first left
  "as expected" (the shown level waits 2.5 s), at most 2 min old, with the compass's own sigma at that moment; (4) Match
  horizon on a terrain skyline re-anchors (±1.0°, as for the compass). A ☉ anchor also sets the tilt correction (same
  sensor either way); it never touches the compass correction or its calibration record.
- **Drift model** (stated, not measured): sigma = sqrt(anchor² + (rate × minutes)² + (1% × |net turn about the
  vertical since the anchor|)²). Rate = 1.0°/min, an **assumption**: Android publishes no bound for the game rotation
  vector ("allowed to drift by the same order of magnitude as the gyroscope drifts around the Z axis",
  source.android.com, sensor types); the Android 16 CDD §7.3.4 only strongly recommends a stationary gyro calibration
  error under 0.01 rad/s (34°/min) and §7.3.9 high-fidelity sensors under 0.002 rad/s (7°/min) — limits, far above
  what a phone with working online bias calibration does at rest; apps integrating the gyro during play saw 25–65° in
  under 10 minutes (Zhou et al., "Use it free", MobiCom 2014). 1% of the turn is an assumed gyro scale error (the CDD's
  high-fidelity gyro: ≤ 0.2% non-linearity; ordinary phones are not bound). The net turn is the signed twist about the
  vertical between successive game readings (swing–twist of q_new·q_old⁻¹), so turning back and forth cancels, as a
  scale error would. When two independent anchors (not hand-overs) are ≥ 2 min apart, the change in offset over the
  time is shown as a measured drift; it only ever widens the rate (max of assumed and measured), never narrows it
  (owner question below).
- **Chip and panel.** The chip reads "gyro ±4°, 4 min since Arcturus" (landmark / compass / skyline for the other
  anchors), same colour bands; the field-check ⚠ and its toast are left out while the anchored gyro is in use (the field
  does not affect it). The panel (now "Heading: …") has the Compass/Gyro/Auto switch and the three anchor buttons; its
  notes give the anchor, the drift so far split into time and turn, the measured drift if any, and "re-anchor".
- **Sightlines** on the gyro: kind `phone-gyro` ("Phone, gyro heading (no compass)", a phone kind, read-only in the
  log); `CorrectionSource` = "heading: gyro heading anchored on Arcturus (star sight, ±0.6°) at 2026-12-17 14:03 UT,
  4.0 min before; drift assumed 1.0°/min plus 1% of 95° turned" (+ tilt origin); magnetic model, declination and
  compass correction are null (none was used). The azimuth ± is the drift-inclusive sigma. The methods paragraph has
  its own sentences for them (and the compass ±1/±2° working-figure sentence now only for compass kinds). CSV/KML/
  GeoJSON columns are unchanged.
- **Owner questions (defaults applied):** is 1.0°/min a fair drift to assume (default yes; a lower figure only after
  measuring her phone: anchor on a star, wait 10 min still, anchor again and read the measured drift)? Should a
  measured drift smaller than the assumption be allowed to narrow the ± (default no)?

## 2026-12-18 North type on typed azimuths; Sun-sight instrument reduction (feature gaps 8 and 7)
Code: `AstroTool.Core/Sky/TransverseMercator.cs`, `Igrf.cs`, `NorthReference.cs`, `InstrumentReduction.cs`; Sightline
panel north selector and `Components/Sky/InstrumentReductionCard.razor` ("Reduce instrument readings…"). Tests
`TransverseMercatorTests`, `NorthReferenceTests`, `InstrumentReductionTests`.
- **North types.** True, magnetic, UTM grid, OS National Grid, Irish Grid, Irish Transverse Mercator. A converted
  sightline keeps the value as read, the type, the correction, its ± and its source in `SightlineMethod.North`; the
  measurement's own azimuth is the true one, so everything downstream (declination, curvigram, exports) is unchanged.
  The ± grows by the conversion's, added in quadrature (independent errors).
- **Grid convergence** from the Transverse Mercator projection itself (Krüger n-series to n⁶, Karney 2011), not the
  Δλ·sin φ approximation: exact for every purpose, so its ± is 0. Checked to 2 mm and 1e-8° against the OS guide's
  worked example and Geoscience Australia's GeodePy test point. No datum shift (OSGB36 or TM75 against WGS84 moves a
  place up to about 120 m; the convergence changes by about 1e-5°). No arc-to-chord correction (under 1″ below about
  10 km). The UTM zone comes from the site (Norway and Svalbard exceptions included) unless typed; the app warns when
  the site is more than 4° from the zone's meridian or outside the British or Irish grids' area.
- **Magnetic.** Two sources: the declination the survey states (typed, with its ±, default ±0.5°), or IGRF at the site
  for the reading date. IGRF ±: 0.5° from 1945 (NOAA's "generally within 30 minutes"), 1.0° before 1945 as a working
  figure (the early models are not definitive). Refused: dates outside the model (1900–2030 for IGRF-14) and NOAA's
  blackout zone (H < 2000 nT); warned: the caution zone (2000–6000 nT). `MagneticDeclinationDeg`/`MagneticModel`
  stay for the phone's WMM; a typed magnetic azimuth's declination lives in `North` only, so the methods paragraph
  does not say it twice.
- **IGRF-14 coefficient file not fetched (held for the owner).** Bundling it is a file download, which needs the
  owner's yes, and the worker had no way to ask. Everything else is in place: reader and synthesis (`Igrf.cs`, checked
  against closed-form fields), `scripts/fetch-igrf14.ps1` (checks the header and the 195 coefficient rows, prints the
  SHA-256), a conditional embedded resource in AstroTool.Core.csproj, and `AstroTool.Core/Data/IGRF-SOURCE.md`
  (source, licence, accuracy). Until then the app says the build has no IGRF coefficients and asks for the declination
  stated for the survey. Owner question: fetch igrf14coeffs.txt (about 50 KB of text from NOAA NCEI)? Default: not
  fetched.
- **Instrument mode.** Circle readings increase clockwise; orientation = the Sun's computed true azimuth (topocentric,
  the app's ephemeris) + limb offset − reading, circular mean over the sights. Limb offset asin(sin s / cos h); left and
  right as seen by eye facing the Sun. Orientation ± = max(scatter/√n, √Σσᵢ²/n), σᵢ² = pointing² + (azimuth rate ×
  time ±)²; a target's ± adds its own pointing ±. Defaults: pointing ±0.01°, time ±1 s, altitude ±0.02°. Readings in
  decimal degrees, d m s or gon; times on any clock with its offset from UT, the date on that clock; "Now" fills the
  phone clock. The vertical check (computed minus read Sun altitude) is shown, never applied. A target without a
  vertical reading takes its altitude from the loaded horizon profile (±0.2°), otherwise it is not saved. Sights above
  30° get a levelling warning. The set-up is kept in preferences (`instrument.session`) so an interrupted session
  survives a restart.
- **Saved record.** `SightlineMethod.Reduction` (method, number of sights, orientation, its ±, scatter, the target's
  circle reading, the sights as text). JSON and CSV changes are additive (11 CSV columns at the end; GeoJSON carries
  them in the embedded measurement record, no new flat properties; FieldData untouched).
- **Methods paragraph.** New sentences for north conversions (value, model, ±; grids: arc-to-chord not applied) and
  for Sun-sight reductions (set-ups, sights, scatter, orientation ±). An instrument sightline with a north record or a
  reduction is no longer described as "entered by hand as true azimuths".
- **Sun azimuth check.** Against an independent Meeus computation (ch. 25 low-accuracy Sun, checked on Example 25.a;
  eqs. 12.4 and 13.5): 0.002–0.008° apart at Stonehenge in 1992 and 2026, inside that Sun's 0.01°.

## 2026-12-18 Mixed-source horizons with per-source ± (feature gaps item 12)
Core: `AstroTool.Core/Sky/HorizonSources.cs` (HorizonLayer, storage, description), `HorizonProfile` (FromLayers,
UncertaintyAt, At, Spans, WithLayer/WithoutLayer/WithBase), `TerrainHorizon` (per-point ±). UI: Settings › Horizon
sources (`Components/Settings/HorizonSourcesPanel.razor`), Sightline › Horizon altitude here, Layers › Skyline ± band.
Tests `HorizonSourcesTests`, `TerrainHorizonTests.ProfileCarriesTheDemErrorOverDistance`.
- **Model.** A profile is a list of sources (layers), base first. The base covers the whole circle (interpolated across
  north, as a single profile always was); each later source overrides everything below inside its azimuth arc, and
  the later one wins where arcs overlap. A source's arc is given, or is the circle less the largest gap between its
  points; points evenly spread all round (largest gap ≤ 3 × the next) count as all round.
- **Blend.** Outside an overriding arc, over 1° (stored per profile), its edge altitude fades linearly into the source
  below. Outside, not inside: measured points stay authoritative over their whole span. The ± in a blend zone is the
  larger of the two. 1° is a judgement (short enough to keep the terrain where nobody measured, long enough to avoid
  a cliff at the join); not from a paper.
- **± lookup.** Between two points of a source, the larger of their ± (a point without its own takes the source's).
  Conservative, and avoids pretending the ± varies smoothly. Null = not stated, never shown as 0.
- **DEM ±.** atan(DEM vertical error ÷ distance of the skyline-forming point), computed per ray in TerrainHorizon (the
  distance is there). Default 16 m: SRTM's mission specification, 90 % absolute height error (Farr et al. 2007,
  Rev. Geophys. 45, RG2004); editable in the terrain panel. It treats the error at the skyline point as independent of
  the site's own height error; nearby errors are correlated, so it errs large close in, which is where Zotti et al.
  (2021) say methods disagree most. Sea horizons (ground clamped to sea level) still get the DEM ± — conservative; a
  later refinement could drop it there. Trees and buildings are not in the ± and the source text says so.
- **Storage, back-compatible.** `ToStorageText` writes the sources as `#` comment lines (`#AstroTool horizon sources 1`,
  `#layer …`, `#p az,alt[,±]`) followed by the merged `az,alt` lines. Every older reader (Parse skipped `#` lines
  already, KML/JSON site files, builds before today) gets the merged skyline; a profile with one source and no ± is
  still stored as plain text, byte for byte as before. Old data loads as one source of the kind its source text
  implies ("terrain model…" → terrain, "typed…" → typed, else imported, none → unknown). If the `#` lines do not
  parse, the plain lines are used. Stored separately (SavedSite.Horizon, the per-position preference) as before, so no
  new storage field and no migration.
- **Source text.** One source: its label, as before. Several: "mixed sources: <label> (<±>) at <ranges>; …", which
  is what Sightline method capture already records as the horizon source, so the methods paragraph states the sources
  per azimuth range with no change to SightlineMethod. A sightline whose altitude and ± were taken from the profile
  gets a note (`HorizonSources.FromProfileNote`) and the paragraph adds one sentence saying so.
- **New base keeps measured sources.** Saving a computed terrain skyline or importing a horizon file replaces the
  base and keeps measured sources on top (`WithBase`): recomputing the terrain must not throw a survey away. Pasting a
  whole profile in the text box still replaces everything (its text is the merged skyline); pressing "Use this
  profile" on the unchanged box no longer flattens the sources into one typed source.
- **Sightline.** "Horizon altitude here" now also sets the ± from the source in force (rounded up to 0.001°) and keeps
  both following the azimuth until the altitude or ± is typed over. The readout under the buttons shows the skyline
  altitude, ± and source at the current azimuth.
- **Sky view band.** Off by default (Layers › Skyline ± band): a near terrain skyline gives a wide band (16 m at 200 m
  is ±4.6°), honest but alarming before the owner has seen it. One faint quad per degree from the 1° ground table;
  quads with a corner well behind the viewer are skipped.
- **Not done.** skyscapeR export still writes az,alt only (createHor's alt.unc may take a vector; not checked);
  photo-panorama sources; per-source vegetation toggle ("today's trees" vs bare earth).

## 2026-12-17 My lines, bearings to places, "Which days?" (feature gaps 11 and 5)
Layers › My lines (`Components/Sky/MyLinesPanel.razor`, `AstroTool.Core/Sky/SkyLines.cs`, drawn by `drawMyLines` in
`sky.js`), bearings (`AstroTool.Core/Sky/Geodesy.cs`), Sightline › Which days? (`AstroTool.Core/Sky/WhichDays.cs`).
Tests `SkyLinesTests`, `GeodesyTests`, `WhichDaysTests`.
- **Kept in the sky options** (`SkyOptions.UserLines`, `MyLines`), like the instruments, so they save with the layers and
  older saves load with none. No limit on the number (Stellarium's ArchaeoLines has two of each kind).
- **Drawn from the frame, like the archaeo lines.** C# builds each line as (azimuth, airless altitude) points; the
  renderer refracts. A declination circle in the horizon frame depends only on latitude, so it is fixed on the equator
  of date and the stars precess past it; no parallax (it is a star's declination). Altitude lines are typed as
  apparent altitude (what a clinometer reads) and drawn at the true altitude below it. Cache key: place, skyline and
  the lines' contents (`SkyLines.Signature`); the frame's `Same` list carries `myLines`.
- **Look:** six colours clear of the gold/silver archaeo lines, the cyan crosshair and the pink track; declination
  solid, azimuth dashed, altitude dotted, bearing dash-dot; square markers (archaeo ones are rings). Labels queue at
  priority 1.5 (after archaeo, before bright stars) with the archaeo lines' "above the point, on a leader" placement, so
  the two sets share space rather than overprint. Declination lines are labelled where they meet the skyline with that
  azimuth (or at upper culmination if they never cross it), azimuth lines 4° above the skyline, altitude circles at N,
  E, S and W.
- **Bearings: Vincenty's inverse on WGS84** (Survey Review 1975), not Karney's algorithm: about 60 lines instead of a
  port of GeographicLib, and sub-millimetre for the distances that matter here. Its known failure (nearly antipodal
  points) returns null and the panel says "no bearing" rather than drawing a wrong line. Checked against Karney 2013
  (J. Geodesy 87, 43–55) Tables 2 and 3 and GeodSolve's JFK–Changi example. The bearing is geodetic; the panel notes
  that a gravity-levelled theodolite differs by the Laplace correction (arcseconds, up to ~0.01° in mountains).
  Shown to 0.01°, distance in km. Typed coordinates only (there is no saved-sites list yet; item 4 will add one).
- **Which days?** For the Sun-limb declination the panel already computes (chosen limb; default centre, as the target
  matching uses), it finds every instant in the chosen year when the Sun's apparent geocentric declination (true
  equator of date) equals it, by daily samples with the solstices put in exactly and bisection, then picks the
  almanac sunrise or sunset (azimuth < 180° = rising) nearest in declination, and gives its date on the observer's
  clock and calendar, the Sun's δ and λ☉ there. The ± range is the sightline's horizon-point range shifted by the limb
  offset; it is reported as the first and last sunrise inside it, and flagged when it takes in the solstice (both
  dates then share one range). The year follows the sky's shown year.
- **Moon reach on the mean model:** monthly extremes ε + i·cos Ω with i = 5.145° and the ±0.15° wobble; reached every
  month if |δ| ≤ ε − i, else within ±acos((|δ| − ε)/i)/19.3413 years of each major standstill, else only with the
  wobble (≤ ε + i + 0.15°), else never. The next major standstill after the shown date comes from
  `TimeJumps.Standstill` (engine search, not the mean model). Uses the Moon-centre (parallax-corrected) declination
  for the same limb.

## 2026-12-17 Saved sites with their own horizons; site and horizon exchange (feature gaps 4 and 10)
A list of saved sites replaces the single saved place (`AstroTool.Core/Sky/SavedSites.cs`,
`AstroTool.Core/Services/SiteStore.cs`, `AstroTool.Core/Sky/HorizonFiles.cs`; Settings › Observer › Saved sites and
the horizon card's "Import or export"; the place name at the top of the sky view opens a picker; tests
`SavedSitesTests`, `HorizonFilesTests`).
- **Storage: one JSON file, not Preferences.** `sites.v1.json` in `FileSystem.AppDataDirectory` (DEM horizons run to
  1,500 points, so dozens of sites would be megabytes in SharedPreferences). Written to `.tmp` and moved over the old
  file; the previous version is kept as `.bak`. An unreadable file is moved aside as `.unreadable-<time>` (never
  deleted) and the `.bak` used. Only files with these names in the app's own data folder are written.
- **Migration, once, read-only.** With no list file and no backup, the old `observer.location.v1` site and the horizon
  under its position key (`horizon.v1.{lat:F3},{lon:F3}`, with `horizonsrc.` + key) become the first site, which is
  made current. The old keys are never removed. `observer.location.v1` is still written with the current site, so
  alerts (`LocationService.Saved`) and an older build keep working. A site without a horizon that sits where an old
  per-position horizon was saved takes it over the first time it is used.
- **Places that are not saved sites keep the old per-position horizons.** Tours and places opened from tools still
  load by position. `SetHorizon` writes the position key as before, and also the site record when the place shown is
  the current saved site. "↩ My site" now restores the horizon that was showing, not a re-read by position.
- **Adding sites.** GPS, a preset or typed coordinates add a site and switch to it. A site with the same name within
  15 m is used instead of a copy. GPS switches to a saved site within max(30 m, the fix's stated accuracy) rather than
  adding a near copy. "Save as a site" keeps a guest place (with the horizon shown) as a site.
- **Editing.** Name, height, time zone and notes can be changed; the position cannot (it would part the site from its
  horizon). For a new position, add a new site.
- **Deleting.** Delete asks first and says the horizon goes with the site and the field log's sightlines are kept.
  The site in use cannot be deleted (switch first), so there is always a current site once one exists. Deleting never
  touches the field log or the old per-position keys.
- **Import only adds.** KML and CSV imports are previewed. A site with the same name (case and outer spaces ignored)
  within 15 m of a saved one, or of an earlier row of the same file, is skipped and listed. No saved site is changed.
  KML is read from Point Placemarks only. Position and height come from ExtendedData when present (our own and the
  field log's KML), else from `coordinates`. Notes come from ExtendedData, else the description as plain text. The
  horizon comes from ExtendedData `horizonProfile`, so the field log's KML site also imports with its skyline. CSV has
  the columns name, latitude_deg, longitude_deg, height_m, time_zone, notes. Spreadsheet headers are matched by name
  (lat, lon, elevation and so on). Without a header the column order is assumed. A semicolon file with decimal commas
  is reported, not guessed. DTDs in KML are refused.
- **Stellarium format (cited).** Stellarium User Guide, "Landscapes" (`guide/ch_landscapes_gz.tex`): polygonal type,
  `polygonal_horizon_list`, `polygonal_horizon_list_mode` (azDeg_altDeg, azDeg_zdDeg, azRad_altRad, azRad_zdRad,
  azGrad_altGrad, azGrad_zdGrad), `polygonal_angle_rotatez`, `[location]` with DMS latitude/longitude ("+48d38'3.3"").
  The sign of rotatez comes from Stellarium's reader, `Landscape::createPolygonalHorizon` (src/core/modules/Landscape.cpp):
  internal az = 180° − rotatez − list az, so a point's compass azimuth is list azimuth + rotatez. That reader skips
  '#' lines and splits on white space; we also accept commas, semicolons and tabs. (Its mode list contains
  "azGrad_zdGrad" twice, so azGrad_altGrad probably fails in Stellarium itself; we read it as the guide documents.)
- **Stellarium export.** A ZIP with one folder (the site's slug) holding landscape.ini and horizon.txt (comment lines,
  then "az alt" in degrees), with `polygonal_angle_rotatez = 0.00001`. That is the guide's fix for vertices at exactly
  0/90/180/270°, and skyscapeR's exportHor uses the same value. Reading our own file back applies the 0.00001° too. The
  `[location]` uses decimal degrees with a "d" (as skyscapeR writes), the height and an IANA time zone (Windows ids
  converted).
- **PeakFinder is supported through its Stellarium export.** skyscapeR 2.0.0's importPeakFinder (R/peakfinder.R)
  documents PeakFinder's "Export, Horizon for Stellarium" as a ZIP with landscape.ini and horizon.txt, so the Stellarium
  reader takes it. The file is named PeakFinder when "peakfinder" appears in the ini or list. A 0 m site height is
  flagged, as skyscapeR does. PeakFinder's SVG export is not read: it has no altitude calibration of its own.
- **HeyWhatsThat.** Its Stellarium download is read like any landscape ZIP. Its `api/horizon.csv` (the file skyscapeR's
  downloadHWT reads; header checked on a live fetch 2026-12-17: "bin bottom", azimuth, altitude, "distance (m)",
  latitude, longitude, "elevation (m amsl)") is read with each row's own **azimuth** column (the skyline point's
  direction), not the bin bottom that skyscapeR uses. The difference is at most one bin (0.125°). A HeyWhatsThat CSV
  pasted into the horizon box is now read by its header; before, its first two columns (bin, azimuth) would have been
  taken as azimuth and altitude.
- **skyscapeR export.** A CSV with the header `az,alt`, degrees, and no comment lines (R's read.csv does not skip
  them), for `createHor(h$az, h$alt, alt.unc = …, loc = c(lat, lon, elev))` (skyscapeR 2.0.0 R/horizon.R). createHor
  interpolates linearly, as we do. alt.unc is left to the user and the card says so.
- **The source is recorded.** Imports set the profile's source to the maker, file kind, list file, mode, rotation, file
  name and date, for example "PeakFinder horizon, Stellarium polygonal landscape "…" (horizon.txt, azDeg_altDeg),
  imported from x.zip 2026-12-17". Sightlines and the methods paragraph pick it up.
- **Wrong place warning.** An imported landscape whose `[location]` is more than 200 m from the place shown gets a
  warning before it can be used. It is not refused: a nearby viewpoint is sometimes what is meant.
- **Fixtures are synthetic.** HeyWhatsThat's and PeakFinder's terms do not clearly allow keeping their output in the
  repository, and Stellarium's landscapes are GPL. `Fixtures/horizons/README.md` says which documented layout each file
  follows.
- **Exports.** `ExportFiles` now takes named stems (`astrotool-export-sites.kml`,
  `astrotool-export-horizon-<slug>.zip`, `astrotool-export-horizon-<slug>-skyscaper.csv`). The stems are lower-case
  letters, digits and hyphens only, in the cache folder, written via `.tmp`. They go out through the field log's share
  path (`Services/FileTransfer.cs`).
- Not done: a site bundle for Zenodo (gap 10's third point), per-segment horizon sources, and editing a site's position.

## 2026-12-17 Survey sets (gap report item 14: guarding against selection bias)
A survey set is a named group of field-log sightlines whose inclusion rules are written before measuring
(`AstroTool.Core/Sky/SurveySets.cs`, `SurveySetExport.cs`; store `Services/MeasurementStore.cs`; UI
`SurveySetsPanel.razor` in the Field log card, set input in `CurvigramCard.razor`; tests `SurveySetTests`). BAJR 2024
(Oswald's roundhouse doorways: a solar pattern appeared only after dropping the structures that did not fit) is the
reason; Silva 2017/2020 and Abril 2022 on proper nulls are why the test must run on the whole set.
- **Membership lives on the sightline** (`Measurement.Survey`: set id, wall-clock time it joined, optional exclusion
  with reason and time), left out of the JSON when null, so a log without sets saves byte for byte as before. Sets and
  the active set are saved under their own key (`surveysets.v1`); an old install has none and loads unchanged.
- **Wall-clock times, not sky time.** A sightline's `Ut` is the sky's time (it can be time-travelled), so "rules
  written before the first measurement" compares the rules' UTC timestamp with the members' join times.
- **Rules are structured free text**: area, structure type, axis, measured by, survey started (typed, defaults to
  today), criteria. Every field may be blank; the paragraph then says "not recorded". Rules can be amended while the
  set is open; every version is kept with its time, and the paragraph states the original, each amendment's time and
  how many sightlines had joined by then, and the final text.
- **Nothing in a set is deleted.** The store refuses `Remove` for a member, `Clear` keeps members, the field log hides
  the delete button for them. Exclusion needs a non-blank reason; it can be taken back while the set is open, and the
  set's event list keeps both (the paragraph counts reversals).
- **Closed = read-only**: no joins, exclusions, renames, amendments or edits of member sightlines (`Replace` refuses);
  closing cannot be undone; export and the paragraph still work. Closing the active set leaves no set active.
- **One active set at most**; a new set becomes active at once. "Stop adding" pauses without closing.
- **Imports join no set** (`SurveySets.ForImport`): a set's rules and timing belong to the log that measured them, and
  an imported sightline was not measured under these rules. Set definitions do not travel between devices yet.
- **Curvigram with a set**: input is every included member; pasted rows and hand-picking are off; excluded members are
  drawn as grey dashed ticks above the rug and listed with reasons; the test result carries "Tested on the N included
  sightlines of survey set … : M measured, k excluded (reasons)". In the ordinary (field log) mode the card now warns
  when sightlines are left out by hand, and the test result says so (no reason recorded).
- **Methods paragraph for a set** = set sentences (name, rules, timing) + the ordinary paragraph over every member
  (excluded ones were measured the same way) + counts and reasons + open/closed.
- **Export**: CSV and GeoJSON of every member (excluded too), the field log's columns first, then `survey_set,
  survey_rules, survey_rules_written_utc, survey_rules_versions, survey_set_closed_utc, joined_utc, included,
  exclusion_reason, excluded_utc` (rules repeated per row so each row stands alone in a spreadsheet). GeoJSON adds
  `astrotool.surveySet` (all rule versions, counts, reasons, events) and five properties after `measurement` on each
  sightline; it still imports back as ordinary sightlines. Files are `astrotool-export-survey-set.{csv,geojson}`
  (`ExportFiles` gained a fixed list of two stems). No KML for sets (not asked; the field log's KML remains).
- FieldData.cs is untouched (the set export post-processes its GeoJSON), to keep clear of the saved-sites branch.

## 2026-12-17 Event-stepping time controls (feature gaps 5 and 13)
The Time panel gains ◀ [step] ▶, ◀ [event] ▶, an "in year X" line and the Sun's longitude λ☉ beside the date
(`AstroTool.Core/Sky/TimeJumps.cs`, `TimeSheet.razor`; tests `TimeJumpsTests`).
- **Exact for the era by searching, not by adding periods.** "Lunar month: same phase" searches the Moon's elongation;
  "Tropical year: same λ☉" searches the Sun's apparent longitude (so it is the year of that point of the orbit, not a
  mean year); solstices, equinoxes and cross-quarters are the Sun at 0°/90°/180°/270° and 45°/135°/225°/315° of
  apparent longitude. Only two steps are fixed: the day (24 h of UT) and the sidereal day, 1/1.00273781191135448 UT
  days (the IERS Earth Rotation Angle rate, Conventions 2010 eq. 5.15). UT is Earth rotation, so that period holds at
  any epoch (the Earth's slowing is in ΔT); it is the stellar day, 8 ms longer than the equinox sidereal day, since the
  point is "the stars stand where they stood". The mean synodic month is offered as a fixed 29.530588861 d (Meeus
  eq. 49.1) and named "mean".
- **Cross-quarters by longitude, not by time.** The menu's cross-quarters are λ☉ 45° etc.; the halfway-in-time days
  stay in the sightline tools (`Archaeo.TimeMidpoints`). Their labels say "λ☉" via the group label.
- **Standstills from the lunar-extremes engine.** The node's longitude is read from the engine at its next ascending
  node; its mean regression (19.3413°/yr) only places a two-year window around the passage of the equinox; the jump
  goes to the largest (major) or smallest (minor) northern monthly extreme in it and the note gives the southern one,
  with moonrise azimuths on a level horizon. Matches `LunarExtremesTests` (7 March 2025, +28.72°).
- **Risings are on a level horizon** with standard refraction (the almanac convention, as `EventEngine`), not the
  terrain horizon; the note says so. Heliacal stepping uses `Heliacal.Find` (classical arcus visionis, default for the
  magnitude). Find samples one moment a day from its start, so its answer could move by a day with the start; every
  heliacal jump re-finds its answer from a start half a day before a rising about two weeks earlier, so stepping
  forward then back returns to the same day.
- **"In year X"** follows the date fields: historical year plus CE/BCE, on the panel's calendar and the observer's
  clock. It gives the event inside that calendar year; in deep time that can be far from the month the name suggests
  (the December solstice of 9000 BCE falls on 24 February, Julian). A 365-day year can hold none: the nearer is shown
  and the note says so.
- **λ☉ always shown in the Time panel**, not in the time bar (no room in portrait); for the fields' date, so it
  updates while typing. The ±1 day / ±1 year chips gave way to the step row (the old "year" was a fixed 365.2422 d).
- **Steps and jumps pause the clock and keep the panel open**, so ▶ can be pressed again. They start from the exact
  instant, not the minute shown in the fields, until the fields are edited.
- UiActions: `timeStep` {step, dir}, `timeJump` {target: TimeTarget name, "Rising", "HeliacalRising" or "Lon:45";
  dir; id}, `seasonOfYear` {year (astronomical), lon}.

## 2026-12-17 Sightline methods recorded, editable notes, methods paragraph
Gap report items 2 and 3 (`docs/research/feature-gaps-2026-12.md`; Romain 2025: papers rarely give the instrument, the
declination value and source, the datum).
- **Storage.** `Measurement` gains an optional `Method` (`SightlineMethod`, Core/Sky/SightlineMethod.cs): kind
  (phone-sensor, phone-sun-calibrated, instrument, map, other), instrument/device, magnetic model and the declination
  applied, heading and tilt corrections and where they came from, position source, GPS accuracy, datum, horizon source,
  app version. Null = not recorded; null fields (and a null method) are left out of the saved JSON, so a log without
  methods saves byte-for-byte as before and `FieldDataSaveCompatTests` still holds. Older builds ignore the new key when
  reading (tested), but would drop it if they re-saved the log. Same key `measurements.v1`, no migration.
- **Phone sightlines (● on the sky page)** fill it in automatically (`SightlineMethodCapture.Phone`): DeviceInfo maker and
  model, "World Magnetic Model, via Android GeomagneticField on Android N" and the value in use (on a platform without
  it: "none available…, no declination applied"), the corrections and their origin with UT time, GPS accuracy (new
  `ObserverLocation.HorizontalAccuracyM`, set by Use GPS; a site named "GPS …" from before counts as GPS without
  accuracy), datum WGS84 only for a GPS fix (typed coordinates: datum not recorded), the horizon profile's source.
- **Correction origin.** `SensorService` keeps `HeadingCorrectionOrigin` / `TiltCorrectionOrigin` (Preferences) set by
  `SetHeadingCorrection(deg, origin)` (the one-argument form says "Sun sight", its only caller today) and
  `SetCorrections(…, origin = "horizon match")`. A level-horizon match leaves the heading as it was and keeps its origin.
  Corrections set before this have origin null → "source not recorded". **For the compass worker:** a calibration on a
  star, the Moon or a planet should call `SetHeadingCorrection(deg, "Moon sight")` etc.; only an origin starting
  "Sun sight" makes the kind phone-sun-calibrated.
- **± from the method.** Phone: azimuth ±1.0° after a compass correction (Sun sight or skyline match, as before), ±2.0°
  with no correction at all (was ±1.0°: an uncorrected phone compass scatters 2–3° against a conventional one, Tavani
  2022 and the Geospatial Research tests in the archaeo survey); altitude ±0.5° (unchanged). Typed: the observer's own.
  Old records keep their values. Owner question queued: is ±2° right for an uncorrected phone? (default: yes).
- **Horizon source** sits beside the profile (`horizonsrc.` + the profile's key; `HorizonProfile.Source`): terrain
  results record the DEM (AWS Terrain Tiles, Terrarium mosaic), distance, k, eye height and date; a profile saved from
  the text box is "typed or pasted profile" unless it is the terrain tool's own CSV. Profiles saved earlier: "saved
  profile (source not recorded)".
- **Typed sightlines.** The Sightline panel asks "Measured with" (instrument / map or imagery / other) and "Instrument,
  or map and date", remembered between sightlines; no declination is assumed for them.
- **Field log UI** (new `FieldLogList.razor`, the Tools page only swaps its loop for it): tap a row to edit the note and
  ±; ± changes re-reduce the declination range (`Measurements.WithErrors`); method fields are editable for typed and old
  sightlines but shown read-only for phone ones (what the app recorded stays as recorded). Tick rows for the paragraph;
  none ticked = the whole log.
- **Methods paragraph** (`MethodsParagraph.Write`): plain sentences in the manner of a JSA methods section, grouped by
  method; says "not recorded" for any missing fact, quotes the old free-text source notes for sightlines with no method,
  and names the software (this version, Astronomy Engine with the DE441 long-term fit, the ΔT model in use now,
  Bennett 1982 with the recorded atmosphere). It never states a declination, datum or instrument that was not stored.
- **Exports.** CSV: 12 columns after `temperature_c` (method … app_version; empty = not recorded). KML: matching
  ExtendedData after `temperatureC`, and a "Method:" line in the description. GeoJSON: flat properties (null = not
  recorded) plus the method inside `properties.measurement`, which import reads back; import checks ranges and keeps a
  kind it does not know. There is still no CSV or KML import (none existed).

## 2026-12-17 Calendar converters (gap report item 15)
A Calendars card on Tools converts a day both ways: Maya (Long Count, Tzolk'in, Haab', Lords of the Night), Egyptian civil
with the Sothic relation, Roman (Kalends/Nones/Ides, AUC), Hebrew (fixed) and Islamic (tabular). Core:
`DayCount`, `MayaCalendar`, `EgyptianCivilCalendar`, `Sothic`, `RomanCalendar`, `HebrewCalendar`, `IslamicCalendar`;
tests `CalendarConverterTests`.
- **Licence.** Written from the rules themselves (cycle lengths, the molad and postponements as Maimonides states them,
  the 30-year Islamic leap scheme, the Nabonassar anchor); no code from *Calendrical Calculations* or Stellarium was read
  or copied. Day numbers are JDNs (the JD at noon), not R&D's fixed day numbers.
- **Days are matched by daylight.** Each calendar's day is the one current at noon of the civil day. The Hebrew and
  Islamic days begin at the previous sunset, the Egyptian at dawn (Parker 1950), the Roman at midnight; the Maya day's
  start is unknown. The card says so rather than pretending to a boundary.
- **Maya.** Correlations 584283 (GMT, default), 584285 (Lounsbury), 584286 (Martin & Skidmore 2012) and a free value;
  the line always names the one in use and its base date. The Long Count before the base is written as the previous
  era up to 13.0.0.0.0 (the Maya practice), and entry has an era choice, because "13.0.0.0.0" is both the base and
  21 Dec 2012. Attribution of 584285 to Lounsbury 1982 and 584286 to Martin & Skidmore 2012 and the Kennett et al.
  2013 radiocarbon result are from memory, not re-read this session. Pakal's death date was checked only by its
  Calendar Round (6 Etz'nab 11 Yax, correlation-free): sources found online disagree on its Julian/Gregorian day
  (26 or 28 Aug 683 Julian depending on the correlation, and which calendar they quote is not always stated).
- **Egyptian.** Anchor: Nabonassar 1, 1 Thoth = 26 Feb 747 BCE (JDN 1448638). Checked on Censorinus 21.10 as printed on
  LacusCurtius: 1 Thoth = a.d. XIII Kal. Aug. (20 July) in 139 CE and a.d. VII Kal. Iul. (25 June) in 238 CE; both come
  out exactly. (Some modern summaries say 21 July for 139; the edition read says XIII, which is 20 July.) Earlier dates
  assume an unbroken 365-day count; the card says this is an assumption.
- **Sothic.** Uses the app's classical arcus visionis rising (default AV by magnitude, 10° for Sirius after rounding),
  at the current site or Alexandria, Memphis, Thebes, Elephantine. The nearest coincidence quadrennium is found
  arithmetically for the rising's Julian date and refined by recomputing the rising at that epoch until it settles.
  Alexandria, AV 9°, 139 CE: rising 20 July = 1 Thoth Nab. 887, quadrennium 136–139 CE (tested).
- **Roman.** Default proleptic Julian (the app's own dates), with "As kept (Bennett 2003)" as the option: Roman 1 Jan
  45 BCE = 31 Dec 46 BCE, leap years 44, 41 … 8 BCE, aligned from 25 Feb 1 BCE, quadrennial from 4 CE. The parameters
  were read from the table of reconstructions in Wikipedia's "Julian calendar" article (which cites Bennett), not from
  Bennett's paper. With it the Ides of March 44 BCE is 14 March 44 BCE proleptic Julian. Before 45 BCE no conversion
  under Bennett (the Republican calendar has no rule). In a leap year 24 Feb is shown as "a.d. bis VI Kal. Mart.".
  Quinctilis → Iulius from 44 BCE, Sextilis → Augustus from 8 BCE.
- **Hebrew.** Fixed calendar from the molad BaHaRaD and the four dehiyyot. Agrees with .NET's `HebrewCalendar` on every
  year AM 5344–5998 (new year, year length, every month length) and with published holiday dates 2023–2026. One of my
  own expected values was wrong (Hanukkah 5785: 25 Kislev is 26 Dec 2024, the first candle on the evening of the 25th);
  the code was right.
- **Islamic.** Tabular, leap years 2, 5, 7, 10, 13, 16, 18, 21, 24, 26, 29; civil epoch (Friday 16 July 622) by default,
  astronomical (Thursday 15 July) as an option. Matches .NET's `HijriCalendar` (adjustment 0) on every day from AH 1 to
  9998 CE with the astronomical epoch. The card says the observed calendar depends on the crescent and links to the
  Lunar crescent card. Doggett (Explanatory Supplement 1992, ch. 12) cited from memory.
- `AstroTool.Core.Sky.HebrewCalendar` shares its name with `System.Globalization.HebrewCalendar`; files that import both
  namespaces need an alias (`@using HebrewCalendar = AstroTool.Core.Sky.HebrewCalendar` in the card).
- Not done: Calendar Round entry searches only near the shown day (±26 years); no Aztec, Coptic, Persian or Chinese
  calendars; no Dresden Venus-table check against heliacal Venus under each correlation (a gap the survey noted).

## 2026-12-17 Compass trust pack: calibrate on any object, heading quality, magnetic anomaly check
Gap report item 1 (`docs/research/feature-gaps-2026-12.md`). Code: `AstroTool.Core/Sky/CompassTrust.cs` (pure maths,
`CompassTrustTests`), `SensorService` (Android readings), Home's ☉ and "compass ±N°" chip, `CompassDetails.razor`
(live-sky panel and Settings card).
- **Calibrate on any object.** ☉ looks for the Sun, Moon, Mercury to Saturn and stars of V ≤ 2.1 (Polaris just in)
  near the crosshair as the screen shows it (corrected heading): within 30° for the Sun and Moon, 10° for the rest,
  nearest first, up to three. Places are apparent and topocentric with standard refraction (`SkyEngine.Place`,
  `StarProjector`), as the sky view draws them, at the real time now (not the view's time-travel time). Stars are left
  out while the Sun is up. The user confirms the name ("Calibrate on Arcturus? heading +3.2°, tilt −0.4°") or picks
  one of the other names; nothing is saved before that. The heading and tilt corrections are the object's place minus
  the raw readings frozen at the tap; roll is kept. Refused: objects above 70° (azimuth error grows as 1/cos alt),
  heading more than 30° off (the old Sun limit, quoted in the tours) or tilt more than 8° off (more likely the wrong
  object). Below 3° altitude only the heading is set (refraction too uncertain for the tilt). The Sun case gives the
  same number as `Measurements.SunSightCorrection` (tested).
- **Sight sigma.** 0.5° / cos(alt) with the camera picture (Sunpass, Applied Optics 61(6) 2022: 0.5° typical for a
  phone camera Sun sight), 1.0° / cos(alt) for a window sight (assumed: no picture to centre on). Horizon match with a
  terrain skyline counts as a calibration of ±1.0° (assumed; DEM skylines are ~0.5° in height, Muratore et al. 2023);
  a level-horizon match changes no heading and is not recorded as one.
- **Magnetic check thresholds.** Measured |B| (Android's calibrated magnetometer, ~1 s smoothing) and dip (against the
  gravity sensor, only while |g| is 9.0–10.6 m/s²) against Android's `GeomagneticField` for the site, today, at the
  site height. Caution at 10% strength or 5° dip, warning at 15% or 10°; a level must hold 2.5 s before it shows.
  Why there: the model is far tighter (WMM2025 error model, NOAA NCEI: 1σ 138 nT in F, 0.3% of a 50 µT field, and
  0.20° in dip), so a difference this size is local. The phone is the noisy part: Android CDD §7.3.2 allows 1.5 µT
  standard deviation per axis (0.5 µT recommended) and online hard-iron calibration leaves offsets of a few µT, i.e.
  several percent and a few degrees of dip on a healthy phone, so lower thresholds would cry wolf. The message gives
  what a disturbance that size can do: the smallest disturbance that explains the measured strength and dip (law of
  cosines) across the horizontal field turns a compass by asin(d/H). NOAA's polar zones (H < 2000 nT blackout,
  < 6000 nT caution) add a note. Field practice behind it: a phone used as a dip meter to spot anomalies and Romain
  2025's deviation sources (cars, fences, MagSafe magnets), `app-survey-2026-12/archaeo-tools.md` §3 #3.
- **Heading quality model** (`HeadingQualityModel`, a stated estimate, not a measurement). Sensor part: Android's own
  rotation-vector heading accuracy (`values[4]`) when the phone gives it, else by magnetometer status: high 5°,
  medium 10°, low 20°, unreliable 30°, unknown 10° (assumed; users report 10–20° errors and tests of phone
  compass-clinometers range from ~2.6° to over 30°, `archaeo-tools.md` §3 #19). A field caution or warning widens it to
  what the disturbance can do. Declination error from the WMM2025 error model, sqrt(0.26² + (5417/H)²)°, as read from
  NCEI's WMM2025 uncertainty table via a search extract (the constant should be checked against the WMM2025 technical
  report; it matters only near the poles). A calibration replaces both with sqrt(sight² + (share × sensor)²), where
  share starts at 0.25 (one sight fixes one direction; soft-iron error varies with direction) and rises to 1 over two
  hours; it stops counting after 12 h, more than 1 km away, or when |B| has changed by more than 5% since (a new
  magnetic environment). Colours: good ≤ 2°, fair ≤ 8°, poor beyond. The chip is quiet (outline colour only); one
  message is shown when the field check turns to a warning, at most every two minutes.
- **Sightlines** record `Sensors.HeadingSigmaDeg` as the azimuth error (was a fixed 1.0°). Uncalibrated, that is
  usually 5–10°, which is honest and is the nudge to calibrate.
- **Model named.** Android's `GeomagneticField` carries one WMM; which epoch depends on the Android release (not
  verified per release), so the app names it "World Magnetic Model, Android N's built-in copy". Bundling the WMM2025
  coefficients (public domain, ~5 KB) would make the version certain and give Windows a declination: not done here.
- Windows has no sensors: `Expected`, `Field` and the readings stay null, the chip never shows (no live sky) and the
  Settings card says there is no magnetic model.

## 2026-12-17 Tier 1 tests, remaining lines: what they found
The last automatable lines of TESTS-DEFERRED Tier 1, run or turned into tests.
- **SMH table S14 (lunar magnitude at moonrise/moonset).** The table is in SMH 2016's supplement
  (rspa20160404supp2.zip, Table-S14.txt; copy outside the repo): Babylon, ΔT −536 18,150 s, −363 15,250 s,
  −352 14,500 s, −189 12,200 s, −98 12,800 s (SMH's value per record; the records' magnitudes are not given). The three
  checked in round 8 fall inside this tool's ranges for magnitude 0.50 at moonrise, 0.75 and 0.80 at moonset ± 0.05:
  17,907–18,242, 14,278–14,680 and 11,823–12,401 s. A setting statement also matches a second ΔT 7,000 s lower
  (the Moon setting on the other side of greatest eclipse at the same magnitude); expected, not a bug.
  Test: `EclipseRecordTests.Lunar_magnitude_at_rising_or_setting_holds_SMH_table_S14`.
- **Binary motions changed only their own rows (round 5).** stars.csv at ba541a1 against a750380 (the commit that
  applied binary_motions.csv), compared cell by cell by Hipparcos number: same 41,095 rows in the same order, exactly
  the 135 rows listed in binary_motions.csv differ, and only in pmra, pmdec, parallax and radial velocity. One-off
  check (script outside the repo); the current values are held by `StarMotionTests` (binary_motions.csv rows).
- **Round-5 grid culling drew the same grid.** Round 5's Node bench (`gridbench.js`, session scratchpad; it records
  every grid segment that reaches a 411 × 755 screen) on sky.js before and after 854310f, with that commit's wwwroot
  and stars.csv: 48,580 on-screen segments in 72 views, byte-identical lists. (Round 15's later rewrite had its own
  144-view check: "Grid frame cost" above.)
- **Castor and Porrima's new motions moved no pinned test.** No test pins a published place or passage of α Gem or
  γ Vir at an ancient date (Gray 2009's tables 3.1a/3.2a, used by `Star_places_against_Sachs_and_Hunger`, list only
  the Cancer and Scorpius Normal Stars). The tests that use them without pins (the Moon's monthly passages by all 32
  Normal Stars, Goal-Year passages and phenomena) pass with the centre-of-mass motions; nothing needed re-pinning.
- **tycho2.bin against the Tycho-2 rows it was built from** (the 2026-12-10 VizieR downloads, re-read by TYC name;
  every one of the file's 314,246 names has its row). 67,140 of the file's stars carry a Hipparcos number; 14 of those
  numbers are in stars.csv, and all 14 are the wide companions the build keeps on purpose (`star_fallbacks.
  wide_components`; "Missing bright stars restored" below: "keeps 14 wide companions"), so the check's "no star has a
  Hipparcos number in stars.csv" holds with that stated exception. One-off check; `FaintStarsTests.Nothing_is_drawn_
  twice_between_stars_csv_and_tycho2_bin` already holds the positional side. 159 TYC names occur in both the main
  catalogue and supplement 1 (the supplement's Hipparcos-flag rows, V far too faint); the file has the main row's star.
- **1,000 random faint stars unpacked** (fixture `Fixtures/tycho2/sample-1000.tsv`, test `FaintStarsTests.Unpacked_
  stars_match_their_Tycho_2_rows`): positions within 0.12″ (limit 0.2″), V within 0.005 and B−V within 0.010 of the
  ReadMe-note-7 relations, 4 colours clamped. **Check corrected, not the code:** proper motion is stored as
  sign · c² · 0.25 mas/yr, so between c = 4 and c = 16 (4 to 64 mas/yr) half a step is 1.06 to 4.06 mas/yr, up to
  21 %, more than the check's "6 % or 1 mas/yr" (386 of 1,996 sampled components exceed it, none exceeds half a
  step). The test asserts the half-step there. At 4 mas/yr the error is 20″ after 5,000 years, below what matters
  for V 8–10 stars; the 2-byte packing stays.
- **sky.js refraction = the engine's.** The check was filed under Tier 2 but needs no app: the test cuts
  `bennettInverse`, `BENNETT_JOIN` and `refraction` out of sky.js as written, runs them in Node, and compares with
  `RefractionAngle(Normal)` every 0.005° from −10° to 90°: worst difference 1e-14′ (limit 0.01′). The test checks
  nothing (and says so) on a machine without `node`. Test: `ArchaeoAuditTests.Sky_js_refraction_equals_the_engine_
  from_minus_10_to_90`.
- **Raw-engine Pluto = the previous build's stock Pluto, bit for bit.** AstroTool.Core of 59ed037's parent (the build
  before the Pluto series) and of today, each in a small console probe with `RawEngineOnThisThread` set: identical
  doubles (position and state vector) at J2000, 1000 CE (Jan 1, Jul 2), 1001 BCE and 2027, in either call order.
  The old build's *default* Pluto differs from that by 1e-5 AU at 1000 CE and 2e-3 AU (12″) at 1001 BCE: its crawl was
  driven by the corrected giant planets, which the raw switch turns off; so "stock" here means the raw engine.
  Test: `PlutoDeepTimeTests.Raw_engine_Pluto_is_the_previous_builds_stock_Pluto_bit_for_bit` (the old build's doubles).
- **Pluto speed:** `Deep_time_calls_are_fast` with ASTROTOOL_BENCH=1 in Release: 12.1, 11.9, 11.2 µs per call (limit
  15), with the PC at 100 % CPU from other sessions, so an idle PC can only do better.
- **Not settled: the Vondrák frame-cost check** (one frame at 3000 BCE within 10 % of the build before 6db5afb).
  Probes of cbb007a (before), 5963e45 (after) and today, interleaved, best of 10 rounds each, PC at 100 % CPU: Bodies
  0.52–0.82 / 0.57–1.02 / 0.68–1.05 ms, a fresh BuildFrame 4.7–7.0 / 4.6–10.5 / 6.8–10.8 ms. The spread between runs
  of one build (up to 50 %) is far wider than the 10 % to be judged, so the line stays for an idle PC.
- **CentralWindows with the Sun up at both ends and down between: a real case.** Not at mid-latitudes (round 14
  scanned 7 sites) but near a pole at an equinox: the total eclipse of 2015 Mar 20 ended at the North Pole with the Sun
  on the horizon. From 89.3° N 153° W every ΔT of the ± 2 h search keeps the site in the umbra, and the Earth's turn
  carries it round a 78 km circle on which the Sun's centre is at −0.28° (refracted) near nominal ΔT and −0.20° at
  ± 2 h, against −0.215° for the upper limb on a flat horizon. CentralWindows gives two stretches, −7,200 (open) to
  −6,563 s ("sunrise") and +6,268 ("sunset") to +7,200 s (open) from nominal, the Sun up inside each and down in the
  gap; the same with the horizon given as a record. No change needed. Test: `HistoricalEclipsesTests.A_window_with_
  the_Sun_up_at_both_ends_and_down_between_gives_two_stretches`.

## 2026-12-16 Famous deep looks: Roman's first images added
Owner request: add the Nancy Grace Roman Space Telescope's first images (released 7 December 2026). Sources and
per-entry values: docs/research/famous-deep-looks.md, "Roman Space Telescope first images".
- **Six of the seven added** (the Wide Field Instrument pictures): Carina Nebula Complex (Gum 31), Abell 3128,
  Fornax A, the Large Magellanic Cloud bar, the Milky Way core (28 fields) and the Orion Nebula. **Beta Carinae left
  out**: a coronagraph video of starlight being suppressed, with no still picture, field or orientation published.
- **Licence: public domain, credit requested.** STScI's Content Use Policy (stsci.edu/copyright, linked from every
  image page and named in each JPEG's metadata): no copyright claimed, "may be freely used as in the public domain",
  NASA and STScI to be acknowledged; NASA's media guidelines say the same. All six are credited only to NASA, STScI
  and Caltech/IPAC staff, with no third-party notice. So the 12 December rule "only CC BY 4.0 pictures" becomes
  "only pictures whose publisher's terms allow reuse with a credit": each entry carries its own licence name and
  link, and the sheet shows "Public domain (credit requested)" for these.
- **Frames from each JPEG's own WCS** (AVM metadata in the file: reference value and pixel, full-resolution
  dimension, 0.11″ scale, rotation), because STScI's pages state no orientation. Centre = the frame's middle pixel
  through that WCS (the reference pixel is far off-centre); PA of the top computed at the centre. Each was resampled
  north-up and compared with a DSS2 or 2MASS cutout: all six match. The frame is the whole published rectangle,
  including the corners the mosaic leaves black.
- **Full frames, not the cropped versions**: only the full JPEGs carry a complete WCS, and Abell 3128's cropped file
  has its rotation wrong by 180°.
- **Called what they are**: "one of Roman's first images", taken during commissioning (October to November 2026),
  before science operations (from 1 January 2027). Not "raw" (Wikipedia's word): they are finished colour mosaics.
- **Limits raised**: per-picture cap 4 MB → 8 MB (the Milky Way core's smallest full-frame JPEG is 6.0 MB; the other
  five are 2.7 to 3.6 MB), cache 64 MB → 96 MB (26 pictures, about 49 MB). New allowed host: exactly `stsci-opo.org`
  (STScI's outreach image host), same https, port, redirect and content checks.
- **Names start "Roman: "** ("Roman: Orion Nebula"), with aliases "Roman Orion", "Roman Carina" and so on, and
  **search now prefers a picture only when its name or alias starts with what was typed**; a match inside the name
  gets no bonus. Otherwise "Orion Nebula" listed Roman's picture ahead of M42 (catalogued as "Great Orion Nebula").
  The object's own catalogue names (NGC 1316, Fornax A, Large Magellanic Cloud) are not aliases of the picture.
- **Frame size limit in the tests raised from 2° to 4°**: the Milky Way core is 2.98° × 3.29°. The sky view builds
  frames on the tangent plane, as the pictures are, so a frame this large is still drawn true. Its DSS comparison is
  capped at 3° (the survey photo's limit), so there the frame outline is not drawn (it would be larger than the photo).

## 2026-12-12 Famous deep looks: an optional layer of the famous deep pictures
Owner request: mark where the famous deep images were taken (Hubble Deep Field and its Webb successors…), tap to see
the published picture. Sources and per-entry values: docs/research/famous-deep-looks.md.
- **Data in Core** (`FamousDeepLooks.cs`, 20 entries), sent once to sky.js by `setDeepLooks` (no JSON file: one source
  of truth, and the details sheet, search and tests need it in C# anyway).
- **What is drawn is the picture's own frame**: centre, width × height and orientation from the publishers' AVM image
  metadata (ESA/Hubble, ESA/Webb, ESO), cross-checked against SIMBAD and the survey papers in the tests. "North is X°
  right of vertical" = top of the picture at PA +X, "left" = −X: fixed by Stephan's Quintet (caption: NGC 7320
  leftmost, NGC 7319 topmost) and the PHAT strip (M31's nucleus inside only with +X). Where no frame is published a
  circle with the size kind said in the entry: the Hubble Deep Field (2.7′, the release's "dime at 75 feet"; the page
  has no AVM) and the EHT black holes (ring diameters 42 and 51.8 µas).
- **Licences: only CC BY 4.0 pictures** from ESA/Hubble, ESA/Webb and ESO, each with the credit line exactly as its
  image page gives it (the whole credit block, e.g. Westerlund 2's long acknowledgement), the licence link, the image
  page and the publisher's terms; no implied endorsement (Settings credit says so). NASA/STScI public-domain copies were
  not needed: every chosen picture has an ESA or ESO page with a clear licence. Bullet Cluster left out (third-party
  Chandra/Magellan parts, licence unclear).
- **Download only on tap**, never bundled: `DeepLookImageSource` (Core) like `SurveyImageSource` but separate: own
  directory (`<CacheDirectory>/looks`), names `look-<32 hex of SHA-256(URL)>.jpg|png`, temp file then move, 64 MB LRU
  eviction that only deletes its own pattern in its own directory (no recursion, never the directory), 4 MB cap per
  picture (the list's largest is 3.2 MB), https on port 443 to exactly cdn.esahubble.org, cdn.esawebb.org,
  cdn.eso.org; the HttpClient does not follow redirects and the source follows one only to the same host (max 3); a
  response that says it came from another host is refused; Content-Type must match and the bytes must be a complete
  JPEG (or PNG for a .png URL). Offline: the cached copy, else "Needs internet".
- **Shown through a blob: URL** (`AstroTool.sky.showImageBytes`), not a base64 data: URL: a 3 MB picture would be a
  4 MB string in the render batch. Released when another object is picked.
- **The DSS survey photo of the same patch** (existing hips2fits flow and cache) is offered under the picture, with the
  famous frame outlined on it (north up, east left, CSS rotate(−PA)): 1.6 × the patch's largest extent, 10′ minimum.
- **Tap target is the centre only** (≤ 12 px), so a large frame (the 58′ PHAT strip, the 21′ Legacy Field) does not
  swallow taps on the stars and objects inside it. Label priority between the cultural layers and Messier labels.
  With the layer off, an entry chosen from search is still drawn (only that one). Search always finds them.
- Image size choice: the largest of "large", "publicationjpg" or "screen" at most ~3.2 MB. Two (Webb's First Deep
  Field, JADES) are 3.15 MB, slightly over the 3 MB aim, because their detail is the point; the PHAT panorama only has
  a 142 KB screen size under the cap.

## 2026-12-11 Deep-time accuracy audit (2026-12-11)
Independent check that accuracy does not degrade silently away from J2000, against references the corrections were not
fitted to. Permanent as `DeepTimeAuditTests` (offline; reference tables and sources in
`AstroTool.Core.Tests/Fixtures/audit/README.md`, scripts in `scripts/audit/`). **No bug found; nothing in the engine
changed.**
- **Bodies vs DE441 (Horizons, fetched today)** at 44 new random TT instants, 4 per era, none within 3 days of any fit or
  check instant (regenerated from `fetch_de441_samples.py`'s seeds). Error = ICRF astrometric direction (Moon: geometric
  vector), so neither ΔT nor the frame of date enters. Budget = the Vendor README's worst case for that body and era,
  made geocentric at that instant (heliocentric worst × r/Δ + Sun's worst × R/Δ). Worst error per era (arcmin), and
  the largest share of its budget any body used:

  | Era | Sun | Moon | Mercury | Venus | Mars | Jupiter | Saturn | Uranus | Neptune | Pluto | max share |
  |---|---|---|---|---|---|---|---|---|---|---|---|
  | 9999–9501 BCE | 0.06 | 1.66 | 0.11 | 0.45 | 0.16 | 2.62 | 1.28 | 0.27 | 0.04 | 0.002 | 0.62 |
  | 9501–8501 BCE | 0.06 | 0.86 | 0.33 | 0.15 | 0.30 | 1.11 | 1.45 | 0.34 | 0.06 | 0.002 | 0.86 |
  | 8501–7001 BCE | 0.09 | 0.77 | 0.12 | 0.07 | 0.11 | 1.53 | 1.47 | 0.35 | 0.04 | 0.002 | 0.76 |
  | 7001–5001 BCE | 0.07 | 0.50 | 0.14 | 0.04 | 0.49 | 1.59 | 1.82 | 0.50 | 0.23 | 0.002 | 0.87 |
  | 5001–3001 BCE | 0.02 | 0.13 | 0.07 | 0.01 | 0.11 | 0.75 | 0.50 | 0.12 | 0.17 | 0.001 | 0.51 |
  | 3001–1001 BCE | 0.06 | 0.10 | 0.11 | 0.03 | 0.35 | 0.40 | 0.32 | 0.21 | 0.28 | 0.002 | 0.90 |
  | 1001 BCE–1000 CE | 0.03 | 0.04 | 0.04 | 0.03 | 0.18 | 0.39 | 0.43 | 0.14 | 0.18 | 0.002 | 0.64 |
  | 1000–3000 CE | 0.01 | 0.03 | 0.17 | 0.04 | 0.02 | 0.14 | 0.15 | 0.06 | 0.24 | 0.002 | 0.89 |
  | 3000–5500 CE | 0.02 | 0.04 | 0.07 | 0.11 | 0.10 | 0.36 | 0.27 | 0.14 | 0.08 | 0.001 | 0.58 |
  | 5500–8000 CE | 0.09 | 0.15 | 0.27 | 0.06 | 0.16 | 0.35 | 0.37 | 0.11 | 0.16 | 0.001 | 0.77 |
  | 8000–9999 CE | 0.08 | 0.17 | 0.12 | 0.09 | 0.18 | 1.17 | 0.97 | 0.33 | 0.08 | 0.001 | 1.00 |

  Every instant is inside its budget (largest share 1.00: Uranus in 8184 CE, 0.325′ of 0.326′); nothing grows faster
  than documented. The test allows 1.25 × budget + 0.01′.
- **Frame of date vs Horizons.** Horizons' apparent places differ from the engine's by a pure rotation of the frame
  (fitted per instant on all ten bodies after taking off each body's ephemeris error; what no rotation explains is
  0.65–0.69″ in every era, the Moon's apparent-vs-geometric offset). The rotation: pole tilt / turn about the pole
  0.01′/0.03′ at 1000–3000 CE, 0.10′/0.12′ at 3001–1001 BCE, 0.36′/0.64′ at 5001–3001 BCE, 0.81′/1.55′ at 7001–5001
  BCE, 1.49′/3.18′ at 9999–9501 BCE; 0.23′/0.18′ at 8000–9999 CE. The engine's precession is ERFA's `eraLtp` to
  1e-6″ at every epoch from 9998 BCE to 9999 CE (so Vondrák et al. 2011 exactly; the frame bias of `eraLtpb` adds
  0.023″, left out on purpose), so this is Horizons' own long-term frame, not ours: apparent places of date
  near 9999 BCE carry up to ~3′ of model difference between the two precession models. Earlier notes measured it only to
  5000 BCE (0.8′); now measured to 9999 BCE.
- **Nutation** (engine: 5-term IAU 2000B on linear arguments). True pole / equinox against ERFA `ltpb` × full IAU 2000B:
  0.11″ / 0.22″ worst over 9998 BCE – 9999 CE; against × IAU 2000A: 3.4″ / 6.2″ worst (at 9998 BCE). The two ERFA
  models themselves part by up to 6″ in Δψ there (2000A's polynomial arguments against 2000B's linear ones), so nutation
  is uncertain by a few arcseconds at ±10,000 years: below every other error.
- **Stars vs ERFA** (`eraStarpm` from stars.csv's own J2000 values, then `eraLtpb`): Capella, Vega, Polaris, Thuban,
  Sirius, Arcturus at 16 years from −9000 to 9000. Space motion alone agrees to 0.007″ (SOFA's light-time term); mean
  place of date to 0.026″ (the frame bias). No growth with |t| beyond that.
- **Capella and Merriot Table 6.1** (latitude 44°49′32″): upper-culmination altitude from the ERFA pipeline equals
  `Merriot2014.Capella` to 0.01″ in all 13 rows (e.g. AD 2000 88.8271°, AD 3800 89.9485°, 3000 BC 71.1016°). So her
  "Zenith above the Wheel" column, 1.0°–1.8° lower in every row, is not explained by our star place or precession (the
  owner question stands). Her lower-culmination column matches the ERFA value to 0.01° in 8 of 13 rows; the other five
  (AD 2000, 3000, 3800, 4000, 6000) are as `MerriotDataTests` already describes.
- **ΔT vs the authors' files** (figshare, today; HMNAO's server answered 503): at 50 epochs `PublishedSeconds` equals
  Table S15 evaluated independently to 0.001 s inside −720…2019 and the 4500-year table's rows to its rounding (≤ 5 s;
  0 s at the extrapolated rows −2000…−800 and 2020…2500). One row differs, −700: table 20,250 s, spline and ours
  20,050 s, the typo `DeltaT.cs` already notes. `Seconds − PublishedSeconds` is exactly `LunarEphemerisCorrection` at
  every epoch (0.42 s/cy² before 755: 319 s at −2000, 4,856 s at 9999 BCE, both well inside σ); that is the only
  deviation. Beyond −2000 and 2500 the parabola cannot be checked against a table (the authors publish none).
- **Numbers that grow with |t|** (scan of the engine, corrections, Pluto series, calendar, time scales, sky.js): all
  double precision; at 4.4 million days a double holds a time to 80 µs, and TT → UT → TT round-trips exactly at
  T = −119.977, −100, +79.998. Calendar dates of all 44 instants equal Horizons' own (Julian before 1582, BCE as
  astronomical year + 1) to 2 ms. Correction polynomials are evaluated only inside each segment's fitted span (|u| ≤ 1.33
  in a blend; held at the ends of the whole span, as documented); Pluto's series index is clamped; angle arguments up to 1e6 rad lose 1e-10 rad. The
  sky view's Float32 star vectors (0.01″) are built from finished places of date. Nothing found.
- **Not done:** beyond Horizons' span (before 21 March 9999 BCE, after 30 December 9999 CE) nothing can be checked
  without the DE441 kernels; the 17 days 21 March – 7 April 9999 BCE before the fit's start were not sampled.

## 2026-12-11 Merriot 2014 in the medicine-wheel card: her numbers beside the engine
- **Source:** Dr. Merriot's dissertation (PDF from the owner), read in full; facts with printed page numbers only, no long
  passages (her copyright). Notes: docs/research/medicine-wheels.md §1.6.
- **Data:** she published no azimuth table, so the "Merriot 2014" set (`MedicineWheelData.BighornMerriot`) keeps Eddy's
  measured lines (azimuth, dip) and changes only the targets to Robinson's figure as she reproduces it (Image 5.4: F–A
  Pleiades, E–B Aldebaran, F–B Spica, F–O Sirius, F–D Fomalhaut, solstice), at her latitude 44°49′32″ (Eddy's longitude
  and height). Pleiades = Alcyone. Her other numbers live in `Sky/Merriot2014.cs`: Table 6.1, the stars of Image 6.7 with
  their figure angles (read from a 2800-px render, star-marker centroids about the hub, ±2°), Grinnell's outliers of Image
  5.3 (directions read off a not-to-scale drawing, ±5°, labelled so), constants and paraphrased claims with pages.
- **Engine:** long-term precession (Vondrák 2011) with space motion for Capella, pole approaches and Vega–Capella, not the
  Astronomy Engine rotation the Eddy tables use (fine near the present, not at ±10,000 years). Image 6.7 tested as a mirror:
  figure angle = rotation − ecliptic longitude; on the surveyed Wheel the rotation is fixed by Deneb on cairn E (p. 148).
  Robinson's test (p. 118) as the epoch minimising the RMS of star-line Δδ.
- **Card:** data selector Eddy 1974 / Merriot 2014 / Both; lines, heliacal risings and the epoch scan run per set; her
  analyses in `MedicineWheelMerriot.razor` (shown for Merriot or Both). Differences are shown beside her printed values and
  listed as questions (PROGRESS); nothing of hers is changed.
- **Findings:** Table 6.1's horizon column is reproduced (true below the horizon, sea-level refracted above) except AD 4000
  (sign) and AD 6000 (0.45°); the zenith column runs 1.0°–1.8° below upper culmination; Robinson's four star lines fit best
  at A.D. 1075 (her 1100 ± 100), Pleiades on F–A off by 4.3°; Image 6.7 follows mirrored ecliptic longitudes within 4°.

## 2026-12-11 Tier 2 app checks, decans and field data: what they found
- **Field-data import preview:** its sightline titles ("δ -23.90°") and the file's site coordinates used the ASCII
  hyphen, while the field log right above shows "δ −23.90°". The preview now uses the minus sign; the exported KML/
  GeoJSON names keep ASCII (`FieldData.Title`), since other software reads them as data. "1 already there were
  skipped" now says "was" for one.
- **Decans card, "First star" of an either/or identification:** ꜥbwt is "Rigel (β Ori), or β Eri"; the group rule
  (rises with the first of its listed stars) picks Cursa (β Eri, 20 Jun) over Rigel. The card's note states the rule,
  so left as is; owner question whether alternatives should rise with the first-named star instead.
- **Decan layer cost on the PC** (Thebes, near Sagittarius at 60°, 5 × 200 draws each, interleaved): lines phase
  0.39 → 0.46 ms, frame p50 1.9 → 2.0 ms, p95 unchanged within noise. Off: decans.json is not fetched.

## 2026-12-11 Field data export and import, instrument editing
Item 17 of docs/research/archaeoastronomy-needs.md ("shareable site files: lat/lon, measurements, notes; KML export").
- **Home: Tools › Field log** (`FieldLogTransfer.razor`), where the log and its old "Copy as CSV"/"Share CSV file"
  buttons were; those two are folded into the one "Export field data" action (format CSV + Copy as text = the old copy).
  Settings holds no data views, and the Sightline panel saves one sightline at a time.
- **Formats, by hand (no packages):** KML 2.2 (`XmlWriter`; placemark per sightline = MultiGeometry of a point at the
  observer and a tessellated line; HTML description in CDATA with only & < > " encoded; every saved number again in
  ExtendedData with "R" round-trip formatting) and GeoJSON RFC 7946 (`Utf8JsonWriter`; lon,lat order; coordinates to
  7 decimals ≈ 1 cm; the saved record itself under `properties.measurement`, plus readable flat properties; foreign
  member `astrotool: {format: "astrotool-field-data", version: 1, …}`). CSV is the existing `Measurements.ToCsv`.
  Everything in the invariant culture; a test compares the output under de-DE, fr-FR and ar-SA byte for byte.
- **Sightline lines follow the WGS84 geodesic** (Vincenty direct; tested on his Flinders Peak–Buninyong example to
  1e-6°). A sphere would turn a line by up to ~0.2° at azimuth 45° (meridian vs prime-vertical radius, 0.7%), which
  is the size of the measurement errors the lines illustrate. GeoJSON lines carry a point every ~500 m (max 200
  segments) so the straight-in-lon/lat segments RFC 7946 implies stay on the geodesic; lines crossing ±180° become a
  MultiLineString split there (§3.1.9). Default length 5 km (choices 0.5–50 km), not saved.
- **The site** written is `LocationService.OwnSite` (the observer's own site even while a guest place is shown) with
  its saved skyline (`OwnHorizon.ToText()`) as `horizonProfile`. Import shows the file's site but does not import it.
- **Files: only `FileSystem.CacheDirectory`, only `astrotool-export-field-data.{kml,geojson,csv}`** (`ExportFiles`):
  each export overwrites the previous one of its kind (the old Share CSV left a new timestamped file every time);
  written to `<name>.tmp` then moved over; refuses names that are directories or links, unknown kinds, a relative or
  missing directory (never created).
- **Windows gets no share sheet:** the files are saved and the message names them and the folder, with "Show in
  folder" (Explorer /select). A desktop keeps files in folders; the Windows share UI is a poor fit for files.
- **Import is parse → preview → confirm.** Accepts AstroTool GeoJSON (records under `properties.measurement`), a JSON
  array of saved records (the `measurements.v1` format) or `{measurements: [...]}`. A record must have every number
  of the original 2026-12-04 record (else it would load as 0 = 2000-01-01 noon, latitude 0), finite and in range;
  missing site/source/note become "", missing atmosphere the standard one. Declinations are kept as saved, not
  recomputed. Files over 5 MB are refused; the picked file is only read.
- **Duplicates: time within 1 s and azimuth within 0.0005° (circular)**, against the log and within the file. Exported
  values round-trip exactly, so this slack only matters for files rounded by other software. `MeasurementStore.Merge`
  plans again at confirm time against the log as it is then, appends only, saves once; nothing is ever removed or
  replaced (a same-time/azimuth record with a different note stays as the log had it).
- **Instruments edited in place:** Edit loads the saved instrument into the same form as Add (only its own kind's
  numbers; the rest keep the defaults), Save replaces it at the same index, so the shown field-of-view outline stays
  on it; invalid numbers are refused with the form left open; the Add form is hidden while editing; Remove cancels an
  edit. The saved JSON keys are unchanged (FieldDataSaveCompatTests).

## 2026-12-11 Egyptian decans: sky layer and Tools card from published identifications (Opus round 16)
- **What.** Layers › "Egyptian decans" (off by default; `SkyOptions.EgyptDecans`; options saved before it load with it
  off, tested on the real SkySettings in `DecanLayerSaveCompatTests`) and Tools › "Egyptian decans: identifications and
  risings" (`DecansCard.razor`, Core `Sky/Decans.cs` + generated `Sky/Decans.Data.cs`). Data: `wwwroot/data/decans.json`
  and `Decans.Data.cs`, both written by `scripts/skycultures/build_decans.py` (DecanTests checks they agree).
- **Sources read (2026-12-11), with what each identifies.** (1) J. Lull 2018, "Ancient Egyptian constellation of WjA
  (Boat)…", Aula Orientalis 36/2, 257–277 (PDF on ub.edu/ipoa; journal copyright; facts only): Table 4 p. 264 gives
  "likely equivalence" for decans 11–17 (ḫntt ḥrt α Lib, ḫntt ẖrt γ Lib, ṯms n ḫntt Antares, sꜣpty ḫnwy λ+υ Sco,
  ḥry-ib wiꜣ ε Sgr, sšmw σ Sgr, knmw ρ Sgr / 44 Sgr); pp. 260–262 the wording (Antares "without any kind of doubt";
  Khentet only approximate; λ+υ Sco "very possible") and Leitz 1995's alternatives (γ Lup, ζ Sco, ε Sco, pp. 96; σ Sgr,
  p. 90); Table 3 the Book of Nut's dates for decans 10–18 and Sirius's "birth" IV prt 16, dated c. 1830 BCE. Two
  misprints noted: "α Sco Shaula" (Shaula is λ) and "Ascella (38-θ)" (Ascella is ζ = 38 Sgr). (2) IAU All Skies
  Encyclopaedia Egyptian pages (Wia, Kenemu, Qed, Qedty, Bawy, Aret, Sah, All Terms; CC BY 4.0; Hoffmann, Belmonte et
  al.): Leitz 1995 quoted with pages (knmw λ Aql/α Ser p. 91; ḳdty η Sgr p. 89; ḳd α And p. 92, rejected by himself;
  bꜣwy ζ+χ Cet p. 92; Sah decans pp. 93–94) and Belmonte & Lull 2023 (Astronomy of Ancient Egypt, Table 4.7, not seen):
  ε Sgr, ρ¹ Sgr, head of Cetus, CrA region, Hyades, a pair in Peg/Cet, π⁵ Ori. (3) Stellarium sky culture "egyptian"
  (GPL-2.0; Berglund after Belmonte's "A Map of the Ancient Egyptian Firmament", reworked by Hoffmann): figures for
  wšꜣty bkꜣty (Crux), ṯmꜣt (False Cross), srt (Grus), knmt (CMa) and ḫnwy (southern Sgr): HIP numbers only, no wording,
  so "uncertain". (4) Ancient Egyptian Astronomy database (Symons et al., aea.mcmaster.ca; no licence stated): decan
  names, order, T and K numbers (facts). Not readable here: Conman 2003 (SAK 31), Lull & Belmonte 2006 (JHA) and 2009
  (In Search of Cosmic Order), Belmonte 2002 (Mem. SAIt; ADS scans did not load), Symons 2007, Leitz 1995, Belmonte &
  Lull 2023 (Springer, no open access), Quack 2018 (bot wall). Neugebauer & Parker gave no identifications.
- **Coverage.** 53 decans (T or K list); 21 identified groups cover 29 of them; 24 decans have no identification in what
  was read and are listed as such. Certainty: firm only spdt = Sirius (Porceddu et al. 2018: only Sirius, Orion and the
  Plough are in wide agreement); probable = stated by its author, disputed by another; uncertain = hedged (all Leitz
  quotes are hedged), figure only, or a region (ḳdty, not computed; bꜣwy not placed, only Leitz's view drawn).
- **Model.** A group rises with the first of its stars (circular mean guards the year's wrap); MUL.APIN's fast form of
  `Heliacal.Find`, within a day of it for 10 decan stars at Thebes in 1830 and 1300 BCE (test). Days after Sirius's
  computed rising; "culmination" = right ascension east of Sirius as a fraction of the year (same hour of night).
  Schemes: T list 10 days a step from spdt (T29), K list from K36, Book of Nut civil days from IV prt 16 with the
  epagomenal days.
- **Results, 1830 BCE, Thebes 25.70°, AV by magnitude.** Sirius rises 13 July (Julian). Computed − scheme (mean, RMS):
  T list n 17: rising −1.2, 15.2 d; culmination +6.4, 14.3 d. K list n 16: −14.4, 18.1; −4.7, 8.8. Book of Nut n 7:
  rising −15.4, 15.8; culmination +3.2, 4.6 d. Lull placed the boat stars by right-ascension spacing from these same
  dates, so the culmination fit is partly built in (the card says so).
- **Layer.** sky.js `CULT.decans` reuses `drawCulture`; other authors' views (`alts`) drawn dotted, labelled with the
  author and "?"; labels name only (glosses on the card). Off: one option test per frame, file not fetched. On: 29
  items, 43 vertices, 35 rings (Node check; MUL.APIN unchanged at 65/399/44).
- **Defaults applied (owner questions).** (a) Lull 2018 as the drawn default for the boat decans, Leitz as other views;
  (b) Stellarium's Belmonte figures shown as "uncertain" defaults where nothing else was read; (c) ḫꜣw = Pleiades from an
  unsourced ASE note, kept as uncertain; (d) epoch default 1830 BCE at Thebes; (e) decans.json shared as CC BY 4.0.

## 2026-12-11 Tier 2 app checks, Tools cards: what they found
- **Historical eclipses, lunar contacts table:** the Sun column printed an ASCII hyphen ("-27°") where every other
  altitude uses the minus sign (−). Fixed in the card; likewise Age, ARCV and DAZ in the crescent tables.
- **"Sky ›" from the crescent, Normal Stars and planet-phenomena cards showed a typed place on the device's zone.**
  Their visits passed no `TimeZoneId`, and a null zone means the device's (`AstronomyService.Zone`), so Babylon in
  2026 read "09:04 UTC−7" on a PC in California while the card said sunset 18:11. They now visit on local mean time
  ("LMT"), the clock of their tables, as the eclipse card does with its own clock choice; a visit already on another
  clock is replaced.
- **Normal Stars, an opened row on the phone:** the details sat in a table cell as wide as the whole scrolling table
  (about 1000 px at 360 px), so every line ran off the screen. The cell's contents now stick to the visible width
  (`.detail-host` is a size container, `.row-detail` sticky at `100cqw`); the nights and ΔT tables scroll inside it.
- **Dimmed table rows were not dim:** `tr.note-dim` set a colour that `.data-table td` overrode, so the Normal Stars
  nights with one body down, the planet card's "not predicted" Goal-Year rows and its other dimmed rows looked like
  the rest. `.data-table tr.note-dim td` now takes the dim colour.
- **Amber rows were not amber**, for the same reason: "Compare with a text" (lines it cannot read) and the Saros scheme
  (eclipses the scheme does not list) set `color` on the `<tr>`. Both now use the class `is-amber`
  (`.data-table tr.is-amber td`).
- **Curvigram plot on a phone was unreadable:** the 640-unit SVG shrank to the card (about 300 px), so its 9–10 px
  labels came out at 4–5 px. It now keeps at least 600 px and scrolls sideways in a `data-wrap` frame (the line asked
  for "fits the phone's width and stays readable"; both cannot hold, readable won). Also: the z axis printed "-0", and
  a peak near the right edge had its label cut off (now drawn to the left of the peak).
- **Curvigram labels overlapped** (phone QA run): target lines closer than 11 plot units (the mid-points, the equinox,
  geocentric and topocentric Moon lines) drew their rotated names over each other. Such lines now share one label
  ("Equinox +2", "Aldebaran · Minor standstill N"), and a peak label that would cover another moves down a line.
  Checked in the app with seven pasted structures, six stars and both plot ranges: no two label boxes intersect.
- **"where the Saturn stood"** (Normal Stars note and night table, phone QA run): a planet now goes by its bare name,
  only the Moon takes "the"; the target likewise ("from η Psc", "from Jupiter").
- **Saros scheme, Both:** "(marked below).Row 1 …": Blazor drops a whitespace-only text node, so the space before the
  solar note is now part of the expression.
- **`dim` had no CSS rule**: MUL.APIN's uncertain groups and the medicine-wheel lines outside the tolerance were meant
  to be dim and were not. `.data-table tr.dim td, .data-table td.dim` now are.
- **Zenith card, a line's number was off, not the app:** "the limb select changes azimuths by about 0.3°". At
  Chichén Itzá (20.7° N) upper limb against centre moves sunrise and sunset by 0.11°, which is right there: the Sun
  climbs steeply (about 69° to the horizon), so its 0.27° semi-diameter in altitude is about 0.1° of azimuth; 0.3°
  holds only at high latitudes.
- **Medicine wheels, pole and zenith table: Thuban never appeared**, the pole star of the third millennium BCE, because
  the column took stars to V 3.5 and Thuban is V 3.65. The card now asks `PoleStars` for V ≤ 4 (header says so): 3001 BCE
  reads "Thuban 1.2°", 4001 and 2001 BCE list it beside Edasich and Kochab. Owner question in PROGRESS.
- Small text fixes: "Field log · 1 sightline" (was "1 sightlines"); the Sightline panel's refraction note writes a
  negative temperature with a minus sign.
- **Not a bug:** the Saros scheme with "Your own" phase (row 1 = −746 Feb 6) gives the same rows, dates and eclipses
  as the Early scheme, but its columns are one lower (16/38 for Early's 17/38): a typed phase has no column numbering of
  its own, so cycles count from the typed one as 0 (`SarosSchemePhase.Column` null). Feb 31 is taken as 3 Mar (the
  day box allows 1–31); only row and day outside their boxes give the message.
- **ObserverClock** (sundial LAT = LMT + equation of time, −4.9 min on 2026-01-04 and −0.2 min on 2026-04-14 at
  44.42° E; a fixed UTC+3 the same at −135 and 2026; local ↔ UT round trip within 1 s) is now a Core test
  (`EclipseRecordTests`), not an app check.
- **Line overtaken by later work, not a bug:** "With Other place the note under the list says the sky is drawn for the
  app's site" dates from round 4; since round 6 "Sky ›" visits the typed place (amber label), and the note says so.
  The record-statement kinds grew from 9/3 (round 6) to 11/5 (round 8 added "rose/set eclipsed by…"). The crescent
  card's "568 BCE shows the ΔT caution" predates the caution's move to about 1130 BCE (Source check): 568 BCE (σ 3 min)
  now has none, 1200 BCE and 2001 BCE do.

## 2026-12-11 Grid frame cost: runs from the screen's circles, same geometry
- **What the grid costs now.** sky.js no longer walks every point of every line against a cone round the view. The
  screen (6 px wider) is four half-spaces of the sphere (stereographic and gnomonic projections take circles to
  circles or lines, so each screen edge is a circle); widened by the point spacing (3°) and refraction (1.5°) and
  turned into the grid's own frame, they give each line's visible runs analytically (one atan2 + acos per crossing).
  Only points in a run are refracted (cached per matrix, as before) and projected, with projHor's arithmetic.
  Labels read a table of places built with the grid and keep their horizon vectors the same way.
- **Same geometry, checked.** The on-screen grid segments of the old and new sky.js are identical (to 0.01 px) in 72
  portrait and 72 landscape views of the Node bench, and the canvases are pixel-identical in 160 Chromium views at
  dpr 1. At dpr 3.5 (GPU raster) a few hundred pixels at grid crossings differ by up to 55/255 in some views: that is
  Skia stroking the same segments differently when the rest of the path differs. The OLD code with 400 invisible
  off-screen segments appended to its path differs from itself in the same way (20 of 160 views, max 53/255).
- **Numbers (PC, Chromium canvas, lines phase while panning, 110° landscape 892×412):** RA/Dec grid +0.28–0.34 ms →
  +0.11–0.13 ms; at 60° +0.17 → +0.08. With the clock running (matrix new every frame): +2.5 → +0.75 ms. Node bench
  (round 5's, no-op canvas): +0.29 → +0.12 ms. About 2.5× less; the 0.06 ms PC aim (0.3 ms on the phone) is NOT met.
- **Why it stops there.** Measured in the browser at 110°: the ~1400 vertices on screen cost ~18 µs of lineTo and
  ~32 µs for stroke() itself (Chromium copies and measures the path), JS ~60 µs (runs ~27, projection ~33), the rest
  ~15. The native half cannot shrink without fewer vertices, i.e. without changing the drawing.
- **Tried and dropped: fewer vertices within a tolerance.** Leaving out points that lie within 0.1 px of a chord
  (rigorous bound from the line's image circle plus a refraction-curvature term) keeps the drawing within 0.1 px
  (checked over 624 views) but saved nothing net in Chromium: at 110° great-circle chords two steps long already sag
  0.1–0.4 px, so most chords fail, and the checks cost what the saved lineTo calls did (also at 0.25 and 0.5 px).
  A fixed stride 2 without checks would save ~0.04 ms but moves lines by up to ~0.4 px; not done (drawing must stay
  the same). Owner question if the phone still misses: allow ~0.3 px?

## 2026-12-11 Tier 2 app checks, sky view: what they found
- **Survey photo of a bright star was useless.** A 12′ DSS2 cutout of Vega, Arcturus, Sirius or Altair showed flat
  colour or noise: on the plates a bright star is a saturated disc wider than 12′ (Altair's fills it, Sirius's is
  about 27′). `SurveyImageSource.FovForStar`: 12′ for V 3.5 and fainter, 12′ × 10^(0.2 (3.5 − V)) above, at most 3°
  (Vega 1°, Sirius about 2°); the field text follows. Tested in `SurveyImageTests`.
- **Search by spelled-out Greek letter.** "ξ UMa" found Alula Australis but "xi UMa" found nothing. A leading Greek
  letter name or IAU three-letter form, with an optional digit ("gamma1 Vel", "alf CMa"), is now also tried as the
  Greek letter (`AstronomyService.WithGreekLetter`; `SkyCatalogTests`).
- **Guided tours: Back / Go to step / Close threw** "Property set method not found": `TourService.RestoreState` copied
  every `SkyOptions` property back, including the read-only `FovW/FovH/FovRot/FovName` added with the field-of-view
  outline (round 4), so the tour's layers (archaeo lines, crosshair) were never restored. Only settable properties are
  copied now; checked in the app (tour started during a visit: back, jump, close → layers and the visited place back).
- **QA hook:** `AstroTool.actions.run('visit', {lat, lon, name, tz})` / `'returnHome'` show a guest place the way the
  tools' "Sky ›" does, so the visiting-a-place checks need no tool card.
- **Seen, left as is:** two frame pushes can race (going live, changing site): the second sees `_sent == null` and
  sends everything again, a few ms after the first. Correct, only redundant. Night vision turns the brightest parts of
  a survey photo (and white text) yellow rather than red: that is the app-wide CSS filter, not the photo.
- **Not bugs, noted so nobody chases them again:** faint (Tycho-2) stars "missing" at 3000 BCE and 1900 on 15 Jan
  22:00 were a full Moon high in the sky (Moonlight on); in Match my sky nothing is drawn below the horizon even
  with the ground off (sky.js: the eye's sky has a real horizon; the atlas without ground shows the whole sphere).

## 2026-12-11 Tier 0 checks: what they found
- **Credit count drifted.** Settings › Data and accuracy said "127 more from the Hipparcos–Gaia Catalog of
  Accelerations"; `scripts/data/binary_motions.csv` (rebuilt byte-identical from fresh downloads) has 128 since the
  Mira change (21bc24b): HIP 91389, drawn at its GCVS maximum V 5.90, came under the V < 6.5 rule. The text now says
  128 and `CreditsTests` ties the number to the CSV. The 127 in the 2026-12-10 binary-motions entry below is history.
- **Gaia acknowledgement** in Settings now has ESA's full requested wording (the two cosmos.esa.int addresses and the
  DPAC funding sentence), not the shortened form.
- **Pipeline note.** `add_radial_velocities.py` and `apply_binary_motions.py` each remove their own `#` note and
  append it last, so run on their own over the finished stars.csv they reorder the note block; the full order
  (radial velocities, binary motions, variable stars) puts it back byte for byte. Not a bug; run the whole tail.

## 2026-12-11 Medicine wheels: Eddy's Bighorn data, the sky at any epoch, and cultural care
- **What:** Tools › "Medicine wheels" (`MedicineWheelsCard.razor`; Core `Sky/MedicineWheels.cs`, data `Sky/MedicineWheelData.cs`;
  notes `docs/research/medicine-wheels.md`). Owner's question: what the app has for Indigenous North Americans, the Sheep Eaters
  (Tukudeka) and the medicine wheels. Main user Dr. Ivy Merriot's own research is the Bighorn wheel (MSU PhD 2014).
- **Data:** only Eddy 1974 (Science 184: 1035–1043, read from a scan): cairn azimuths from O (Table 2, 1972 column), separations
  and the nine lines with dip, azimuth and declination (Table 1), ±1.5° (p. 1037). Robinson's F–D (Fomalhaut) is a claim known
  from secondary sources; its azimuth (142.9°) is computed from Eddy's positions and flagged as derived. Dips are apparent horizon
  altitudes: with refraction at the site's pressure (710 hPa) they reproduce Eddy's declinations within 0.25°.
- **Method:** each line reduced with `Archaeo.Sightline` at the June solstice of the epoch (Sun limbs, star δ of date with proper
  motion); targets: June solstice Sun, Aldebaran, Rigel, Sirius, Fomalhaut, Betelgeuse, Capella. Horizon: published dip (level
  around the line), level 0°, or a skyline (`TerrainHorizon` traced to 100 km at the published ground height, or the site's
  saved skyline when the app is at the wheel). Heliacal rising: `Heliacal.Find` with the star's true altitude set to the horizon
  in its direction and the arcus visionis measured below that line (Eddy's "heliacal horizon"; default 11° after Eddy/Lockyer).
  Solstice separation: Sun's depression below the star's horizon line when it rises, interpolated between the mornings either
  side of the solstice instant (one morning to the next differs by about 0.6°).
- **Validation:** Table 1 δ within 0.25°; 1972 Δδ and Δaz as Eddy's within 0.2°–0.5°; heliacal order Aldebaran +5.8 d, Rigel
  +33.9 d, Sirius +56.9 d from the solstice at 1700 CE (Eddy: a lunar month apart). **Not reproduced:** Eddy's dating. Here
  the Sun is 6.9° below Aldebaran's line at the 1972 solstice (Eddy "about 9°"; a hand reduction agrees with the engine), so
  11° falls near 1190 CE, not 1700; the rate (0.55°/century) agrees. Recorded as an open question, shown in the card.
- **Merriot 2014:** cited as her interpretation beside Eddy and the critiques; the card adds the pole stars over the precession
  cycle (with their swing in azimuth at the wheel), bright stars near the zenith by epoch (Capella), and heliacal risings of
  the claimed stars. Her dissertation could not be downloaded (repository 429 / dropped connections; not worked around), so her
  measurements are not in the data: questions in PROGRESS.
- **Cultural care:** published scholarship only, each number with its source; targets are labelled as astronomers' hypotheses,
  not the builders' intent; critiques (Schaefer 1986, Haack 1987, Vogt 1993, Liebmann 2002) listed, with the look-elsewhere
  point made in the card (other bright stars inside the lines' ranges are listed). No Indigenous star names or meanings, no
  retold oral traditions in the app (the note cites where they are published). Only the published NHL position is used; no
  other wheel added (no published azimuths read; positions unchecked). Stellarium's Lakota sky culture was withdrawn in 2022
  over copyright: listed as a reference, not used. No Places presets added (Bighorn was already there and agrees to 50 m).
- **Curvigram:** the card copies the lines in the Curvigram card's paste format (name, az, ±az, alt, ±alt, lat); a test parses it.

## 2026-12-11 Tier 1 tests for eclipses, ΔT and time: expectations corrected (no tolerance loosened)
Tests: DeltaTTests, DateReliabilityTests, HistoricalEclipsesTests, EclipseRecordTests (names in PROGRESS). Every
absolute ΔT limit in the earlier entries reproduced (central windows, the 14 SMH printed-site records within 2 s,
S4/S12/S13 ranges within 1 s). Expectations changed, each because the logged check was wrong, not the code:
- **Moved by the lunar term.** Numbers quoted "at nominal ΔT" in the round-4 table predate the term (+33 s at 136 BCE,
  +96 s at 721 BCE, +97 s at 763 BCE, +164 s at 1223 BCE): every local time is that much earlier, and the nominal value
  that much nearer the windows. Re-pinned: 136 BCE maximum 08:25 sundial (was 08:26); Nineveh 763 BCE magnitude 0.986
  and "1.9σ" (was 0.983, 2.3σ); 721 BCE lunar U1 19:45, U4 23:32 LMT (was 19:47, 23:33); Ugarit 1223 BCE window at
  +1.06σ…+1.82σ (was +1.2…+2.0σ). The windows themselves did not move.
- **Range width of a timed maximum.** "Widths = 2 × allowance × 3,600 s within 8 %" holds for first contact after
  sunrise (6 %) but not for the maximum by sundial (606 s for ± 0.1 h, 16 % short): at Babylon the sundial time of
  maximum runs 1.19 s per second of ΔT (the five variants, 08:29.5 to 08:21.3), because a site turned west meets the
  eastward-moving shadow earlier in TT as well. Test: width = 720 / 1.19 s within 2 %.
- **Rising eclipsed, penumbral.** The range is P4 − P1 × (1 − 0.549/15.041), not P4 − P1: moonrise comes round once
  per lunar day, not per sidereal day (27 Aug 2003 BCE, Babylon: 6,150 s for P4 − P1 = 6,382 s).
- **"Magnitude at sunrise → none" for 136 BCE** holds near the nominal ΔT only: the ± 2 h search reaches ΔT ≥ 18,417 s,
  where the eclipse precedes sunrise and the Sun rises eclipsed, so a loose magnitude-at-sunrise statement returns a
  range there. Test: every such range lies inside the rose-eclipsed range, > 50σ from nominal.
- **Intersect, equal low ends:** an open high end survives when it is the surviving end (0–80 open above from
  (0–100) ∩ (0–80 open above)); the check's own wording, the first draft of the test had it wrong.
- **Tested later (2026-12-17):** a CentralWindows case with the Sun up at both ends and down between, near the North
  Pole (2015 Mar 20; entry "Tier 1 tests, remaining lines").
- **Bug fixed:** the eclipse summary printed "Sun -0° up" when the Sun's refracted centre was a few tenths below 0°
  with the upper limb up (d0b6da6).

## 2026-12-11 Tier 1 tests: what the expectations got wrong (sky, stars, deep time)
Turning the deferred checks into tests (SkyCatalogTests, FaintStarsTests, StarMotionTests and the rest) found these
expected values or limits wrong, not the code. Each is set from the measurement, with the reason:
- **Bright list is 9,901 stars, not 9,904** (V < 6.6; "Mira variables" entry above). Counted by the app and by a plain
  CSV read of stars.csv. The 41,205 rows are right.
- **α Cen A–B are 16.47″ apart at J2000**, not "15″" (catalogue places of HIP 71683 and 71681); 15.1″ at 3000 BCE,
  13.5″ at 10,000 BCE, so "under 20″" holds.
- **61 Cyg A–B: 30.69″ at J2000, 31.90″ at 3000 BCE, 32.74″ at 10,000 BCE**, so not "within 1″ of the J2000 offset".
  Both rows carry the same proper motion, parallax and radial velocity, but a proper motion is given in each star's
  own east/north frame, and those frames are turned 31″ against each other: the same numbers are two space
  velocities that differ by about v_t × 31″, which over 12,000 years (17° of motion) is a few arcseconds. The pair no
  longer drifts apart by arcminutes, which was the point. Exact fix if ever wanted: write B's motion as A's space
  velocity seen from B's direction (apply_binary_motions.py); not done (2″ on a 31″ pair). Test limit ±2.5″.
- **Groombridge 1830 against SOFA iauStarpm at 10,000 BCE: 3.03″**; the check's limit "3″" was the rounded
  measurement. Limit 3.1″ (light-time, which the app leaves out, grows with the square of the interval here).
  The port of iauStarpv + iauStarpm in StarMotionTests reproduces SOFA's own t_starpm case to 1e-12 rad.
- **binary_motions.csv shifts** are reproduced by `StarMotion.Propagate` to 0.006′, not to the file's 0.01′ rounding
  (ζ Cyg 2.7459′ listed as 2.74′, four more rows alike): the report was written from values a hair different from
  the ones the file now holds. Test tolerance 0.01′.
- **Pluto's heliocentric velocity matches the rate of its position to 1.1e-8 AU/day**, not 1e-9 (2503 BCE; 3e-10
  in 2050, 2.3e-9 in the integrator beyond 9999 CE). Cause: the Sun's barycentric velocity comes from VSOP87's own
  derivatives (`CalcVsopPosVel`), which leave out the rate of the long-term correction of the giant planets, while
  the position includes the correction. 1e-8 AU/day is 3e-6 of Pluto's speed; the same omission makes Earth's
  velocity, used for aberration, wrong by about 3e-5 of itself (0.0006″ of aberration). Not fixed: differentiating
  the corrections would cost every velocity call for nothing visible. Test limit 3e-8 AU/day.
- **Pluto speed (20,000 deep-time `HelioVector` calls):** the plain `dotnet test` run is a Debug build, 38-40 µs a
  call; Release after a warm-up pass 13-20 µs on 2026-12-11 with the CPU 63 % busy with other sessions (9-10 µs
  measured 2026-12-10). The test asserts 150 µs by default (catches a return of the crawl, which costs milliseconds)
  and the stated 15 µs only with ASTROTOOL_BENCH=1, like `FrameBenchmark`.
- **AncientSkyJplTests now place the observer at Horizons' own UT** (TDB−UT 46,064.6 s) instead of the engine's.
  Through the engine's ΔT the topocentric Moon (diurnal parallax) had moved with the lunar ΔT term to 0.42′
  (Stephenson et al.) and 1.50′ (Espenak & Meeus, 895 s from JPL's ΔT), right at the 1.5′ limit, so the test was
  measuring ΔT, not the ephemeris. With Horizons' UT the Moon is 0.11′ under either model; a second test checks
  that the path is the engine's `Equator()` but for the observer's clock. Limits tightened to the refit: Sun 0.1′,
  Moon 0.3′, Venus 0.1′, Mars 0.2′, Jupiter 0.4′ (were 0.3, 1.5, 0.5, 1.5, 2.5). DeepTimeAccuracyTests (geocentric,
  TT): of date Sun 0.3′, Moon 0.35′, Venus 0.3′, Jupiter 0.75′ (were 0.3, 2.5, 0.6, 3.5), and the ephemeris part on
  its own Sun 0.1′, Moon 0.45′, Venus 0.15′, Jupiter 0.55′ (measured worst 0.06, 0.29, 0.08, 0.36).
- **LongTermFit continuity** is tested on the second difference (the 5 minutes across an edge or blend limit against
  the mean of the 5 minutes either side, under 1e-3′ or 1e-3 ppm; measured 3e-7): the plain 5-minute change is
  not a measure of a jump, because the corrections themselves move that fast in deep time (Mercury's radius
  correction 1 ppm in 5 minutes at 7500 BCE). Beyond 9999 BCE the Moon's correction keeps turning at up to
  1,221′ (bound 1,418′, the sum of the first segment's coefficients): bounded, as designed, and outside every date
  field.
- `DeepTimeDiagnostics.ReportPluto` (new; samples of build_pluto_fit.py, 3,000 instants) reproduces the stated fit:
  direction at most 0.0036′ in every era from 9999 BCE to 9999 CE, distance at most 1.3 ppm.

## 2026-12-10 Zenith/nadir passages, horizon calendar, gnomon (Opus round 12)
- **What:** Tools › "Zenith passages and the gnomon" (`ZenithGnomonCard.razor`; Core `ZenithPassage.cs`, `Gnomon.cs`).
  Year (any, −9998…9999, observer's calendar as set: Julian before 1582 in Auto), site from the app.
- **Passages:** every upper and lower transit of the Sun is found with Astronomy Engine's hour-angle search (topocentric
  apparent place of date). Zenith passage = where δ − φ changes sign between noons; the passage day is the noon with the
  smaller |δ − φ|; the moment δ = φ is found by bisection. Nadir = the same with −φ at lower transits. Geodetic latitude
  is the zenith (deflection of the vertical ignored). The table shows ±4 days: noon altitude (geometric), how far the
  centre misses the zenith, a 1 m gnomon's noon shadow, and "disc over the zenith" while |δ − φ| < semi-diameter.
  Outside the tropics: the closest noon and its miss. ΔT does not move the date (transits are fixed by the Sun).
- **Intervals:** whole local-mean-solar days between passage days, with the next year's first passage; marked when a
  multiple of 13, 20 or 260. Malmström's 260/105 split appears at 14.7–14.8° N.
- **Horizon calendar (Šprajc's approach):** sunrise and sunset azimuths every day on the site's skyline (or a level
  horizon at a chosen altitude), for the Sun's centre, upper or lower limb (`Archaeo.RiseAzimuth`, Bennett refraction at
  1010 hPa/10 °C, δ interpolated to the event and iterated 3×). For each passage day: other dates within half a year
  with the same rise (set) azimuth, and dates when the Sun sets (rises) at the opposite azimuth, with day counts and
  13/20 multiples. Matches are interpolated between days; the hover gives the miss and daily step.
- **Gnomon:** shadow of the tip = ray from the Sun through the tip meeting the plane through the foot (vector form;
  any slope and facing, gnomon plumb or square to the surface). Three shadows: Sun's centre (middle of the penumbra,
  what sundial tables use), upper limb (end of the full shadow, the edge one sees) and lower limb (end of the penumbra).
  Apparent Sun (Bennett refraction at the site's pressure). Noon shadows at the solstices/equinoxes of the year; on a
  horizontal plane also φ and ε as a gnomon observer would infer them from the solstice shadows, centre vs edge
  (edge reading: φ low by the semi-diameter outside the tropics; inside them ε low instead). SVG: day curves for the
  year's solstice declinations, the equinox, the chosen day; hour lines of apparent solar time; the current shadow.
- **Validation (console, scratchpad zp12):** Teotihuacan 19.69° N: 18 May and 24 Jul (2024–2026; 25 Jul in 2023),
  interval 67/68 days, as the commonly cited 18 May / 25 Jul (Aveni, Skywatchers, from memory, unverified). 14.70° N:
  29 Apr and 12–13 Aug, 260 days Aug→Apr every year 2023–2026 (Malmström 1997: about 30 Apr–1 May and 12–13 Aug in
  the band 14°42′–15° N; from web summaries, book not seen). Copán 14.84°: 29 Apr / 12 Aug, 105 d. Chichén Itzá: 23 May /
  19 Jul. Syene (24.09° N) in −239: the Sun's centre 22′ south of the zenith at the solstice (ε 23.72°), its disc
  6′ short. Gnomon: equinox tip at y = h tan φ, x = h tan H / cos φ to 1e-5; noon shadow = h cot(alt) exactly. Year scan
  0.3–0.5 s on a PC (Release), run off the UI thread with progress and Cancel.
- **Sources:** Šprajc 2001 (Orientaciones astronómicas en la arquitectura prehispánica del centro de México, INAH);
  Šprajc 2018, J. Archaeol. Research 26, 197–251; Aveni 2001, Skywatchers (UT Press); Malmström 1997, Cycles of the
  Sun, Mysteries of the Moon (UT Press); Savoie 2009, Sundials: Design, Construction, and Measurement (Springer); Rohr
  1970 (Sundials: History, Theory, and Practice). Titles and the chapter use from memory; contents not re-read.
- **Not done:** the deflection of the vertical; refraction other than standard on the horizon (±0.15°, ≈ half a day
  in date); declination-based (not azimuth) matching for alignments that miss the skyline; Šprajc's error bars.

## 2026-12-11 Tier 1 tests, Babylonian group: expectations corrected and samples taken
Unit tests written from the TESTS-DEFERRED checks (BabylonianCalendarTests, PlanetPhenomenaTests, GoalYearTests,
SarosSchemeTests, LunarCrescentTests, MulApinTests, CloseApproachesTests). Fixtures in AstroTool.Core.Tests/Fixtures/
babylonian (P&D's day 1 per month via van Gent; LBAT 1285 as Brack-Bernsen 1999 table 1; BB&S 2005 table 1), used only by tests.
- **Check corrected, not the code.** `PredictMonth` "ŠÚ 4, na 2 (third 2;20) → ŠÚ 0;20, na 8;40": a third of 2;20 needs
  ŠÚ+na = 7, so ŠÚ 5, na 2; the rule (BM 42282+ rev. 14′–16′, na = (ŠÚ+na) − ŠÚ) then gives na = 7 − 0;20 = 6;40. The
  8;40 was an arithmetic slip in the check; the test asserts 6;40.
- **Sampled to keep each test near 10 s** (Debug build; the harness numbers were Release over the full ranges):
  P&D day 1 every 6th SE year (2,164 months, 94 % the same day; harness 93.6 %); DateOf 250 random instants (harness
  3,000); Goal-Year phenomena every 3rd goal year of SE 60–120 (Venus every 2nd, Mercury every 4th), passages every 2nd
  of SE 60–100; Stats SE 100–104 (harness 100–140); ΔT σ for phenomena 7 years at −300 and −1500 (harness 20).
  Thresholds are the harness values with room for the smaller sample (stated in each test).
- **Mars phenomena mode within ±1 day.** Mars's 79-year Δ is broad (82 % within a day of the mode; the counts at +5 and
  +6 are close), so a sample of goal years can put the mode at +5 where the full harness run gave +6 (Gray +6). The
  test accepts +5 … +7; the other planets' modes are asserted exactly.
- **Bug fixed: crescent search stopped too early** (`LunarCrescent.Evaluate`, commit "Fix: crescent search ends only
  when every rule has passed once"). It stopped after three evenings once q > 0.216, so the 48-minute lag rule had no
  first evening on 2007 Sep 13 at Babylon (lag 46.4 min, q 0.57) and that month would have been forced a day early; the
  same cut applied to mornings (KUR). It now goes on (up to six twilights) until every rule has passed once. Effects
  checked by the tests: Babylon 1990–2019 Schaefer vs Yallop unchanged (347/23/1), P&D day 1 still 93 %, LBAT 1285
  comparison unchanged.
- **31-day months without the 29-or-30-day rule are rare at Babylon.** The check said Odeh A gives them; none by Odeh A
  in 568–556 BCE or 1990–2019, one by the 48-minute lag in 1990–2019 (no rule gives a 28-day month there). The test
  uses that one: with the rule it becomes 30 days and the next start is marked Forced.
- **Bug fixed: planet passages lost near a station** (`CloseApproaches.Find`, commit "Fix: planet passages lost when
  the coarse scan crosses …"). The coarse scan leaves out the star's annual aberration (~20″). With a planet turning
  within that of a star's longitude, the coarse difference could change sign in one daily interval while the real
  crossing and recrossing lay in the next; the root search found nothing there and the turning-point search was not
  tried, so both passages were dropped. Such a bracket now falls back to the turning-point search over both
  neighbouring intervals. Test: a synthetic star 1″ inside each of Mars's two stations of 2024–25 (the first needed the fix).
- **Close-approach checks corrected.** (1) Sachs & Hunger's star places are printed to 0.1°: δ Sco at 0 comes out
  214.76 against 214.7 (0.061°; β Sco beside it 0.03°), so the tolerance is 0.07° (rounding 0.05 + models 0.02), not
  0.06. (2) "Moon × 32 stars, 133–135 passages each" holds with no offset limit; the default 15° limit drops some
  passages of α Gem, ε Leo and θ Leo (~10° north of the ecliptic: 94, 111, 109 in −300…−290). (3) ΔT ± σ moves the
  Antares occultation of −79 by 120 s for σ = 98 s, not σ ± 20 s: seen from Babylon the Earth's extra turn also
  changes the Moon's parallax (~22 s here); geocentric the shift is σ to 1 s. (4) Topocentric Jupiter: the latitude
  offset moves under 0.001° as stated, but the instant by up to 7.4 min (−300…−288), not under 1 s: a 2″ parallax over
  Jupiter's slow motion, longest near stations.

## 2026-12-11 MUL.APIN: star layer, risings and ziqpu against the sky; decans not done (Opus round 12)
- **What.** Layers › "MUL.APIN stars (Babylonian)" (off by default; `SkyOptions.MulApin`, old saved options load with
  it false) draws 65 names of the star list (Enlil, Anu, Ea; tablet 1) from `wwwroot/data/mulapin.json`. Tools ›
  "MUL.APIN: stars, risings, ziqpu" (`MulApinCard.razor`, Core `Sky/MulApin.cs`): the list with sources, the 34 dated
  heliacal risings and the 13 ziqpu pairs against computed ones at a chosen epoch and latitude, and a scan.
- **Sources and licences.** Text and English names: Oracc GKAB, Mul-Apin 1 (Q002715), CC BY-SA 3.0 (names and line
  numbers only; no passages copied). Identifications: Hunger & Pingree 1989 (MUL.APIN, AfO Beiheft 24; "MA") and Hunger &
  Steele 2018, with page, as cited in the IAU All Skies Encyclopaedia, Planetarium Babylonicum 2.0 (ase.exopla.net,
  CC BY 4.0; it carries Kurtik's dictionary), read 2026-12-10/11. Neither book was seen directly. Stellarium's
  `babylonian_mulapin` sky culture (Hoffmann; CC BY-ND 4.0) was read but nothing taken from it except, as facts with
  attribution, a few "other views" and Antares for the Scorpion's Chest (the encyclopaedia page for it was empty).
  Figures: the IAU stick figure of the same modern constellation (d3-celestial, BSD-3) where the identification is a
  whole constellation, otherwise simple chains or rings drawn by us. Builder: `scripts/skycultures/build_mulapin.py`.
- **Certainty.** firm (agreed in the sources read), probable (no query in H&P/H&S but disputed: Plough = Cassiopeia in
  Hoffmann & Krebernik 2023), uncertain (the source queries it, or gives only a region: those are a label only).
  Drawn solid / fainter / dashed with "?".
- **Model for the scheme.** Ideal year 12 × 30 days; the text's own solstice/equinox lines (IV 15, VII 15, X 15) put
  the vernal equinox at I 15; ideal days × 365.2422/360. Computed: classical arcus visionis as `Heliacal.Find` (star at
  true altitude 0°, Sun without refraction, AV 11.5 + 1.1 V clamped 9.5–17° plus a user offset), day by day from the
  true equinox, mean place of date (Vondrák + space motion), Sun on a Kepler orbit (Meeus e and perihelion + 180°).
  Agrees with `Heliacal.Find` at Babylon within 0.96 d for 10 stars at −1400, −1000 and 0 (bug found on the way: the
  Earth's perihelion had been used for the Sun's perigee, 7 days off). A group appears with the first of its listed
  stars; the stars per group are our choice (in `MulApin.cs`). Scan 2500 BCE – 1 CE × 28°–40°: 0.47 s on the PC.
- **Results at AV offset 0, uncertain identifications left out (n 31).** Equinox fixed at I 15: best at the scan's
  edge (2500 BCE), because the text dates sit some 15–25 days before the computed ones at 1000–1500 BCE and the mean
  shrinks 1.4 d a century further back: this is the effect that gave Papke/van der Waerden c. 2300 BCE. Anchor free:
  best 625 BCE at 31.5°, RMS 6.5 d, shallow: ~68 % 1250 BCE – 1 CE and 29.3°–33.8°, ~95 % 1650 BCE – 1 CE and 28°–35°.
  With the 3 uncertain ones (n 34): 1425 BCE at 33.5°, RMS 10.6 d. Published: Schaefer 2007 1370 ± 100 BCE at
  35.1° (abstract not seen; Wikipedia and press reports), de Jong 2007 1400–1100 BCE (summary only), H&P 1989 c. 1000
  BCE near Assur. We do not reproduce those: our star choices and AV law differ, and the epoch hangs on them. The card
  says so and shows both fits.
- **Ziqpu.** Hour angle of the culminating group when the rising group's first star rises, and its zenith distance.
  At 1000 BCE, 33°: 10 of 13 within ±15° (1 hour); furthest the Leopard's heel +33° and the Standing Gods −25°. The
  Leopard's body parts are not identified in anything read, so Deneb stands in for all four (shown).
- **Decans (step 3) not done.** No list of published candidate identifications (Conman, Belmonte, Symons, Lull &
  Belmonte) was read in this round; Stellarium's "egyptian" culture is Belmonte's northern constellations (GPL), not
  decans. Skipped rather than guessed.
- **Cost.** Layer off: one option test per frame. On: 65 entries, 399 vertices, 44 ringed stars, 0.09 ms per frame in
  a Node micro-timing (scratchpad `mul12/timing.js`); the JSON (18 KB) is fetched only when the layer or the card asks.

## 2026-12-10 Curvigrams: declination statistics for a set of orientations (Opus round 11)
- **What:** Tools › "Curvigram of declinations" (`CurvigramCard.razor`, Core `Curvigram.cs`). Input: chosen saved
  sightlines plus a pasted list (tab/comma/semicolon; name, az, ± az, alt, ± alt [, lat], or name, dec [, ± dec], or
  named columns, so the field log's CSV pastes back). Output: SVG plot (curvigram with envelope; z-score panel), p-values,
  peaks, and a copyable tab-separated table (δ ± σ, nearest target, distance in σ). No files are read or written.
- **Curvigram:** the sum of one normal density per structure, each with its own σ, as skyscapeR 0.2.2 `curvigram()`
  (Silva 2017, JSA 3(1) 93–111) when σ differs per structure; unnormalised (area = number of structures), 0.1° grid,
  kernels cut at 5σ. Ruggles 1999 (Astronomy in Prehistoric Britain and Ireland) is the classic use; his exact kernel
  convention is from memory and unverified (book not seen).
- **σ of a sightline:** azimuth and apparent-altitude errors (independent, normal) carried through the app's own
  reduction (Bennett refraction at the sightline's pressure and temperature, then sin δ = …) by 5 × 5-point
  Gauss–Hermite quadrature; the kernel is centred on the sightline's own δ (the Sightline panel's and field log's value).
  Checked against a 200,000-draw Monte Carlo of the reduction: σ agrees to 0.2 % (e.g. az 135° ± 1, alt 1° ± 0.3, 57° N:
  0.5177° vs 0.5182°; near due south az 179° ± 1: 0.2435° vs 0.2440°). Near due north/south the true distribution is
  skewed and the normal kernel is an approximation (skyscapeR 2.0 transforms the whole density instead).
- **The ± of saved sightlines is taken as one standard deviation** (the Sightline panel calls it "±"; its range box
  uses it as a half-width). Owner question, default 1σ.
- **Test (random orientation):** each simulated data set gives every structure a uniform random azimuth and keeps its
  latitude, horizon and measurement errors (σ re-propagated at the new azimuth), as skyscapeR 2.0.0 `randomTest()` with
  individual transformation ("simulations preserve measurement shape"; Silva 2020, JAS 118, 105138). Declination rows
  keep their σ and draw azimuths on a level horizon at a chosen altitude (default 0° apparent), as skyscapeR 0.2.2's
  `nh.Uniform()` + `sigTest()`. Horizon for random azimuths: each structure's own measured altitude all round
  (default: saved sightlines carry no skyline), this site's skyline (structures at this site), or level 0°. skyscapeR
  uses the site's horizon profile; owner question whether the default should be the skyline when one is set.
- **Scoring as skyscapeR 2.0.0:** observed and simulated curves pooled at each declination; 95 % pointwise envelope
  (R type-7 quantiles, 2.5/97.5 % two-tailed or 95 % one-tailed); departures beyond it divided by the pooled SD and
  summed; global p = (b + 1)/(B + 1), ties counted (North, Curtis & Sham 2002); clusters of ≥ 2 points and ≥ 0.5°,
  each with a p adjusted by the largest cluster of every run (Maris & Oostenveld 2007). **z-score panel as 0.2.2:**
  (observed − mean of the simulations)/their SD, envelope in the same units; peaks = local maxima of z inside the data
  range where the curve is at least 2 % of its top (0.2.2 used spline roots, no 2 % rule).
- **Reproducible:** SplitMix64 with one stream per simulation from (seed, run number), so results do not depend on
  threads; seed shown, default 1. Runs off the UI thread with progress and Cancel (Parallel.For).
- **Validation (console, scratchpad):** skyscapeR 0.2.2 vignette, RugglesRSC (37 recumbent stone circle declinations
  from Ruggles 1999, read from the package's data file), σ 2°, latitude 57°, level horizon 0°, 2000 runs: skyscapeR
  p = 0, z-peaks −30.11° (10.34σ) and −17.00° (1.09σ); ours seed 1: p = 1/2001, −30.03° (10.68σ), −17.01° (1.11σ);
  seed 2: −30.02° (10.36σ), −17.06° (1.10σ). Size under the null: 400 random-azimuth sets of 20 sightlines at 52° N,
  199 runs: rejected at p ≤ 0.05 in 5.5 % (global) and 5.2 % (any cluster), cf. skyscapeR 2.0's S01 4.25–5.85 %.
  Speed (PC): 37 structures × 2000 runs 0.1–0.2 s; 50 sightlines × 5000 runs 0.12 s.
- **Target lines at the epoch:** solstices ±ε (Vondrák mean obliquity), astronomical equinox, both mid-points in time
  between the solstices (`Archaeo.TimeMidpoints`), the four mean standstill limits ε ± i geocentric (dotted) and/or as
  seen here (mean parallax 57.0′), Sun and Moon with centre/upper/lower limb, and typed bright stars (declination of
  date by space motion, precession, nutation). Each is converted to the declination of the horizon point where it is
  seen (the inverse of the Sightline panel's limb declinations; round trip exact to 1e-4°). The plot's lines use the
  set's median latitude and horizon altitude; each table row uses its own.
- **Differences from skyscapeR kept on purpose:** normal kernels, not transformed densities; continuous uniform
  azimuths (2.0 samples a 0.01° grid); z-scores kept (2.0 removed them) because the owner asked for the z plot.
- **Sources:** CRAN skyscapeR 2.0.0 (published 2026-12-01, GPL ≥ 2; `R/statistics.R`, `R/model-simulation.R` read,
  not copied) and the archived 0.2.2 (`curvigram`, `sigTest`, `nh.Uniform`, vignette output, RugglesRSC data).
- **Save file unchanged:** `Measurement` and `measurements.v1` are untouched; the card only reads them.

## 2026-12-10 Babylonian Saros scheme; compare a text's values with the computation (Opus round 11)
Code: `AstroTool.Core/Sky/HistoricalEclipses.Saros.cs` (`SarosScheme`), `Sky/GoalYear.Compare.cs` (`GoalYear.CompareText`);
cards: Historical eclipses, mode "Babylonian Saros scheme" (`HistoricalEclipsesSaros.razor`); planet phenomena, Goal-Year
mode, "Compare with a text" (`GoalYearTextCompare.razor`). Compiled only; numbers from the console harness in the session
scratchpad (`saros11/harness`). Downloads (`saros11/dl1–dl3`): Steele 2000 (caeno.org copy), Brack-Bernsen & Steele 2005 (two copies).
- **Sources read.** Steele, "Eclipse prediction in Mesopotamia", AHES 54 (2000) 421–454: the text (pp. 431–443) and table 3;
  its tables 2 and 4 are page images that could not be read here. Brack-Bernsen & Steele, "Eclipse prediction and the length of
  the Saros in Babylonian astronomy", Centaurus 47 (2005) 181–206: table 1 prints Steele's reconstructed lunar scheme, columns
  1–24 (−746 to −314), as text. Not read: Aaboe et al. 1991 (the Saros Canon itself), Britton's papers, Huber & De Meis 2004.
- **Layout.** 38 possibilities in 223 months, groups of 8, 7, 8, 7, 8, each opening 5 months after the possibility before
  (Steele p. 431–432; BB&S § 1). Row r lies 0, 6, …, 42, 47, …, 218 months after row 1. Lunar months by the full moon that
  follows the month's new moon, solar by the new moon; a possibility is the syzygy of its lunation, the date is the syzygy's
  (or the eclipse's onset) Babylonian date at Babylon.
- **Phases.** Early scheme (Steele's "large compilation", LBAT *1414, 1415+1416+1417, *1419): row 1 of column 1 = full moon
  −746 Feb 6 (BB&S table 1), in use to at least −278 (Steele). Saros Canon (LBAT 1428): Steele's table 3 dates, groups opening
  −421 Feb 13, −418 Jun 8, −414 Mar 26, −410 Jan 12, −407 May 7 (coded as row 1 = −414 Mar 26). After the c. −250 revision:
  **inferred, not published** (Steele's table 2 was unreadable): Steele p. 442 gives −248 Apr 19 at a 5-month interval and
  −245 Sep 11 as a possibility not in the Early scheme. Of the five phases with −248 Apr 19 opening a group, three list
  −245 Sep 11; over −278 … −195 two of them miss no eclipse seen at Babylon (−248 Apr 19 as row 16 or row 31). Chose row 31
  (row 1 = −262 Jan 26): each of its 5-month gaps is one or two possibilities from the Early scheme's (row 16: three or
  four), and with it Steele's solar rule is near the best solar fit (10 misses against a best 9; row 16: 13). Steele's later
  revisions (c. −200, c. −110) are not modelled; a "your own" phase (a date is row r) covers them and the Canon variants.
  Solar: Steele p. 443, from −250 to at least −70 the solar scheme has the lunar layout and starts 4 possibilities earlier;
  coded as solar row 1 = the new moon **before** the full moon of lunar row 35 of the cycle before (the harness: "before" is
  the better half-month in every top fit). Before −250 Steele calls the solar layout uncertain (Text S, the "Solar Saros");
  the app applies the same rule to the Early phase and says so. Over −746 … −600 it misses 69 global solar eclipses, 2 seen at
  Babylon; no fixed phase does better than 58 there (the solar scheme needed frequent revision).
- **Validation 1, BB&S 2005 table 1 (912 cells).** Each date's full moon located in the Early phase: 910 in the printed
  column and row; the 2 others are year slips in the table (col 9 row 12 "−579 Aug 4" for −597; col 9 row 14 "−595 Jul 24"
  for −596). Our full moon's Julian date at Babylon (local mean time) equals the printed one in 901; 5 differ by a day with our
  full moon within 7 min of midnight (Goldstine's times against ours, −743 Jan 4 00:03, −579 Aug 14 23:53, −521 Jul 6 00:00,
  −516 Sep 6 23:55, −412 Aug 27 23:58); 4 are slips in the table (col 9 row 2 −602 Oct 26 for Oct 27, col 11 row 16 −559 Jul 9
  for Jul 6, col 13 row 37 −513 Aug 8 for Aug 6, col 21 row 15 −379 May 17 for May 27).
- **Validation 2, Steele's statements.** Early phase, −746 … −255, Babylon, nominal ΔT: 1,037 possibilities, 752 with an
  umbral eclipse, 459 seen; 10 umbral eclipses on no possibility. Seen ones: −339 Sep 29 (1.1 fingers = 0.09; Steele 0.10),
  −321 Oct 11 (1.5 fingers = 0.13; Steele "−321 Oct 20", not a full moon: a slip), −285 Nov 2 (2.0 fingers) and −281 Feb 25
  (0.2 fingers): Steele's two "unpredicted, may have been visible" after −314, which he dates −285 Oct 3 and −281 Jan 26, the
  full moons a month earlier, i.e. the possibilities the scheme had instead (his dates or his wording slipped). None seen is
  missed before −339, as Steele says ("between −746 and −340 the scheme correctly predicts every eclipse that was visible").
  Predictions he quotes: −567 Jul 4 (VAT 4946) col 10 row 37; −382 Jun 29 (LBAT 166) col 21 row 9 (a group opening):
  both possibilities. Table 3: the Canon phase gives 37 of its 38 dates; its first, "−422 Jul 20", cannot be (7 months before
  −421 Feb 13, which it marks "5 months"); ours is −422 Sep 17. −422 Aug 19 and −408 Nov 11 are Early possibilities and not
  Canon ones, as his caption says. Huber & De Meis 2004 was not reachable for a third check.
- **Fingers and onset.** As the Goal-Year Moon section: lunar umbral magnitude × 12, solar the largest phase seen at Babylon;
  onset first umbral contact (penumbral: maximum) or first contact, in UŠ from sunset or sunrise. Penumbral lunar eclipses
  count as no eclipse (they are shown, but are not "missed").
- **Compare with a text.** A text box, one value per line: Lunar Six (month, SE year, name, [day], value, sexagesimal "4;10" or
  "1,20"), sums ŠÚ+na / ME+GE₆, a planet's phenomenon on a day (Greek letter or its name), a passage by a Normal Star
  (above/below, "β Gem", "η Tauri", "#12" or part of the Babylonian name, [cubits and fingers]), an eclipse ([fingers], [onset
  UŠ after/before sunset/sunrise]). Each against the computation for that month or the nearest event of that kind (phenomena
  within 80 days, passages 40, eclipses 20, umbral ones first); Δ = text − computed in UŠ, fingers or days. Passage distance:
  latitude difference at the passage in fingers of the chosen cubit, + = the text has the planet further north. Checks: the
  LBAT 1285 lines (85, from Brack-Bernsen 1999 table 1 as in the round-10 entry) give exactly the round-10 numbers (sums rms
  1.18 UŠ; Lunar Six same day 43/57, rms 3.28 UŠ over those; eclipse days 15/14, 29/28, 14/14); 25 lines written from computed
  SE 176 phenomena and passages come back with Δ 0 and day Δ 0. No file pickers; nothing written.
- **Unverified / left.** The c. −250 phase (inferred) and the solar alignment before −250. Steele's c. −200 and c. −110
  revisions. The Saros Canon's own column numbering (cycles are named by their row 1). Speed on the phone.

## 2026-12-10 Sky view: true-of-date grid, instrument cycling, field stop (Opus round 10)
- **The RA/Dec grid of date is the true equator and equinox** (was the mean ones). The frame's 3 × 3 matrix is now
  the engine's `Rotation_EQJ_EQD`: Vondrák 2011 precession times Astronomy Engine's nutation, the same rotation the
  stars and planets are drawn with, so the grid and the stars agree to the arcsecond. Still one matrix per frame;
  `SceneFrame.TrueOfDate` tells sky.js which it got (an older frame without it is labelled "mean").
- **Nutation model**: the engine's `iau2000b`, adapted from NOVAS C 3.1 and truncated to the five largest lunisolar
  terms (18.6 yr, half year, 13.7 d, 9.3 yr, 1 yr) with arguments linear in time. Near J2000 the omitted terms are
  about 0.1–0.2″ (the largest left out, in the Moon's anomaly, is 0.07″ in longitude: from memory of the IAU tables).
- **Far from J2000.** The series is periodic, so it cannot run away; what goes wrong is the phase. Against the same
  five terms with Simon et al. 1994's polynomial arguments (IERS Conventions 2003 eq. 5.43, coefficients from memory;
  scratchpad `sky10/nutdrift.js`), the node's phase lags 4.8° at 3000 BCE, 9° at 5000 BCE, 21° at 9500 BCE: the pole
  is off by 0.8″, 1.5″, 3.5″ and the equinox (Δψ) by 1.5″, 2.7″, 6″. Leaving nutation out costs up to 17″ (9.9″ in
  the pole) at every date, and the true grid stays the better one until the phase is 60° wrong, which no date the
  app accepts reaches. So the app draws the true grid at every date, labelled "true equinox of date"; the mean grid
  is not offered (it would need a second matrix per frame). The secular terms of the amplitudes are extrapolated
  too (2″ at 9500 BCE in the 17″ term).
- **Instrument cycling: one ◎ button in the right-hand column**, under Layers, only when the list has instruments.
  Off → each instrument in Settings order → off; ones whose numbers give no field are skipped. While one is on the
  button is highlighted and shows the true field ("6.5°", "49′"), so the phone user knows which without a label
  that may be hidden. In the column, not a new place, so the labels' keep-clear boxes cover it already. No toast:
  toasts here stay until tapped.
- **Field stop.** A telescope instrument may give the eyepiece's field stop diameter instead of its apparent field:
  true field = field stop / telescope focal length × 57.2958° (the stop is the ring at the focal plane that bounds
  the view, so this is exact whatever the eyepiece's distortion; apparent field ÷ magnification can be a few per cent
  out for wide-field designs). Formula as in Tele Vue's eyepiece specifications and Harrington's "Star Ware", both
  from memory, not re-read. Stored as a new `FieldStopMm` (0 = not given): settings saved before load unchanged.
  The editor also saves the apparent field that gives the same circle (stop / eyepiece focal × 57.2958°), so a build
  from before field stops shows the same field; when both are present the field stop wins. Existing instruments
  cannot be edited (as before: remove and add).

## 2026-12-10 Goal-Year Moon sections: Lunar Six, sums, eclipses and the Goal-Year rules (Opus round 10)
Code: `AstroTool.Core/Sky/GoalYear.Moon.cs` (`GoalYear.Moon`, `ComputeMonth`, `PredictMonth`, `Stats`, `Eclipses`);
card: Goal-Year mode of `PlanetPhenomenaCard` (Moon chip, three tables). Compiled only; numbers from a console harness
in the session scratchpad (`gym10/harness`). Downloads in `gym10/dl1–dl3`.
- **Sources read.** Steele's review of ADART VI (Aestimatio 4, 2007): the ten sections, and that the Lunar Six were
  predicted from the same interval 18 years earlier ± ⅓ of a sum from 18 years or 18 years + 6 months earlier.
  Brack-Bernsen & Hunger 2002 (TU 11, SCIAMVS 3) section V, eqs. V.1–V.6 and V.1c. Brack-Bernsen & Hunger 2008
  (SCIAMVS 9, "BM 42282+42294 and the Goal-Year Method", epub.uni-regensburg.de/57957): eqs. 1–6, 1c–5c, the text's
  own forms 7–10 for the case "⅓ of the sum exceeds na (GE₆)", and "no ŠÚ or na" when equal. Brack-Bernsen, "Prediction
  of Days and Pattern of the Babylonian Lunar Six" (AfO 52, read in round 7): the day rule and KUR's eq. 6C.
  Brack-Bernsen 1999 ("Goal-Year Tablets: Lunar Data and Predictions", in Swerdlow ed., pp. 149–177;
  epub.uni-regensburg.de/58007, a scan, read page by page as images): section 7 and table 1, the whole lunar part of
  LBAT 1285 (goal year SE 194).
- **What the texts copy (corrects the brief).** Not "the second half of each month of Y − 19": one ŠÚ+na and one
  ME+GE₆ per month for the **six months before the first Lunar Six month** ("the last six months of Y − 19"; LBAT 1285:
  VII–XII SE 175). The Lunar Six are those of the months **223 lunations before each goal-year month**, so not exactly
  Nisannu–Addaru of Y − 18: for SE 194 (13 months) XII₂ SE 175 and I–XII SE 176 (Brack-Bernsen 1999, p. 158). The six
  sums are exactly the months 229 before the goal year's first six months, which the rules for NAN and KUR need; the
  later months' sums come from the Lunar Six section itself. Eclipses: those of the same 223-month span.
- **Rules as coded.** Month i from i − 223 and i − 229 (sums S = ŠÚ+na, R = ME+GE₆): NAN = NAN − S₋₂₂₉/3, under
  10 UŠ NAN + ⅔S₋₂₂₉ (TU 11 obv. 37; BM 42282+ §3); ŠÚ = ŠÚ + S/3, na = na − S/3, and if S/3 > na: ŠÚ = S/3 − na,
  na = S − ŠÚ (rev. 14′–16′), both a day later; equal: both 0 ("no ŠÚ or na", rev. 17′–18′); ME/GE₆ the same with R
  (rev. 19′–26′); KUR = KUR + R₋₂₂₉/3 (TU 11 V.6, BB&H 2008 eq. 6, reconstructed; AfO 52 prints eq. 6 with R of the same
  month but its 6C with "old − 6": followed TU 11), corrected to KUR − ⅔R₋₂₂₉ a day later when the old moon would still
  be seen next morning. **That threshold is ours**: no source gives it; 10 UŠ as for NAN. Checked over SE 100–140
  (444 months whose day 1 came as predicted): KUR days right with limit 8 UŠ 331, **10 UŠ 385**, 12 UŠ 390, 14 UŠ 351,
  16 UŠ 312, never correcting 293. Days (AfO 52): kept with the normal rule, +1 with a corrected one, −1 for every event
  of a month whose NAN needed the addition; the month before is then old length + (this month's addition) − (the
  previous month's).
- **Computed values.** `LunarCrescent.LunarSix` at the card's place (upper limbs, level horizon, standard refraction,
  no dip), the calendar's crescent rule (Schoch), no ΔT variants. Day numbers count from the Babylonian calendar's day 1
  of the month. Where the calendar's day 1 is not the rule's own first evening (29/30-day rule), NAN is the lag on the
  calendar's evening.
- **LBAT 1285 against computed, row by row** (Babylon; text − computed, UŠ):
  Sums VII–XII SE 175: ŠÚ+na −1.97, −1.63, −1.35, +0.98, −0.65, +1.60 (rms 1.4); ME+GE₆ +0.14, +0.49, +1.16, −1.20,
  −0.86, +0.75 (rms 0.85).
  Day 1 ("30"/"1"): 12 of 13 agree. XII₂ SE 175: the text has day 1 = "30" with NAN 11; ours begins a day later (NAN
  28.5; Schoch's rule rejects so thin a crescent), so that month's other five days are all one higher in the text.
  Other months, days agree: ŠÚ 9/11, na 9/10, ME 8/10, GE₆ 8/10, KUR 9/11; the misses are a near-zero interval on the
  other side (I and XI: ME/GE₆ a day apart; X: ŠÚ/na) or one KUR (IV, X). Same-day medians: NAN −3.3 (11 months; the
  text smaller, as in VAT 4956: a thin crescent is lost before it sets), ŠÚ −1.0, na +0.55, ME +0.7, GE₆ −1.4, KUR −1.8.
  ŠÚ and GE₆ smaller, na and ME larger: the text's Moon is seen longer at both horizons than our level-horizon,
  upper-limb Moon; a 12.5 m dip (the walls, eclipse-statements entry) gives about a third of it. The text mixes measured
  and predicted values (the Brack-Bernsen table drops the remarks), so this is not a test of the engine alone.
  Eclipses: the three dates transcribed, lunar XII₂ 175 "night 15", solar XII₂ 175 "day 29", lunar VI 176 "night 14":
  ours 14 XII₂ (8.7 fingers, 64 UŠ before sunrise), 28 XII₂ (total at Babylon, 15 April 136 BCE), 14 VI (9.9 fingers,
  begins before sunset, so dated by the night). The two in XII₂ are one less only by that month's late day 1. The text
  has five eclipse entries; Brack-Bernsen gives only three dates.
  The rules applied to the text's own numbers (its sums and Lunar Six) against our computed SE 194: days 8/10 (ŠÚ, na),
  7/10–11 (ME, GE₆, KUR), NAN 10/10; rms 2.4–5.6 UŠ, driven by the day swaps. No Diary of SE 194 was at hand to check
  the goal year itself.
- **Correction to round 7.** Its "Goal-Year text SE 194, year SE 176 month I" check used the month that began on
  17 March 136 BCE, which is XII₂ SE 175 (P&D's intercalary month); I SE 176 began on the evening of 16 April. Against
  the right month: NAN 23.2 (text 21, Hunger 2006 as quoted in AfO 52; Brack-Bernsen's 1999 table leaves it blank), ŠÚ
  14: 4.95 (4;10), na 15: 2.68 (4), KUR 27: 15.7 (15); ME 14: 14.4 / GE₆ 15: 0.26 against ME 15: 3;20 / GE₆ 16: 10;40
  (the evening of day 15 has the Moon rising 0.3 UŠ after sunset in ours, 3.3 before in the text). Round 7's
  unexplained "NAN 11 against 21" was the wrong month.
- **The rules against our own computed months** (goal years SE 100–140, Babylon, 507 months): day 1 where predicted
  in 444 (88 %; the rest: the calendar's Schoch rule against the texts' 10 UŠ NAN rule); in those, days right ŠÚ/na
  96 %, ME/GE₆ 97 %, KUR 87 %, and where the day is right computed − predicted median |Δ| ŠÚ 0.29, na 0.36, ME 0.41,
  GE₆ 0.43, NAN 0.62, KUR 0.62 UŠ (95 %: 1.0–1.9). Length of the month before right in 386/507 (76 %).
- **Eclipses.** `HistoricalEclipses.Find` over the source span and the goal year at the card's place. Possibilities:
  every syzygy with an eclipse, plus in each season the full (new) moon with the smallest |latitude| (5- or 6-month
  intervals result). The Babylonian Saros scheme itself (Steele 2000) is not reconstructed. Fingers = 12 × magnitude
  (lunar umbral; solar the largest phase seen, else at maximum at the site). Onset = first umbral contact (penumbral:
  maximum), solar first contact; told as UŠ after sunset / before sunrise (by day: after sunrise / before sunset).
  Predicted = onset + 6585⅓ days (the ⅓ day of TU 11 and BB&H); the refinements of Brack-Bernsen & Steele 2005 (not
  read) are not used. SE 194: predicted onsets 0.0–2.9 h from the computed ones.
- **Speed.** One goal year (about 35 months of Lunar Six and two years of eclipses) 0.7–1.1 s on a PC, Release;
  41 goal years 15 s. Not measured on the phone.
- **Not done / unverified.** KUR threshold (ours). The five eclipse entries of LBAT 1285 beyond the three dates. The
  rest of ADART VI. The scanned table was read by eye (a misread digit is possible; values as in the harness). The
  card shows the rules on computed source months only; typing a text's values in is not offered.

## 2026-12-10 Babylonian zodiac, Goal-Year texts, ΔT ± σ for planet phenomena (Opus round 9)
Code: `AstroTool.Core/Sky/BabylonianZodiac.cs`, `Sky/GoalYear.cs`, `PlanetPhenomena.DeltaTDayShifts`,
`BabylonianCalendar.MonthLunation` / public `NisannuLunation` / `BabylonianDate.Lunation`. Cards: `PlanetPhenomenaCard`
(zodiac column, ΔT ± σ column, Goal-Year mode), `NormalStarsCard` (zodiac column, star list, detail). Compiled only;
numbers from a console harness in the session scratchpad (`gy9/harness`, `gy9/signs.py`).
- **Zodiac formula.** λ(Babylonian) − λ(tropical) = C − 1.3828° × (year / 100), astronomical year. Default C = 3.20°
  ± 0.1° (Britton 2010, AHES 64: 617–663, p. 630); option C = 3.084° (Huber 1958, Centaurus 5: 192–208: 4°28′ ± 20′ at
  −100), the equation Gray (2009 §3.5) uses and Gray & Steele (2008) recommend. Read: Britton's abstract (search
  snippet of the PhilPapers record) for the formula and C; the Swiss Ephemeris documentation (astro.com, fetched
  2026-12-10) for Huber's −100 value, Britton's epoch (year 0) and both norms' Spica; Gray's thesis §3.5 for Huber's
  use. Britton's and Huber's papers themselves were not read. Default Britton because it is the newer and larger fit;
  the two differ by 0.12°. Owner question.
- **Slips noticed.** Gray's thesis prints Huber's −100 zero point as 4°22′ and the equation as λB = λT + 3.08 +
  0.013825y; with y = −100 that gives λT + 1.70, which contradicts his own −100 figure. 4°28′ (Swiss Ephemeris) gives
  3.084° at year 0 as Gray states, and the sign must be − 0.013825 y (the sign entries below confirm it).
- **System A and B.** The brief said they differ by a fixed offset from the tropical. Nothing read says the two systems
  use different zodiacs; what differs is where their solar schemes put the equinoxes in it: System B at 8° of the
  sign (Geminos I.9, quoted by Steele, "Geminos and Babylonian astronomy"), System A at 10° (only from a secondary
  source in a search snippet; Neugebauer not read). So one zodiac, two norms of origin (Britton, Huber); no A/B switch.
  The β Gem / η Psc idea of the brief: Mercier (1977, cited in the Swiss Ephemeris docs) suggests an origin tied to
  η Psc; not used.
- **Checks.** Spica (hip 65474, our ecliptic of date) at −100: Britton 29°14.9′ of ABSIN, Huber 29°07.9′ (Swiss
  Ephemeris: 29°15′02″, 29°07′59″); year 0: 29°14.9′ (29°14′58″). Sign entries in Gray's appendix D (Gray's own
  tropical longitudes, rows that parse): 49 Diary entries median 0.3° into the new sign (Britton 0.4°), 133 Almanac
  entries 0.5–0.6°, two thirds within 2° of the boundary; the scatter (sd 7–8°) includes rows the PDF text garbled.
- **Sign names.** Gray 2009 table 1.5: ḪUN, MÚL, MAŠ, KUŠÚ, A, ABSIN, RÍN, GÍR.TAB, PA, MÁŠ, GU, zib.ME. Meanings as
  Gray except MÚL "Stars" (literal; Gray glosses Bull) and ABSIN "Furrow" (as the Normal Star names here; Gray
  "Barleystalk"). Degrees within the sign shown to 0.1°; "beginning"/"end" of a sign is not modelled.
- **Goal-Year periods.** Source: Steele's review of Hunger, ADART VI (Aestimatio 4, 2007, 144–147), which gives
  Hunger's ten sections (pp. ix–xiii): Jupiter phenomena 71 y, passages 83 y; Venus 8; Mercury 46; Saturn 59; Mars
  phenomena 79, passages 47; Moon: ŠÚ+na and ME+GE₆ sums of the second half of Y − 19, eclipses Y − 18, Lunar Six Y − 18.
  The brief's list matches; its "19 y" for the Moon is the sums only. Gray 2009 table 2.6 agrees.
- **Months and shifts.** Months and computed modal shifts: Gray 2009 table 6.1 (Mercury 569 − 1 d; Venus 99 − 3,
  passages − 1; Mars 977 + 6, 581 + 14; Jupiter 878 + 1, 1027 − 7; Saturn 730 − 6, passages − 15). Shifts stated by
  procedure texts: Gray table 4.2 after Steele (Venus 8 y − 4 d in BM 45728, BM 34560, BM 41004; Mercury 46 y − 1 d
  BM 41004; Mars 47 y + 12 d BM 45728, + 4 d BM 41004; Jupiter 83 y − 7 d BM 34560, BM 41004; Saturn 59 y − 6 d BM
  41004, − 5 d BM 34560; Jupiter 71 and Mars 79 none in days). Default "texts" = the first stated value, none where
  none; options Gray's computed or none. Nothing from memory in the table.
- **Method.** Source year = Nisannu 1 to Nisannu 1 of SE (Y − P) at Babylon. A source date (lunation k, day d) is
  predicted at lunation k + months, day d + shift (whole days from that month's first sunset). "Month shift" when the
  same-named month of Y is not k + months (Gray ch. 6). Each source event is matched to the nearest unused goal-year
  event of the same kind (passages: same star and direction) within 45 days (60 for passages), goal year padded by
  45 days; Δ = computed − predicted day. Goal-year events nobody predicts are listed dim. Passages: ecliptic
  longitude, geocentric, Sachs & Hunger's 32 stars, within 15°. The Moon is named, not computed.
- **Checks against Gray** (no shift, goal years SE 60–120 at Babylon, arcus visionis): modal Δ Jupiter 0 (Gray +1),
  Venus −4 (−3; mean −3.9), Mercury −1 (−1), Saturn −6 (−6), Mars +6 (+6); ±1 day: 95, 99, 94, 97, 82 %. Passages
  SE 60–100: Jupiter −8 (−7), Venus −2 (−1), Mercury −1 (−1), Saturn −13 (−15, few and scattered near stations),
  Mars +13 (+14). Month shifts: Venus/Mercury 5 %, Jupiter 71 y 15 %, Saturn 29 %, Jupiter 83 y 41 % (Gray ch. 6: 6, 17,
  28, 44 %). Speed: 16–120 ms per section and goal year on a PC.
- **ΔT ± σ.** The search is rerun with ΔT − σ and + σ (`DeltaT.ShiftOnThisThread`, σ = cautious σ at the middle of the
  span) and each first/last visibility or Θ is matched to the same kind within 20 days; the column shows the change of
  local day, blank when neither side moves it. Stations, oppositions, conjunctions are uniform-time instants and are
  left out. At Babylon, arcus visionis: −300…−280 (σ 119 s) none of 445 visibilities moves; −1500…−1480 (σ 31 min)
  3–5 % move by a day. Off by default (it triples the run time).

## 2026-12-10 Source check 2 (Opus round 9)
Second pass over values written "from memory" (grep of DECISIONS, PROGRESS, docs and code comments for "from memory",
"unverified", "not fetched", "not seen", "recalled"). Each source was fetched and read today; copies in the session
scratchpad `src9/dl` (not in the repo). Numbers from a console harness there (`src9/harness`). Nothing run in the app.

| Item | Where used | Source read | Verdict | Change |
|---|---|---|---|---|
| Kè per day by period (100; 120 Ai 5 BCE and Wang Mang; 96 Liang 507; 108 Liang 544; 96 Qing) | `ChineseTime.Systems`, eclipse card | Suishu ch. 19 (Treatise on astronomy, zh.wikisource): 100 kè; Ai's 120 "soon abandoned", Wang Mang used it; Liang Tianjian 6 (507) 96; Datong 10 (544) 108; Chen, Tianjia era (560–566), back to 100. Sôma, Kawabata & Tanikawa 2004, PASJ 56, 887, §1 (NAO copy): 100 kè until 1628, 96 after | Confirmed, two edges corrected: 108 ended under Chen (c. 560), 96 dates from 1628 (Chongzhen reform; official under the Qing 1645) | Labels only: "100 kè (to 1628)", "108 kè (Liang 544 – Chen c. 560)", "96 kè (Liang 507–544; from 1628, Qing)" |
| How "n kè" is read | `ChineseTime.Shi`, `KeInterval`, card "kè after midnight" | Stephenson 2007, JAHH 10, 211, p. 213 and table 2: kè are intervals (after Needham et al. 1986), take the midpoint; "at 5 marks in wei" = 14.32 h = 13 h + 5.5 kè, "at the entrance to 3 marks" = start, "after 2 marks" = end. Sôma et al. §3.4–3.6: each double hour begins at 0 kè 0 fēn | Corrected: n kè is the interval n to n + 1 elapsed. The app took n exactly | Centre now n + 0.5 kè, half-width 0.5 kè plus the allowance; default allowance 1 → 0.5 kè, so the total window keeps its width (± 1 kè) and moves 0.5 kè later: 7.2 min in a 100-kè day, so ΔT limits from such a record move about −430 s |
| zǐ from 23:00 | `ChineseTime.ShiStart` | Stephenson 2007 table 1 (23–01, Sui/Tang); Sôma et al. abstract and §3.6: in Song sources (Songshi ch. 70, 76) noon is the start of wǔ, so zǐ begins at 0:00, "1 hour should be added" to Stephenson's and Steele's tables for the Song | Corrected for the Song (960–1279) | New `song` flag and a "Song count" box on the card, ticked automatically when the opened eclipse falls in 960–1279; a Song shí reading moves 1 h later (ΔT limits about −3,600 s) |
| chū / zhèng halves "from the Tang" | Units.cs remarks, card note | Sôma et al. §1 (from Yuanshi): halves of 4⅙ kè "from the end of the Tang" | Corrected wording (Stephenson 2007 reads the 761 CE zhèng as "precisely") | Text only |
| Dusk and dawn 2.5 kè from sunset and sunrise | `ChineseTime.DuskKe` | Suishu ch. 19 ("2.5 kè before sunrise it is dawn, 2.5 kè after sunset dusk"); Sôma §3.2 (Houhanshu to Jiutangshu); Stephenson 2007 p. 214 | Confirmed (Song day/night tables leave dawn and dusk out, Sôma §3.6; the watches are not affected) | None |
| Five watches gēng of five points, taken at midpoints | `ChineseTime.Watch` | Stephenson 2007 p. 214 (points of 20–30 min, midpoints); Sôma p. 888 | Confirmed | None |
| Magnitudes in twelfths and fēn | card unit select | Huber & De Meis 2004, Babylonian eclipse observations (van Gent's copy), p. 20: "12 fingers correspond to totality"; Stephenson 2007 pp. 212–213: Sui records in fifteenths ("6/15"), a Tang record in tenths. Greek digits: only Wikipedia "Digit" (Plutarch, Moralia XII); Almagest VI.7 not seen | Confirmed (Greek digits secondary only) | Card note cites them |
| Dip 1.76′ √h (refraction), geometric 1.93′ √h | `HorizonDipDeg`, `LunarCrescent.DipDeg`, both cards | Bowditch, American Practical Navigator (NGA Pub. 9, 2019), vol. 1, appendix B: D = 1.76′ √h(m), 0.97′ √h(ft). Geometric: √(2h/R) with R = 6371 km = 1.926′ √h | Confirmed | Comments cite it |
| Lag ≥ 48 min, "Babylonian rule" | `CrescentCriterion.Lag48`, crescent card | Fatoohi 1998, PhD Durham (etheses 996), p. 54: Bruin 1977 (p. 333) first called it Babylonian, without a source; pp. 117–119: an early Indian (and Arab) rule; 22 naked-eye sightings below 48 min, 16 of them Babylonian, the shortest 29 min | The rule is as the literature states it; "Babylonian" is a misattribution | Doc and card legend say so; rule unchanged |
| Fotheringham ARCV > 12.0 − 0.008 DAZ² | `CrescentSighting.Fotheringham` (flag "F" only) | Fatoohi 1998 pp. 102–103, eq. 7.1 and table 7.2 (Fotheringham 1910 itself: ADS scans answered 502) | Confirmed as Fotheringham's own "rough approximation"; his tabulated curve is up to 1.2° higher at DAZ 15–20°, and his altitude is the Moon's true altitude at sunset, not ARCV at the best time (on the almanac sunset that makes "F" about 0.8° generous) | Doc text; numbers unchanged (owner question 14) |
| Babylon 32.55° N 44.42° E | `BabylonianCalendar.Babylon`, cards | SMH 2016 supplement S3 (−694 note, p. 3); Huber & De Meis 2004 p. 27 (SMN's values, against MCC's 44.5, 32.5) | Confirmed | None |
| Cubit 2.2° | Normal Stars "Other…" start | Fatoohi 1998 pp. 8 and 17: cubit 2.2°, finger 0.092°, from Fatoohi & Stephenson 1998, "Angular measurements in Babylonian astronomy", Archiv für Orientforschung 44/45 (article not seen) | Source found (the round-7 guess was right) | For the Babylonian agent: a preset "2.2° / 24 (Fatoohi & Stephenson 1998)" in `CubitMeasure.Presets`; default stays 2.3° |
| P&D used Schoch's criterion | calendar default rule | Fatoohi 1998 p. 31: his converter and P&D's tables "both ... use the visibility criterion of Schoch" | Confirmed | None |
| P&D's Julian date = the day after the evening | `BabylonianCalendar` | van Gent's converter page: the Western dates are "post-midnight equivalents"; P&D's Nisannu 1 of SE −256 is JDN 1514074 = 23 Apr 568 BCE | Confirmed (P&D's book not seen) | None |
| Britton's "about 498 BCE" | DECISIONS only | Britton 2007 abstract (JSTOR, Calendars and Years): intercalation "frozen early in the 5th century BC" | Partly: the year itself comes from P&D's table | None |
| Meeus mean new moon 2451550.09766 + 29.530588861 k | counting only | book not found online; k = 0 is 6 Jan 2000 14:21 TT, NASA's phase catalogue has the new moon 6 Jan 2000 18:14 UT | Unverified, harmless (only numbers lunations; P&D's 8,670 months were checked consecutive) | None |
| 2024–25 stations and oppositions | DECISIONS "Modern check" | NAOJ Calendar and Ephemeris Office, "Celestial phenomena" 2024, 2025 (UT, ΔT 69.0 s); Romanian Astronomical Institute, phenomena 2024 and 2025 (UTC+2) | Oppositions and inferior conjunctions confirmed to 1–3 min. Stations: **not** on the published days. Both almanacs list stations in right ascension; the app's are in ecliptic longitude. Our engine's RA stations match the almanacs to 0–8 min | For the Babylonian agent (below) |
| Masses of 61 Cyg, 70 Oph, η Cas A, ξ Boo | `apply_binary_motions.py` | Kervella et al. 2008 table 3 (0.690, 0.605); Eggenberger et al. 2008 table 1 (0.89, 0.73); Boyajian et al. 2012 table 12 (0.972 ± 0.012); Fernandes et al. 1998, A&A 338, 455, table 3 (ξ Boo 0.90, 0.66; η Cas B 0.57 ± 0.07) | Confirmed | Comments only; no data change |
| Vondrák, Capitaine & Wallace 2011 coefficients | `Precession` | ERFA `ltpecl.c`, `ltpequ.c` (liberfa master) | Confirmed: all 130 numbers identical | None |
| Ptolemy's Phaseis: 12° (1st mag), 15° (2nd) | ARCHAEO-AUDIT text | Ptolemaeus Arabus et Latinus, work A.4.1 (B. van Dalen): al-Bīrūnī, Qānūn IX.7, pp. 1129–1132 | Confirmed (through al-Bīrūnī) | None |
| Still unverified | — | Schaefer & Liller 1990 refraction spread and the −1° ray-tracing figure (ADS 502); published 2025/2015 standstill values; three VAT 4956 values marked (m) (Diaries vol. I not available); Swiss Ephemeris's crescent treatment; MET Norway and Pleiades licences | Unverified | None; none of them sets a computed default |

- **For the Babylonian agent (`PlanetPhenomena.cs`, Planet phenomena card; not edited here).** Stations are
  turning points in apparent ecliptic longitude (right for Babylonian purposes), but almanacs list stations in right
  ascension, so the round-8 "modern check" was wrong to call them "on the published days". Measured (harness, UT):
  Mars Φ longitude 2024-12-06 23:33, RA 2024-12-07 20:58 (NAOJ 20:59); Mars Ψ 2025-02-24 02:01 / 09:37 (09:35);
  Jupiter Φ 2024-10-09 07:04 / 07:12 (07:13); Jupiter Ψ 2025-02-04 09:39 / 13:07 (13:07); Saturn Φ 2024-06-29 19:07 /
  06-30 21:13 (21:15); Saturn Ψ 2024-11-15 14:27 / 11-16 06:05 (05:57); Venus Φ 2025-03-02 00:31 / 02-28 03:24
  (03:27); Venus Ψ 2025-04-13 01:02 / 04-10 15:00 (14:59). Oppositions: Mars 02:37 (NAOJ 02:39), Jupiter 20:57
  (20:58), Saturn 04:33 (04:35); Venus inferior ☌ 01:05 (01:08); Mercury inferior ☌ on NAOJ's days. Exact
  correction: replace the round-8 "Modern check" sentence's "all on the published days" with "oppositions and
  conjunctions within 3 min of NAOJ 2024–25; stations are in longitude, almanacs give them in right ascension (same
  engine: within 8 min of NAOJ), 3.5 h to 2.6 d apart", and add to the card's note: "Stations: turning points in
  ecliptic longitude; almanacs list stations in right ascension, which can differ by hours, for Venus by days."
  Also: a cubit preset 2.2° / 24 fingers (Fatoohi & Stephenson 1998, as above), and SMH 2016 supplement S3 gives
  10–15 m as "the height of the walls of Babylon" if a walls preset for the Lunar Six eye height is wanted.
- **Effect on computed results.** Only the Chinese statements move: a kè reading 0.5 kè later (7.2 min, ΔT limits
  about −430 s), and Song-dynasty shí readings 1 h later (about −3,600 s). Everything else is text or confirmation.
- Owner questions 13–15 (PROGRESS.md).

## 2026-12-10 Eclipse record statements: typed-place clock, seasonal hours, Chinese units, altitudes, magnitude at rising/setting, skyline (Opus round 8)
- **Typed place clock.** A typed latitude/longitude has no time zone and no zone database is downloaded. The card's
  "Other place" now picks the clock: local mean time (default), sundial (local apparent time) or a standard-time
  offset the user types. Stored in `ObserverLocation.TimeZoneId` as "LMT", "LAT" or "UTC+03:00"
  (`LocalTimeZones`, `LocalClock` in `SkyTime.cs`); `ObserverClock` keeps that clock at every date (LAT = LMT + the
  equation of time). The "Sky ›" visit carries it, so the sky view's clock is no longer the device's zone for modern
  dates at a typed place. The tables show sundial and mean time as before, plus a column for a typed offset.
  `AstronomyService.Zone` returns a stand-in `TimeZoneInfo` for these ids so Settings can list them.
- **New statements** (`HistoricalEclipses.Records.cs`, `HistoricalEclipses.Units.cs`). Same method as round 6
  (sweep ΔT as a turn of the site, bisect the ends to 0.5 s):
  - Clocks: local mean time (sundial minus the equation of time, which depends on TT only and so stays exact for
    the turned site), hours after moonrise / before moonset.
  - Seasonal hours: day = sunrise to sunset in 12, night = sunset to sunrise in 12, from the actual rise and set at
    the place and date. Both the period starting before the contact and the one after are tried, so "half an hour
    before sunrise" (11.5 night hours) and values just before sunset both work. The card takes "in hour no. N"
    (N − 0.5 ± 0.5) or hours passed.
  - Chinese: kè from midnight, double hours shí (whole, chū, zhèng, with or without kè counted from the start of the
    half), night watches gēng (five from dusk to dawn, points diǎn). Kè and shí become sundial times (option: mean
    time, for a clepsydra read as mean time); gēng is its own reference. Day of 100 kè by default, also 96, 108, 120.
    **From memory, unverified (checked and partly corrected in "Source check 2 (Opus round 9)"):** which dynasty used which kè count (100 Han–Ming; 120 in 5 BCE and under Wang Mang;
    96/108 Liang 507/544; 96 Qing from 1645), chū/zhèng with kè counted from the start of the half (Tang onward),
    dusk/dawn 2.5 kè from sunset/sunrise. Stephenson 1997 (Historical Eclipses and Earth's Rotation, ch. 9) should
    settle these; not seen this round. The kè-in-a-half reading "N kè" is taken as N kè elapsed; the default
    allowance of 1 kè covers the ordinal reading too.
  - Altitude-timed: the Sun's (solar) or Moon's (lunar) apparent centre altitude above the record's horizon at the
    contact, rising or setting side by hour angle. Cubits and fingers use the Normal Stars card's `CubitMeasure`
    presets (default 2.3°, 24 fingers; round 7 entry has the sources).
  - Magnitude at rising/setting (SMH table S14 type): Sun, the phase at the sunrise/sunset that falls in the eclipse;
    Moon, the umbral magnitude at moonrise/moonset (Earth's shadow as the rest of the tool). Units: fraction,
    twelfths (Babylonian fingers, Greek digits; **from memory**), fēn of 10 or 15 (**from memory**; both checked in Source check 2).
- **Horizon and limb per statement** (`EclipseRecord.HorizonAltDeg`, `Limb`). Flat / measured skyline (apparent
  altitude, degrees) / eye height above a flat horizon (dip 1.76′ √h); limb upper (first/last glimpse), centre or
  lower (whole disc clear). Rising = the disc centre's airless altitude reaching horizon − limb offset, with Astronomy
  Engine's refraction at that altitude, semidiameters at greatest eclipse, via `SearchAltitude`. Flat + upper limb is
  exactly the old behaviour (engine `SearchRiseSet`). It applies to rising/setting statements, hours counted from
  them, seasonal hours, watches, the largest phase seen and the zero of altitudes. SMH 2016 (supplement, −694 note):
  observers on the walls of Babylon, 10–15 m, whole Moon visible, centre at true altitude −0.4°; with eye 12.5 m and
  lower limb this tool gives the same.
- **Checks against SMH 2016** (supplement tables S4, S12, S13; Babylon 32.55° N 44.42° E; harness outside the repo,
  scratchpad `ecl8/h`). S4, Almagest timings, flat horizon, ± 1 min → ΔT range (SMH's single value):
  −620 Apr 22 began 11 seasonal h after sunset 17,795–17,915 (17,800); −382 Dec 23 began ½ seasonal h before
  sunrise 17,681–17,801 (17,800), and set eclipsed from 15,698 (lower limit 15,700); −381 Dec 12 began 2½ seasonal h
  before midnight 16,019–16,139 (16,050); −381 Jun 18 began ½ seasonal h after sunset 16,390–16,510 (16,400);
  −490 Apr 25 maximum ½ seasonal h before midnight 13,830–13,950 (13,850); −719 Mar 8 maximum at midnight
  18,952–19,071 (19,050); −522 Jul 16 maximum 1 equal h before midnight 19,232–19,352 (19,250). Midpoints −59 to
  +55 s, RMS 46 s, the size expected from the different Moon (round 4 entry). −720 Mar 19 began 1½ equal h after
  moonrise 21,617–21,733 against 21,900 (−225 s). The fractions in S4 are broken in the PDF text; the readings of
  −381 Jun, −490 and −720 are mine, and the first two are confirmed by the match.
  S13, Moon rose/set eclipsed, walls (12.5 m, lower limb) / flat: −701 18,460 / 18,344 (SMH 18,450); −694 20,057 /
  19,920 (19,950); −79 11,851 / 11,726 (11,850); −189 13,088 / 13,230 (13,050): RMS 57 s with SMH's convention, 122 s
  flat. S12, Sun rose/set eclipsed: flat +1, +29, −46 s; walls and lower limb +133, −77, +104; walls and upper limb
  −54, +73, −109. So the default stays flat and upper limb; the walls are a choice on the card.
  S14 gives only SMH's ΔT, not the records' magnitudes, so nothing to compare; at SMH's ΔT the tool gives e.g. −536
  Apr 23 umbral 0.50 at moonrise, −352 Nov 22 0.75 at moonset, −189 Feb 28 0.80 at moonset (to 0.05).
- **Speed (PC):** seasonal hours and watches 130–530 ms per statement (several rise/set searches per ΔT step),
  altitudes 5–25 ms, sundial/mean/kè/shí 2–20 ms. Phone not measured.
- Rejected: a time-zone database for typed places (download, and no zone exists for ancient dates anyway); making
  the walls the default (worse for the solar records).

## 2026-12-10 Mira variables drawn at their maximum; a variable-star column (Opus round 8)
- **The gap.** stars.csv takes V from Hipparcos (I/239), which for a Mira is the average of three years of
  measurements, 2 to 5 magnitudes below the star at maximum. So seven Miras that the Bright Star Catalogue lists as
  naked-eye stars were not in the list at all (R Leo 10.35, U Ori 10.62, R Cas 9.97, R Ser 9.70, R Aqr 8.69, T UMa
  8.83, R Aur 9.96: only in tycho2.bin, at that V), and the rest sat at the faint end: Mira 6.47, χ Cyg 7.91,
  R Hya 6.40, R Car 7.43.
- **Rule** (`star_fallbacks.py`, kind 4; `build_sky_data.py` and `extend_stars.py` apply it before their magnitude
  cuts): a Hipparcos star that the General Catalogue of Variable Stars (GCVS 5.1, VizieR B/gcvs) lists as type M,
  with a V maximum brighter than 8 and at least 1 mag brighter than Hipparcos's V, gets the GCVS maximum as its V.
  Matching: the nearest list star within 15″ whose Hipparcos V lies inside the GCVS range (±0.6 mag). 128 stars.
- **Which magnitude: the GCVS maximum**, i.e. the brightest the catalogue gives. Reasons: it is defined the same way
  for every star (the Bright Star Catalogue's values are a mix: Mira 3.04, R Leo 6.02, T UMa 5.5 where the GCVS
  maximum is 6.6); and the deep-time question is whether the star could be seen, which is at maximum. Cost: a typical
  maximum is about a magnitude fainter (Mira 2.0 here, usually 3 to 3.5), and for most of its cycle the star is
  not visible at all. The sheet says so ("at its brightest, as drawn ... Hipparcos measured X on average") and shows
  the range and period. Rejected: Hipparcos's mean (the stars vanish), the midpoint in magnitudes (same), the
  Bright Star Catalogue's value (no common definition). Owner question 12.
- **Only Miras.** Other variables keep Hipparcos's V: their ranges are small or their mean is the useful value.
  T CrB (recurrent nova: 2.0 in 1866 and 1946, near 10 otherwise) stays at Hipparcos's 10.08 in tycho2.bin;
  η Car keeps the Bright Star Catalogue's 6.21.
- **Effect.** stars.csv 41,095 → 41,205 rows (110 Miras come in from below V 8; 54 of them leave tycho2.bin, which
  goes 314,300 → 314,246 stars; the rest were fainter than its V 10 limit). Brighter than 6.6: 9,862 → 9,904.
  Every Mira of the Bright Star Catalogue now has a row; of the eight objects that round 3 found missing only T CrB
  is left out, on purpose. Examples: ο Cet 2.0, χ Cyg 3.3, R Hya 3.5, R Car 3.9, R Leo 4.4, R Cas 4.4, S Car 4.5,
  R Hor 4.7, U Ori 4.8 … 44 brighter than 6.6.
  X Oph, now 5.9, passed under apply_binary_motions.py's V 6.5 line and got the Hipparcos–Gaia 25-year proper motion
  (it is a 0.3″ visual binary; 2.3′ at 3000 BCE). No constellation figure changed.
- **The var column** (last, after rv_kms; written by the new last step `scripts/data/add_variable_stars.py`):
  `designation;type;max;min;band;period;hipparcos_v` for each list star that the GCVS lists (3,422 of 41,205;
  entries of type CST, "found constant", are skipped; in bands other than V only entries within 2″). The last field
  is set only for the 128 Miras drawn at maximum. `CatalogStar.Variability`, `VariabilityText`, `HipparcosVMag`,
  `VariableName`; the sheet gets a "Variable star" row; `DisplayName` falls back to the GCVS name before "HIP …"
  (R Leo, U Ori, χ Cyg had no name); search finds "R Leo". `add_radial_velocities.py` and
  `apply_binary_motions.py` keep the column (rv_kms is looked up by name now). Pipeline, in order: build_sky_data,
  extend_stars, build_tycho, add_radial_velocities, apply_binary_motions, add_variable_stars. Rerun on the same
  downloads: the last three are idempotent (checked byte for byte), and the whole chain reproduced the old files
  exactly before this change.
- **Licence.** GCVS: a CDS/VizieR catalogue (rights page cds.unistra.fr/vizier-org/licences_vizier.html answered 404
  again); measurements, credited in Settings, the same position as the other CDS catalogues (owner question 9).

## 2026-12-10 Castor and Porrima on their centre of mass (Opus round 8)
- **What:** `scripts/data/apply_binary_motions.py` now also rewrites the proper motion of Castor (α Gem, HIP 36850)
  and Porrima (γ Vir, HIP 61941), both Babylonian Normal Stars. Round 5 had left both out (neither pair is in Gaia
  DR3 as two stars; Porrima was taken off the Hipparcos–Gaia rule by hand).
- **Method:** a published visual orbit (Sixth Orbit Catalog, downloaded from GSU 2026-12-10) and a mass ratio give
  the centre of mass's offset from either star at any date. The proper motion then joins two places of the centre of
  mass decades apart, from catalogues that measured a star whose offset the orbit knows. Same idea as FK6's "μ0"
  (Wielen et al. 1999) and as round 5's Sirius.
  - Castor: orbit and masses Torres et al. 2022, ApJ 941, 8 (ORB6 CIA2022d: P 459.1 yr, a 6.722″, e 0.338). Mass
    ratio f = M_B/(M_A+M_B) = 0.441 from the a³/P² of the two inner spectroscopic-interferometric orbits (the
    parallax cancels; their sum matches the AB orbit to 0.01 %). Places: FK5 (I/149A, FK 287) at its central epochs
    1940.4 (RA) and 1918.5 (Dec), and Hipparcos's component A at 1991.25 plus f × the orbit's A–B offset.
    FK5's place is the centre of mass: at J2000 it lies 0.448 of the way from A to B, 7 mas off the line.
    Hipparcos's own proper motion is not used: its 9-parameter solution gives both stars one motion (relative motion
    not fitted), and I/239 and I/311 differ by 15 mas/yr.
  - Porrima: orbit Scardia et al. 2007, AN 328, 146 (ORB6 Sca2007c: P 169.1 yr, e 0.88, periastron 2005.5). f = 0.497
    (V 3.48 and 3.53, mass ∝ L^¼). Places: Hipparcos's A at 1991.25 (its component solution has the relative motion)
    and Gaia DR3 3683687763520080384 at 2016.0, which is B: its proper motion (−605.2, +85.7) is what the orbit
    predicts for B (−607.3, +85.3), not for A (−534, −62). The orbit's relative motion at 1991.25 (92.6, −100.1 mas/yr)
    matches Hipparcos's measured B−A (92.8, −99.7).
- **Values** (mas/yr; Hipparcos I/311 → new; place shift in the J2000 frame):

  | Star | Hipparcos | New | 3000 BCE | 10,000 BCE | Checks |
  |---|---|---|---|---|---|
  | Castor | −191.45, −145.19 | −172.93, −98.17 | 4.2′ | 10.2′ | FK5's own pm −171.6, −98.7; Hipparcos A + f × orbital velocity −178.8, −105.2 (I/239) and −163.9, −102.2 (I/311) |
  | Porrima | −614.76, +61.34 | −568.48, +10.17 | 5.7′ | 13.5′ | Hipparcos A, B pm weighted by mass −570.6, +11.1; Gaia B less its orbital velocity −568.4, +11.5; f fitted from those two 0.499 |

  Spread of the checks: about 7 mas/yr for Castor (35″ at 3000 BCE), 2 mas/yr for Porrima (10″).
- **Places kept:** the J2000 place of each row stays Hipparcos's star A, so the row runs parallel to the centre of
  mass, 1.7″ (Castor) and 0.7″ (Porrima) off it. Parallax and radial velocity unchanged.
- **Not re-read today:** the two orbit papers themselves (the elements are ORB6's); the Castor masses are derived
  from ORB6's elements, not quoted. Licence: ORB6 is a USNO/GSU compilation, credited in Settings; FK5 and Gaia DR3
  were already credited (owner question 9).

## 2026-12-10 Babylonian calendar, Lunar Six dip, planetary Greek-letter phenomena (Opus round 8)
Code: `AstroTool.Core/Sky/BabylonianCalendar.cs`, `Sky/PlanetPhenomena.cs`, `LunarSixOptions.ObserverHeightM` and
`LunarCrescent.DipDeg`, `HeliacalPhysical.PlanetTwilight` (one twilight, same verdict as `Find`). Cards: Babylonian
dates on `NormalStarsCard` and the Lunar Six (`LunarCrescentCard`), new `PlanetPhenomenaCard` after Normal Stars.
Compiled only (rule until 2026-12-11); numbers from a console harness in the session scratchpad (`bab/harness`).
- **Source of the calendar.** Parker and Dubberstein, *Babylonian Chronology 626 B.C.–A.D. 75* (4th ed. 1971), read
  through R. H. van Gent's Babylonian calendar converter (webspace.science.uu.nl/~gent0113/babylon/, file
  `stylefiles/babycal_dat.js`, fetched 2026-12-10): the day 1 (Julian day number) of all 8,670 months from Nisannu
  626 BCE to Addaru 76 CE with year and month (VI₂, XII₂ coded), and a king list by SE year. The book itself was not seen.
  Only facts are in the code: the 48 intercalary years before the cycle, the cycle rule, P&D's four departures from it,
  the kings. P&D's day-1 dates are used only to check (not copied in).
- **What the table says.** From SE −187 (499/498 BCE) every year follows the 19-year cycle: Addaru II in SE years ≡ 1,
  4, 7, 9, 12, 15 (mod 19), Ulūlu II in ≡ 18; except SE −134 (447/446) and −115 (428/427) with Addaru II in place of
  Ulūlu II, and SE −73 (386/385) Addaru II / −72 (385/384) none in place of the reverse. Before that, irregular. This
  matches Britton's "about 498 BCE" for the start of the cycle (quoted in the brief; Britton 2007 not read).
- **Method.** Lunations are numbered as in Meeus ch. 49 (mean new moon 2451550.09766 + 29.530588861 k, TT; from
  memory, used only to count). P&D's first Nisannu (5 April 626 BCE) is lunation −32,464, and every one of their
  8,670 months is the next lunation after the one before (checked: no gaps). Year, month and intercalary flag follow
  from the table; day 1 is our own first crescent at Babylon (`LunarCrescent`, 29-or-30-day rule), so a date can be a
  day off P&D where the crescent is borderline. Days run from sunset to sunset at Babylon (the almanac sunset).
  P&D's Julian date is the day after the evening that begins the Babylonian day (their 23 April 568 BCE = evening of
  22 April), checked against VAT 4956.
- **Default rule Schoch (Indian), not Yallop.** P&D computed with Schoch's criterion. Against their day 1: Schoch 8,114
  of 8,670 the same day (93.6 %), 439 a day early, 115 a day late, 2 by two days; Yallop A–B 8,004 (92.3 %); Odeh A
  88 % (late), lag 48 min 88 %, Yallop A–C 83 % (early). End to end, `DateOf` at 3,000 random instants gives P&D's
  day, month and year 93.4 % of the time. One outside check: the Diary BM 36390 puts the lunar eclipse of 20 Sept
  331 BCE (evening) on 13 Ulūlu; P&D's table and ours both give 14, so the month began a day later than either
  computation (van Gent's page caption; the tablet not read).
- **Outside the table.** After 76 CE the cycle is carried on (marked "*": no tablets). Before 626 BCE (marked "?"),
  Nisannu is the month whose mean conjunction falls 8.4 days before to 21.1 after the spring equinox: the window
  centred on P&D's 626–500 BCE mean (+6.4 d; their range there −23 to +31 d, so a year can be a month off). The 13th
  month of such a year is called XII₂ without evidence.
- **Years and kings.** SE from 311 BCE (Arsacid = SE − 64 shown beside it); before that the king and regnal year from
  van Gent's list (P&D): accession years count to the old king; 626/625 is shown as "Nabopolassar, accession year";
  Alexander III's Babylonian years continue his Macedonian count (+6), Philip III and Alexander IV +1 (van Gent's
  offsets, not checked against P&D). Kings are named up to SE 160 as in van Gent; SE only after that.
- **Lunar Six dip.** `ObserverHeightM` lowers the level horizon by 1.76′ √h (navigators' rule with terrestrial
  refraction; geometric 1.93′ √h; both from memory). Default 0 m. The brief asked for the walls of Babylon "as SMH
  2016 use", but SMH 2016 (Proc. R. Soc. A 472, read 2026-12-10 on PMC) use no height: Babylon "lies in a flat plain",
  no horizon-profile correction, mean refraction 34′. So 0 m stays the default and the height is a setting (owner
  question). Note (main session, merging round 8): the two agents agree. The paper itself uses a flat plain, but
  SMH's supplement note to the −694 record puts observers on the walls (10–15 m) for rising/setting eclipses (see the
  eclipse-statements entry above). Eye height ≈ 12.5 m is therefore a sourced alternative here too. Effect, GN 10767 (Huber's month in Brack-Bernsen): 0 m ŠÚ 13.31 na 1.96 ME 7.90 GE₆ 1.36; 10 m 13.00,
  2.25, 8.20, 1.07; 30 m 12.78, 2.47, 8.42, 0.85 (Huber 13.1, 2.2, 8.0, 1.3); NA and KUR move < 0.02 UŠ. The Babylonian
  days of that month (SE 181 IV 1, 12, 13, 13, 14, 27) agree with Huber's day numbers. Not applied with a skyline.
- **Planetary phenomena: definitions.** Γ Φ Θ Ψ Ω (outer), Ξ Ω Γ Σ (Venus, Mercury) as in Gray 2009 table 1.4
  and the usual literature. Visibility steps day by day outward from each conjunction: the first seen twilight after it
  is Γ / Ξ, the first seen stepping back from it is Ω / Σ (so a first sighting is the first, whatever the Moon does
  later). Θ: stepping back from opposition, the first evening on which the planet rises after sunset with the Sun at
  least AV down. Stations: extremes of apparent longitude on the true ecliptic of date (golden section to ~1 min).
  Oppositions and conjunctions refined to apparent longitude of date.
- **Visibility thresholds.** Default: arcus visionis, the Sun's true altitude ≤ −AV when the planet is at true altitude
  0 (the definition `Heliacal` uses for stars), with Ptolemy's values, Almagest XIII.7 (Toomer 1984): Saturn 11°,
  Jupiter 10°, Mars 11½°, Venus 5°, Mercury 10° (as already tabulated in docs/research/heliacal-visibility.md, with
  Schoch's ranges). Option: the app's physical model, each twilight as `HeliacalPhysical` judges it (Schaefer;
  k derived, humidity 40 %). Θ is always by arcus visionis.
- **Against Babylonian records** (Babylon, ΔT as the app; record texts as quoted in Gray 2009, appendix B and table
  2.5, thesis fetched from etheses.dur.ac.uk/101; month of the record not in the excerpt, so the month is taken to be
  ours (the sign agrees) and only the day compared):
  Saturn Γ SE 38 rec. 21 (ideal 19): AV 14 XII, physical 26 XII. SE 102 rec. 22: AV 20 II, phys 27 II. SE 109 rec.
  ~11 (ideal 11): AV 9 V, phys 17 V. SE 126 rec. 22 (ideal 21): AV 21 XII, phys 6 XII₂. SE 143 rec. 27: AV 23 VI,
  phys 29 VI. Saturn Ω SE 148 "from the 11th I did not see it": AV 15 VIII, phys 7 VIII. Saturn Θ SE 48 rec. 18: ours
  10 IX, 13 days before opposition (the record fits AV ≈ 4–5° for Θ, if the month is IX). Venus Γ SE 192 rec. ~25:
  AV 20 I, phys 25 I. Mercury Ω SE 206 rec. 5: AV 7 III, phys 27 II.
  So Ptolemy's AV is 1–7 days early for Saturn Γ (implied Babylonian AV ≈ 12–13°, inside Schoch's 10.5–13°), the
  physical model 2–14 days late (it implies 14–18° for Saturn, too strict at Babylon's derived k); for Venus the
  model hit the day; Mercury one case each way. Hence arcus visionis is the default rule on the card.
- **Modern check** (Astronomy Engine; values I remember from almanacs, not fetched; Source check 2: the stations are not on the almanacs' days, which list stations in right ascension): Mars Φ 2024-12-06 23:33 UT,
  ☍ 2025-01-16 02:37, Ψ 2025-02-24 02:01; Jupiter Φ 2024-10-09 07:04, ☍ 2024-12-07 20:57, Ψ 2025-02-04 09:39;
  Saturn Φ 2024-06-29, ☍ 2024-09-08 04:33, Ψ 2024-11-15; Venus Φ 2025-03-02, inferior ☌ 2025-03-23 01:05, Ψ
  2025-04-13; Mercury inferior ☌ 2024-08-19, 2024-12-06, 2025-03-24. Source check 2: oppositions and
  conjunctions within 3 min of NAOJ 2024–25; stations are in longitude, almanacs give them in right ascension (same
  engine: within 8 min of NAOJ), 3.5 h to 2.6 d apart.
- **From memory, not checked against a source** (Source check 2 has found sources for most): Meeus's mean-new-moon constants (counting only); the dip rule 1.76′ √h;
  the 2024-25 almanac dates above; that P&D used Schoch's criterion; Britton's 498 BCE (from the brief).
- **Speed (PC, Release).** Calendar: about 20–25 ms per block of 6 months touched, then ~0.1 ms per date; P&D's whole
  range (8,670 months) in 8 s. Planet phenomena, arcus visionis: 30–70 ms per planet and two years; physical 50–280 ms
  (Mercury the slowest).
- **Not done.** Recorded-month check of the planet records (needs the Diary month); Θ threshold of its own; Jupiter
  and Mars records; the Babylonian sidereal zodiac sign of each phenomenon; ΔT ± σ for phenomena; the walls of Babylon
  as a preset height (no source for a height found).

## 2026-12-10 Close approaches (Normal Stars): list, cubit, method and what it agrees with (Fable round 7)
- **What it is.** Tools page card "Close approaches (Normal Stars)" (`Components/Pages/NormalStarsCard.razor`), engine
  `AstroTool.Core/Sky/CloseApproaches.cs`, table and units `AstroTool.Core/Sky/NormalStars.cs`. Passages of the Moon,
  Mercury … Saturn by the Normal Stars, a chosen star, or the other planets.
- **Which stars.** 37 entries: the 32 of Sachs & Hunger (ADART I, 1988, pp. 17–19) plus π Sco, the two groups of
  four in Sagittarius (stood for by μ Sgr and ξ² Sgr), ψ¹ Aqr and ε Psc; no. 37 (rear basket of the Great One) is left
  out, no accepted identification. Default set: the 32. Selectable: Jones's 28 core stars, all 37.
  Sources actually read (2026-12-10): All Skies Encyclopaedia, entry MUL₂.ŠID.MEŠ (ase.exopla.net; names in sign
  transliteration, translations, identifications; it states its list equals Sachs–Hunger / Hunger–Pingree except
  nos. 28, 31–32, 36–38). Second source: J. Gray, PhD thesis Durham 2009 (etheses.dur.ac.uk/101) §3.1: "ADART Vol. I
  details 32 Normal Stars"; Jones (2004) has 28 core stars; the Normal Star Almanacs use 31 = 28 + η, γ Cnc + δ Sco;
  δ Cnc is the core star of the four in Cancer, β Sco of the Scorpion's head; the written names of those six agree.
  L. Hollywood, MSc thesis Durham 2002 (etheses.dur.ac.uk/3978): "Sachs (1974) listing 31 and Hunger and Pingree 32".
  So "the 31" of the brief is Sachs 1974's count; the list in print is 32. Sachs & Hunger, Jones 2004 and
  Roughton–Canzoneri 1992 themselves were not available (paywall; ADS scans returned 502): everything is through
  the three sources above. Names are shown as written (logograms), with a translation; no normalised Akkadian
  reading is given because none of the sources read gives one per star.
- **Cubit and finger.** Selectable; default **2.3° with 24 fingers**. What the sources say: Sachs 1974 (quoted in
  Hollywood p. 12) "cubits of 2° and fingerbreadths of 5′"; Rochberg 2004 (The Heavenly Writing; read only as a passage reposted on a blog found by web search, the book itself not seen)
  "12 fingers = 1°", the cubit "as 30 fingers, others as 24 fingers", "reckoned variously as 2° or 2½°", the Diaries
  suggesting "something just a little more than 2°"; Gray p. 20: 24 fingers, intended 2°, "in practice around 2.3°"
  (Jones 2004); Bremner 2025 (britastro.org) on Jones's 1049 passages: mean 2.3° per cubit, least step 1 finger =
  1/24 cubit. Hollywood works with 2.5°. So yes, a 30-finger cubit exists: it is the 2½° cubit of 5′ fingers.
  Presets: 2.3°/24, 2°/24, 2½°/30, 2½°/24, and any value. The brief's "2.2°" was not found in a source read (it may be
  Fatoohi & Stephenson's figure): reachable through "Other…", which starts at 2.2.
- **Convention.** Default instant = equal ecliptic longitude of date (Graßhoff's reading, the one Jones computes);
  right ascension and least separation are options and the card says which is in use. Above = north, below = south,
  behind = east, in front = west (checked on −132 Oct 28: after the occultation the Moon is "behind" Regulus).
  The detail also splits the offset along and across the equator, because the Diaries do not say how the directions
  were judged (Gray p. 20 on Jones's reference-line idea).
- **Method.** Apparent geocentric vectors from the engine (light-time, aberration), stars with space motion and
  annual aberration (20″ matters for occultation times: 40 s), projected on the mean ecliptic/equator of date
  (`Precession`). Nutation left out (cancels in differences). Coarse scan on the geocentric function (6 h steps for
  the Moon, 1 day for planets, with a look at turning points so a planet that crosses and recrosses between samples
  is not lost), then a root of the full function. "Seen from the place" (default on) puts the Moon's parallax in.
  Occultation: least topocentric separation against the Moon's radius (1737.4 km, smooth limb), contacts by root.
  ΔT effect: the same search under `DeltaT.ShiftOnThisThread(±σ)`, σ = `CautiousSigmaSeconds`.
- **Agreement** (console harness outside the repo, Babylon 32.55° N 44.42° E, SMH ΔT as the app has it; rerun
  2026-12-10 after the turning-point fix below, same figures). Gonzalez prints Babylon as "long. = 42.42 deg E", a
  slip for 44.42 (his results only fit 44.42).
  - Star places against Sachs & Hunger's own (Gray tables 3.1a, 3.2a; −300 and 0): η, γ, δ Cnc, β, δ Sco within
    0.05° in longitude and latitude. θ Cnc latitude: the thesis prints −0.1, Hipparcos gives −0.96 (the star is 0.8°
    south of the ecliptic today, so the printed figure looks like a slip).
  - Jones's worked passage (in Bremner 2025, table 2): −270 Oct 21, Mars 172.052° / +1.098°, Spica 172.316° /
    −1.906°, difference −0.264° / 3.005°, recorded 1½ cubits above. Ours, geocentric, at Oct 22 00:00 LMT (the
    midnight after the evening of the 21st): Mars 172.065° / +1.099°, Spica 172.327° / −1.907°, difference −0.262° /
    3.006° = 1½ cubits at 2°, 1 cubit 7 fingers at 2.3°. The passage itself (equal longitude) is Oct 22 09:34 LMT, by day.
  - Occultations and appulses quoted with dates by Gonzalez 2017 (arXiv:1705.08946, from Sachs & Hunger): all six
    star occultations happen at Babylon at the stated part of the night: Antares −79 Sep 23 (in 18:24 LMT, Sun −5°),
    −111 Jun 28 (20:48, nearly grazing), −283 Feb 22 (04:15); Regulus −132 Oct 28 (in 04:10, out 05:31; at dawn the
    Moon 4 fingers behind, record: 2 fingers behind) and −289 Jun 10 (in 21:18); Aldebaran −328 Sep 30/Oct 1 (out
    02:52, record "came out"). Planets: Jupiter −84 Jan 10 (in 23:00), Mars −284 Oct 18/19 (in 00:32), Saturn −289
    Jun 11 (in 22:11), Venus −124 Sep 4 by day (in 07:39; the record's "20?°" after sunrise would be 06:50, reading
    doubtful, as Gonzalez says), Jupiter −226 Jun 5 (in 20:13, nearly grazing; at dusk the Moon 5 fingers in front
    of Jupiter, record: 4 fingers). Saturn −123 Jan 9: ours misses by 0.8′ (record "entered the southern horn"; the
    side is right, the Moon passes north of it); ΔT + σ brings it to 0.6′. Gonzalez needs ΔT ≥ 12,300 s for an occultation
    here (the model has 11,860 ± 102 s) and calls this and the −124/−111 events a discordant cluster; a smooth limb
    and σ(ΔT) ≈ 100 s cannot decide a graze this close.
  - Not reproduced: −226 Jun 5 "[the Moon was] 1½ cubits behind θ Leonis" (ours: at θ Leo's longitude, 8.6° below;
    by the equator 2.8° in front). The words in brackets are a restoration, and Gonzalez reads the entry as the
    formula of a predicted occultation, not an observed one. −84 Jan 10 (last part of the night = dawn of Jan 11) "[½ cubit …] ρ Leonis,
    6 fingers high to the north": ours 2.0° behind and 1.0° above by the ecliptic; by the equator 2.2° behind and
    0.47° north. The northward 6 fingers fits the equator split (5–6 fingers at 2°–2.3°); the "½ cubit" does not.
- **What was checked against what.** From documents fetched and read on 2026-12-10 (copies kept outside the repo):
  the 32/28/31 counts and the six Cancer/Scorpius names (Gray 2009), Sachs 1974's 2° and 5′ and his count of 31
  (Hollywood 2002), Gray's table 3.1a star places, Jones's −270 Mars/Spica figures and the 2.3°/1049 passages
  (Bremner 2025), and every occultation record, date and ΔT bound quoted above (Gonzalez 2017). Names and
  identifications: All Skies Encyclopaedia; Hipparcos numbers checked against stars.csv designations. Rochberg's
  wording: a blog repost only (see the cubit note). From memory, not checked against a source (both confirmed in Source check 2): Babylon at
  32.55° N 44.42° E being Stephenson's (and SMH 2016's) site, and the guess that the brief's 2.2° is Fatoohi &
  Stephenson's.
- **Planet turning points (fixed 2026-12-10, Opus).** The first version found a planet's double crossing near a
  station by minimising |difference|, which has two zeros when it does cross; the search could settle on the outer
  side of either and drop both passages. It now finds the extreme of the signed difference (the turning point
  itself) and splits there; where aberration alone carries the full function across zero it takes the single root.
- **ΔT.** At −300 σ ≈ 2 min: the Moon's passage moves 2 min on the clock and 0.02° at a fixed time; an occultation
  can flip only when grazing. The card shows − σ / nominal / + σ for every Moon passage and for planets when σ ≥ 1 min.
- **Speed (PC, Release; rerun 2026-12-10, −300 to −290 / −200).** Moon × 32 stars 1.0–1.6 s per decade (4,100–4,200
  passages); Moon × 5 planets 1.1–1.5 s per decade; a planet × 32 stars 0.5–1.1 s per century in longitude or right
  ascension, up to 1.6 s for least separation; a planet × the other planets 1.5–2.6 s per century.
  Limits on the card: 20 years for the Moon, 500 for a planet, 20,000 rows. Phone not measured.
- **Not done.** Babylonian calendar dates for the rows (the Lunar Six agent's month starts could supply them);
  stations and first/last visibilities relative to Normal Stars; the lunar limb profile; extinction and magnitude in
  "seen"; a measured skyline; cuneiform signs.

## 2026-12-10 ΔT lunar-ephemeris term refitted on 41 records: 0.42 s/cy² before 755 CE (was 0.53) (Fable round 6)
- **What was done.** Every solar record of Stephenson, Morrison & Hohenkerk 2016 (Proc. R. Soc. A 472:20160404)
  tables S10 (untimed total and annular) and S11 (untimed partial) whose place could be fixed was run through the
  app's engine (`HistoricalEclipses.Find`, central-path ΔT limits at the place, DE441-fitted Moon) and the limits
  compared with theirs. Source: the paper's supplementary files from Europe PMC
  (https://www.ebi.ac.uk/europepmc/webservices/rest/PMC5247521/supplementaryFiles: `rspa20160404supp1.pdf` for the
  commentary and sites, `rspa20160404supp2.zip` for `Table-S10.txt`, `Table-S11.txt` …), kept outside the repo. A
  limit in ΔT is absolute, so the comparison does not depend on the term being fitted. Harness outside the repo
  (scratchpad `work/refit`, `work/fit*.py`).
- **Which records.** The tables give year, limits and region only. Sites printed in the supplement's commentary
  (S3), marked *: 14 place-records. For the others the record's well-known place was tried (Qufu for the Chunqiu,
  Chang'an and Jiankang for the Han to Tang treatises, Athens for Thucydides' eclipse …) and kept **only if the
  app's window reproduces SMH's in both limits (width within 45 s) or in the one critical limit**: 27 more. Left
  out because the place is not known to me or no trial place reproduced the window: −309 (Agathocles, at sea), 840,
  1147, 1178, 1185 and 1221 (limits rounded to 100 s or more), 1239, 1330, 1406, 1431, 1485, 1605; and 1567
  (Clavius, limb profile: ours 114–184 against their 145–165, midpoint −6 s). In all **41 records, 75 limits,
  709 BCE to 1575 CE**.
- **Offsets, ours − SMH (s), and what the new term leaves** (model = 0.42 × ((755 − year)/100)², 0 after 755):

  | Year | Place | SMH limits | Ours | Ours − SMH (low / high) | Model | Residual |
  |---|---|---|---|---|---|---|
  | −708 | Qufu* 35.53N 117.02E | 20160–21100 | 20266–21200 | +106 / +100 | 90 | +16 / +10 |
  | −600 | Qufu | 21120–21900 | 21146–21963 | +26 / +63 | 77 | −51 / −14 |
  | −548 | Qufu | 16160–21640 | 16250–21707 | +90 / +67 | 71 | +19 / −4 |
  | −430 | Athens 37.98N 23.73E | 11760–12620 | 11846–12675 | +86 / +55 | 59 | +27 / −4 |
  | −393 | Chaeroneia 38.40N 22.90E | 12640–14280 | 12657–14269 | +17 / −11 | 55 | −38 / −66 |
  | −241 | Babylon 32.55N 44.42E | 11680–12260 | 11723–12290 | +43 / +30 | 42 | +1 / −12 |
  | −187 | Chang'an 34.35N 108.88E | 13780–14100 | 13815–14119 | +35 / +19 | 37 | −2 / −18 |
  | −180 | Chang'an* | 11780–12700 | 11828–12751 | +48 / +51 | 37 | +11 / +14 |
  | −135 | Babylon* | 11220–12140 | 11256–12179 | +36 / +39 | 33 | +3 / +6 |
  | −79 | Chang'an | 8160–8460 | 8171–8477 | +11 / +17 | 29 | −18 / −12 |
  | −27 | Chang'an | 8050–9480 | 8077–9503 | +27 / +23 | 26 | +1 / −3 |
  | −9 | Babylon | 8640–10720 | 8671–10756 | +31 / +36 | 25 | +6 / +11 |
  | 71 | Chaeroneia* (low), Athens* (high) | 9440–9830 | 9442–9841 | +2 / +11 | 20 | −18 / −9 |
  | 120 | Luoyang 34.75N 112.47E | 8140–8980 | 8171–9000 | +31 / +20 | 17 | +14 / +3 |
  | 360 | Jiankang 32.03N 118.78E | 7100–9420 | 7136–9461 | +36 / +41 | 7 | +29 / +34 |
  | 454 | Jiankang* | 6120–7900 | 6078–7902 | −42 / +2 | 4 | −46 / −2 |
  | 494 | Jiankang | 5980–6600 | 5991–6607 | +11 / +7 | 3 | +8 / +4 |
  | 702 | Chang'an 34.27N 108.90E | 1440–2720 | 1447–2746 | +7 / +26 | 0 | +7 / +26 |
  | 729 | Chang'an | 400–1180 | 406–1190 | +6 / +10 | 0 | +6 / +10 |
  | 761 | Chang'an* | 1700–3260 | 1710–3282 | +10 / +22 | 0 | +10 / +22 |
  | 822 | Chang'an | 4000– | 4017– | +17 | 0 | +17 |
  | 873 | Nishapur 36.22N 58.80E | 1820–3740 | 1815–3743 | −5 / +3 | 0 | −5 / +3 |
  | 912 | Cordoba 37.88N 4.77W | –2580 | –2600 | +20 | 0 | +20 |
  | 968 | Constantinople 41.02N 28.98E | 1560– | 1563– | +3 | 0 | +3 |
  | 975 | Kyoto 35.03N 135.75E | 1160–4480 | 1132–4439 | −28 / −41 | 0 | −28 / −41 |
  | 1004 | Cairo 30.05N 31.25E | 1760–1980 | 1764–1935 | +4 / −45 | 0 | +4 / −45 |
  | 1061 | Baghdad 33.33N 44.42E | 800–2140 | 790–2131 | −10 / −9 | 0 | −10 / −9 |
  | 1124 | Novgorod* 58.50N 31.33E | 980–2700 | 977–2703 | −3 / +3 | 0 | −3 / +3 |
  | 1133 | Reichersberg* 48.34N 13.37E | 520–1740 | 535–1736 | +15 / −4 | 0 | +15 / −4 |
  | 1133 | Augsburg* 48.37N 10.90E | −60–1160 | −45–1157 | +15 / −3 | 0 | +15 / −3 |
  | 1135 | Lin'an 30.25N 120.17E | 1840–3800 | 1857–3800 | +17 / 0 | 0 | +17 / 0 |
  | 1176 | Antioch 36.20N 36.17E | –1600 | –1598 | −2 | 0 | −2 |
  | 1241 | Reichersberg* | 460–1380 | 443–1392 | −17 / +12 | 0 | −17 / +12 |
  | 1241 | Stade* 53.60N 9.48E | 620–1630 | 615–1620 | −5 / −10 | 0 | −5 / −10 |
  | 1267 | Constantinople | –800 | –803 | +3 | 0 | +3 |
  | 1275 | Lin'an | −740–1280 | −731–1283 | +9 / +3 | 0 | +9 / +3 |
  | 1292 | Dadu 39.92N 116.42E | −60–1820 | −62–1818 | −2 / −2 | 0 | −2 / −2 |
  | 1361 | Songjiang* 31.00N 121.22E | 500–1760 | 514–1774 | +14 / +14 | 0 | +14 / +14 |
  | 1415 | Prague 50.08N 14.42E | –680 | –696 | +16 | 0 | +16 |
  | 1560 | Coimbra* 40.22N 8.42W | −480–220 | −492–211 | −12 / −9 | 0 | −12 / −9 |
  | 1575 | Songjiang* | –1390 | –1384 | −6 | 0 | −6 |

  By era (75 limits; mean offset, then mean and RMS residual after the new term):
  −720…−500: n = 6, +75, −4, 24 · −500…−300: 4, +37, −20, 41 · −300…−100: 8, +38, 0, 10 · −100…100: 8, +20, −5, 12 ·
  100…500: 8, +13, +6, 24 · 500…800: 6, +13, +13, 16 · 800…1000: 7, −4, −4, 21 · 1000…1200: 13, −2, −2, 15 ·
  1200…1400: 11, +2, +2, 10 · 1400…1600: 4, −3, −3, 11.
- **What the data say.**
  1. After 800 CE there is no offset: 21 records, mean +0.1 s, scatter 13 s (of one record's midpoint). So nothing
     is added there, as before; the floor of the comparison is about 13 s a record (SMH's limits are rounded to
     20 s; the rest is the path edge: lunar latitude, radius and place).
  2. Before that the offset grows into the past as round 5 found, but less steeply than 0.53: with the end year
     kept at 755, least squares over all 41 records gives b = 0.38, least absolute residuals 0.46, the 14 printed
     sites alone 0.48, all records but the two worst (−600 and −393, both at places I supplied) 0.46. The end year
     is not determined: 600 to 950 fit within 0.1 s of RMS of each other (free fit: b = 0.30 from 900).
  3. Nothing asks for more than the c² form: a parabola from any epoch after 1000 (the physical form for a
     difference in tidal acceleration; best 0.24 s/cy² from 1050) or a straight line (6 s/cy from 450) fit no
     better (RMS of the 75 limits 18.4 and 18.7 s against 18.3–18.5).
- **Decision.** `DeltaT.LunarCorrectionSecondsPerCentury2` = **0.42** (was 0.53), `LunarCorrectionEndYear` stays
  **755**. 0.42 is the value at which the mean residual vanishes over all 41 records (−0.1 s) and over the 19
  before 755 (−1.3 s), midway between the least-squares and the robust values; uncertainty about ± 0.06. The form,
  the end year, `PublishedSeconds`, `ExtrapolationSigmaSeconds` and `CautiousSigmaSeconds` are untouched.
- **Agreement reached.** Our limits against SMH's after the term: mean residual −0.1 s, RMS 16.0 s per record
  (0.53 gave −4.2 and 18.8; no term +15.3 and 30.5); 11.4 s for the 14 printed sites; before 755: mean −1.3,
  RMS 19 s (0.53: −10.0 and 24). Worst: −393 Chaeroneia −52 s and −600 Qufu −32 s (midpoints, my places),
  454 Jiankang* −46 s on its critical lower limit, 975 Kyoto −35 s, 360 Jiankang +32 s.
- **Effect.** The term is now +33 s at 136 BCE (was 42), +90 s at 709 BCE (113), +97 s at 763 BCE (122), +164 s
  at 1223 BCE (207), +592 s at 3000 BCE (747). At 763 BCE the change moves an eclipse track 0.1° and the Moon 14″.
  Nominal ΔT against the windows: 136 BCE Babylon 12,001 in 11,256–12,179; 181 BCE Chang'an 12,556 in
  11,828–12,751; 709 BCE at SMH's Qufu 20,259 against 20,266–21,200 (7 s short; SMH's own spline is 9 s above
  their lower limit there).
- **Round 5's other evidence** (times of greatest eclipse against the Five Millennium Canon plus 0.0346 u², which
  gave 197 s at 1223 BCE) rested on an assumed tidal difference between the Canon's ephemeris and j = 2; the direct
  comparison replaces it. Before 709 BCE the term is still an extrapolation.
- **Other record kinds, looked at with the new record tool (not used in the fit).** Solar eclipses that rose or set
  eclipsed (S12, Babylon): −321 ours 13,401–18,010 against SMH 13,400 [18,000]; −280 12,379–17,263 against 12,350
  [17,250]; −240 boundary 12,754 against 12,800. Offsets +1, +29, −46 s where the term expects about +50: the
  horizon conventions differ (SMH put the observer on the walls of Babylon and ask for the whole disc). Lunar
  eclipses rising or setting (S13): −694 ours 19,920 against 19,950; −701 18,344 against 18,450; −79 11,726
  against 11,850; −189 13,230 against 13,050: 30–180 s apart, as expected from the same conventions and the rule
  for the size of the Earth's shadow. Timed: 136 BCE Babylon, first contact 24 UŠ after sunrise gives 12,562–12,675
  for ± 1 min (SMH's single value 12,600), last contact at 59 UŠ 12,191–12,284 (12,300).
- **Tests:** no test names the coefficient; TESTS-DEFERRED.md has the new expected values.
- Owner question 10 stands, with 0.42 in place of 0.53.

## 2026-12-10 Eclipse tool: the typed place in the sky view, ΔT from what a record says, path sketch (Fable round 6)
- **"Sky ›" from a typed place.** `LocationService.VisitAsGuest(place)` shows another place for the session
  without saving it (the saved site and its horizon profile are untouched; a restart is at the observer's site
  again); `ReturnHome()` goes back; choosing a site in Settings ends the visit. The card calls it when the search
  was made for "Other place". The sky view's place label turns into an amber button, "Viewing from 32.55° N,
  44.42° E · ↩ <own site>": one tap returns. Rejected: changing the saved site (the user's site would be lost on a
  forgotten visit); a second observer inside `AstronomyService` for the sky only (Tools, Events and the sky would
  then disagree about "here"; while visiting, every page is at the visited place and says so in its heading).
  A typed place has no time zone: modern dates there show the device's zone, ancient ones local mean time as
  everywhere. A measured horizon is per place, so the visited place has a flat one. Guided tours use the same
  `Visit` underneath and restore their own snapshot; a tour started during a visit returns to the visit.
- **ΔT from a record** (`HistoricalEclipses.Constrain`, `EclipseRecord`, `DeltaTRange`, `Intersect`; file
  `HistoricalEclipses.Records.cs`). Statements: total; annular; total or annular; seen but not complete; magnitude
  at least / at most m (largest phase with the Sun up); Sun or Moon rose / set eclipsed; a timed contact (first
  contact, start or end of totality, maximum, last contact; for the Moon U1, U2, maximum, U3, U4) counted after
  sunrise, before sunset, after sunset, before sunrise or as sundial time, ± an allowance. Each gives the ranges of
  ΔT, within the eclipse's search range, for which it holds at a place (the card's or another one typed with the
  statement); several statements are intersected. Total/annular/not complete use the path edges already found by
  `CentralWindows` (exact for narrow paths); the others sweep ΔT in 30 s steps as a rotation of the site and bisect
  each end to 0.5 s. Sunrise, sunset, moonrise and moonset are Astronomy Engine's `SearchRiseSet` at the turned
  site (upper limb, 34′ refraction, flat horizon), the nearest one to the contact, so "20 minutes before sunrise"
  can also be entered as a negative time after sunrise. A timed contact gets at least ± 1 min. Units on the card:
  hours, minutes, UŠ (4 min). Not offered: seasonal hours, the Chinese marks and double hours, altitudes of the
  Sun or of a star at a contact, lunar magnitude at rising/setting (S14) — each needs its own reduction.
- **Checks (console harness outside the repo, scratchpad `work/check`):** 1133 Reichersberg and Augsburg both
  total: 535–1,157 s (SMH: 520–1,160 for the pair); 136 BCE Babylon total and first contact 1.6 h ± 0.25 h after
  sunrise: 11,784–12,179 s; the S12/S13/timed comparisons in the refit entry above.
- **Path sketch** (`HistoricalEclipses.CentralPath`, `PathPoint`). Every half minute the shadow axis is intersected
  with the ellipsoid (the engine's radius and flattening); from that point the limit is found on each side, at
  right angles to the direction of travel, as the distance at which a place is no longer inside the umbra or
  antumbra at any moment (bisected to 0.2 km): the true envelope, not the outline at one instant. Checked: the
  limits' longitudes at the site's latitude reproduce the central window to the second (136 BCE Babylon
  11,256–12,179; 1133 Reichersberg 535–1,736) and the axis point at greatest eclipse equals the engine's
  (46.845° N 58.923° E for 136 BCE). The card draws an SVG: latitude/longitude grid true to scale at the place's
  latitude, the band for nominal ΔT, dashed outlines for ΔT − σ (west) and + σ (east), each simply the nominal
  path moved by 0.0041781° per second (exact, see the round-4 entry). No coastlines, no tiles, no downloads. Parts
  of a path where the axis misses the Earth (non-central ends) are not drawn.
- **Speed** (this PC, Release, one thread): a record statement 4–125 ms within ± 2 h (magnitude 35 ms, timed
  against sunrise 110–120 ms, total 14 ms), 40–125 ms within ± 6 h at 3000 BCE; a path 22 ms. All run in
  `Task.Run` with the ΔT model scoped; the statement sweep reports progress and can be cancelled (the card shows
  "Working… n %" and Cancel), the path is recomputed when another eclipse is opened. Phone not measured (expect
  about ten times the PC).

## 2026-12-10 Source check of from-memory values
Five things had been written down without the source open. Each was looked up today (2026-12-10); downloads kept
outside the repo. Verdicts: confirmed / corrected / unverifiable.

1. **Huber's ΔT extrapolation error (`DeltaT.ExtrapolationSigmaSeconds`, used by `CautiousSigmaSeconds`): corrected.**
   - *Claim:* σ = 365.25·N·√(N·Q/3·(1 + N/N₀)) ms, Q = 0.058 ms²/yr, N₀ = 1750 yr, N counted from 720 BCE and 2019;
     cited to Huber, J. Geodesy 80 (2006) 283–303.
   - *Source:* NASA, "Uncertainty in Delta T (ΔT)", adapted from Espenak & Meeus, Five Millennium Canon of Solar
     Eclipses (NASA/TP-2006-214141): https://eclipse.gsfc.nasa.gov/SEhelp/uncertainty2004.html. It prints Huber's
     estimate as σ = 365.25 · N · SQRT[(N·Q/3)·(1 + N/M)] / 1000 seconds with Q = 0.058 ms²/yr and **M = 2500 years**
     ("−500 to +2000", the span of the measured ΔT), N = years from the calibration year: −500 for the past, 2005
     for the future. Its Table 3: 622 s at −1000, 1,900 at −1500, 3,732 at −2000, 8,978 at −3000, 16,291 at −4000;
     612 s at +2500, 1,885 at +3000. Its reference is Huber's chapter of the same title in "Astronomical Amusements"
     (Bonoli, De Meis & Panaino eds, 2000), not the 2006 journal paper.
   - *Verdict:* the form and Q were right; **N₀ = 1750 was wrong (2500)**, and the published calibration year for
     the past is −500, not −720. The J. Geodesy paper itself stays unread (paywall); only its abstract's "1 h" for
     1,500 years is known, and the corrected formula gives 3,732 s = 1.04 h (the old one 1.12 h).
   - *Change:* M = 2500 and calibration year −500 for the past (`DeltaT.ExtrapolationPastCalibrationYear`), so past
     dates reproduce NASA's Table 3 to the second (checked by script). The future is counted from 2019, the end of
     the observations in the SMH model, where the Canon had the end of its own data (2005); so +2500 gives 585 s
     where the Canon's table has 612. From −720 to −500 the formula is no longer zero, but it stays below the
     model's own σ (173 against 180 s at −720), so nothing shown changes there. New values: 12 min at 1000 BCE
     (SMH's), 32 min at 1500 BCE, 62 min at 2000 BCE, 2.5 h at 3000 BCE, 7.1 h at 5000 BCE, a day at about
     9160 BCE; 31 min at 3000 CE. The 15-minute caution now starts at 1132 BCE (was about 1300 BCE) and 2650 CE
     (was about 2600). The detail text names "Huber's extrapolation error (as in Espenak & Meeus 2006)".
   - *Other statements of the uncertainty, for the record:* Morrison & Stephenson 2004 (J. Hist. Astron. 35, 327;
     scan at https://articles.adsabs.harvard.edu/pdf/2004JHA....35..327M, p. 333): σ = 0.8 t² s, t in centuries
     from 1820, for −1000 to +1200; about 20 s from +1300 to +1600. That is what `EspenakMeeusSigma` uses:
     confirmed. SMH 2016 (https://pmc.ncbi.nlm.nih.gov/articles/PMC5247521/) gives no formula; its errors are the
     table column the app already carries, and it calls extrapolation outside −2000…2500 "somewhat conjectural".
2. **Stephenson's ΔT limits for 136 BCE (Babylon) and 709 BCE (China): corrected (replaced by SMH 2016's).**
   - *Claim:* "Stephenson 1997: 11,210–12,140 s" and "20,230–21,170 s".
   - *Source:* Stephenson, Morrison & Hohenkerk 2016, Proc. R. Soc. A 472, 20160404, electronic supplementary
     material (rspa20160404supp1.pdf, fetched from Europe PMC:
     https://www.ebi.ac.uk/europepmc/webservices/rest/PMC5247521/supplementaryFiles), section S3 and table S10.
     Totality at Babylon in −135: 11,220 < ΔT < 12,140 s. Totality at "Qifu" (35.53°N 117.02°E) in −708:
     20,160 < ΔT < 21,100 s. Also there: −180, Chang'an (34.35°N 108.88°E), 11,780 < ΔT < 12,700 s.
   - *Verdict:* the 1997 book was not available, so its figures stay **unverifiable** and are no longer quoted. The
     remembered 136 BCE upper limit agrees with SMH 2016; the lower is 10 s off; the 709 BCE pair is 70 s off.
   - *Change:* the validation table in the "Historical eclipse tool" entry now quotes SMH 2016 (three rows). Our
     limits are above theirs by 38 and 41 s (136 BCE), 48 and 51 s (181 BCE), 122 and 117 s (709 BCE). SMH reduce
     pre-telescopic records with an analytical lunar ephemeris ("j = 2", tidal acceleration −26.00″/cy²), not
     DE441, and their Qufu is 0.07° south of ours on a narrow path; the difference has not been taken apart.
     No code change (the numbers are in DECISIONS.md only).
3. **α Centauri centre of mass (stars.csv HIP 71683, 71681): confirmed.**
   - *Source:* Kervella, Mignard, Mérand & Thévenin 2016, A&A 594, A107, https://arxiv.org/abs/1610.06079 (PDF read),
     Table 1 and Sect. 3.1–3.2: π = 747.17 ± 0.61 mas; barycentric proper motion μα = −3619.9 ± 3.9,
     μδ = +693.8 ± 3.9 mas/yr; barycentric radial velocity −22.3930 ± 0.0043 km/s.
   - *Change:* none. The file carries −22.39 (two decimals, as the column does for every star).
4. **Pulkovo radial velocities (CDS III/252), terms of use: read; no bar on redistribution found.**
   - *Source:* cds.unistra.fr and cdsarc.cds.unistra.fr still answered "Page unavailable" (404) today. Read
     instead: the Internet Archive's copy of CDS's "Rules of usage of VizieR data"
     (https://web.archive.org/web/20260709093836/https://cds.unistra.fr/vizier-org/licences_vizier.html) and the
     catalogue's ReadMe on the CfA mirror (https://vizier.cfa.harvard.edu/ftp/cats/III/252/ReadMe).
   - *What they say:* VizieR data "are free of usage in a scientific context", with the original authors and
     publication cited and an acknowledgement of VizieR appreciated; commercial use depends on where a catalogue
     comes from; for a catalogue from a producer other than AAS or A&A, look for a copyright note in its ReadMe,
     else see the journal's policy; VizieR's own information system and metadata are reserved to CDS. The III/252
     ReadMe has no licence, copyright or acknowledgement section (searched for "licen", "copyright").
   - *Verdict:* nothing forbids redistributing the values; nothing grants it in so many words either (the page
     speaks of "usage", not redistribution). The app's use is non-commercial, cites Gontcharov 2006 and VizieR,
     and takes the numbers, not CDS's metadata. Owner question 9 stays open in that narrower form; default
     unchanged (ship with credit). No data touched.
5. **Hipparcos and Tycho-2 licence, CC BY-NC 3.0 IGO: confirmed.**
   - *Source:* ESA, https://www.cosmos.esa.int/web/hipparcos/catalogues, under "License and credit": the Hipparcos
     and Tycho Catalogues "are distributed under the CC BY-NC 3.0 IGO licence", credit line "Credit: ESA" (the
     page links https://creativecommons.org/licenses/by-nc/3.0/igo/deed.en). ESA's Tycho-2 page
     (https://www.cosmos.esa.int/web/hipparcos/tycho-2) states no terms. The catalogues' own ReadMe files both end
     "License: CC-BY-NC-3.0 IGO": https://vizier.cfa.harvard.edu/ftp/cats/I/259/ReadMe (Tycho-2) and
     https://vizier.cfa.harvard.edu/ftp/cats/I/239/ReadMe (Hipparcos and Tycho, 1997).
   - *Change:* none; the earlier entry already said this, with the same URLs.

## 2026-12-10 ΔT and the lunar ephemeris: a measured term before 755 CE, both models (Fable round 5)
- **The question.** A ΔT taken from ancient eclipses is the clock offset that puts the *authors'* Moon where the
  record needs it. Use it with another Moon and the eclipse lands elsewhere. The Canon (Espenak & Meeus) therefore
  adds c = −0.000012932 (y − 1955)² s to Morrison & Stephenson's values, from the two theories' nominal tidal
  accelerations (−26 against −25.858″/cy²), and the engine's `DeltaT_EspenakMeeus` leaves that out.
- **What the two models rest on (read today, SMH 2016 §3a, Europe PMC copy PMC5247521).** Before 1600 *both* use the
  same Moon: the analytical theory "j = 2" with −26.00″/cy² (Morrison & Stephenson 2004, which Espenak & Meeus
  fitted; SMH 2016: "used here and in previous work"). SMH use DE430 only for the occultations after 1600. And the
  nominal numbers are not comparable between theories: SMH's figure 1 has DE430 (−25.82) within about 10″ (20 s of
  ΔT) of j = 2 (−26) back to 700 BCE, where a real difference of 0.18″/cy² would be 65″. So a correction worked
  out from nominal accelerations (the Canon's c; or "DE441 is about −25.82, SMH is −25.82, so nothing") is not safe.
- **What was measured instead** (the app's Moon is DE441 to 1–2″ at these dates, checked against Horizons in round 4):
  1. The eclipse tool's central-path ΔT limits against SMH's own (their table S10; the source-check agent's
     comparison): ours are higher by 38–41 s (136 BCE Babylon), 48–51 s (181 BCE), 117–122 s (709 BCE), with the
     same widths. A pure shift: the DE441 Moon runs behind j = 2.
  2. Times of greatest eclipse against the Canon (ELP-2000/82, round 4): ours later by 31, 40, 65, 91, 96, 162 s at
     136, 181, 585, 709, 763, 1223 BCE. Adding 0.0346 u² (from −25.858 to a −25.82-like Moon, which is what SMH say
     j = 2 amounts to) gives 46, 56, 87, 116, 122, 197 s: the same curve as (1) within 7 s where both exist.
  So the offset the source check found is the lunar ephemeris, and it has the sign opposite to the Canon's c
  (applying c here would have made the 709 BCE limits 92 s worse).
- **Decision.** `DeltaT.Seconds(model, ut)` = the published value + `DeltaT.LunarEphemerisCorrection(year)` =
  0.53 s × ((755 − year)/100)² before 755 CE, 0 after, for **both** models (they share the pre-telescopic Moon).
  It follows the six epochs above to 10 s (42, 46, 95, 113, 122, 207 s). `PublishedSeconds` and
  `StephensonMorrisonHohenkerk(year)` still give the authors' numbers; astronomy.cs is untouched. After 755 nothing
  was measured and nothing is added (SMH: the difference there is "negligible", about 20 s, sign not given).
- **Effect:** +122 s at 763 BCE, +207 s at 1223 BCE, +747 s at 3000 BCE (ΔT's own uncertainty there: about 300 s,
  700 s, 2.3 h). At 763 BCE that moves an eclipse track 0.5° in longitude and the Moon 1.1′ at a given local time.
  In the round-4 table the nominal ΔT now sits inside the windows of 136 BCE (12,010 in 11,258–12,181) and 181 BCE
  (12,565 in 11,828–12,751) as before, and reaches the lower limit of 709 BCE Qufu (20,282 against 20,282–21,217;
  it was 113 s short, "partial 0.993"). The round-4 numbers in this file were made without the term.
- **What is weak.** The shape. Six epochs, two parameters; the curve is steeper than a parabola from 1955 (a plain
  −0.91 Δṅ u² fits them only to 25–30 s, with Δṅ about −0.16″/cy²), and why DE441 runs behind DE430-like Moons by
  this much is not explained (DE441 leaves out the Moon's core–mantle damping; Park et al. 2021 give no tidal
  acceleration). Before 1223 BCE it is an extrapolation: a cubic through the same points gives about the same
  750 s at 3000 BCE, a parabola from 1955 half of it; all far inside ΔT's uncertainty there. Not checked between
  755 and 1600. The S10 offsets themselves are the source-check agent's, not recomputed here.
  **Next:** run every solar record of S10/S11 through the eclipse tool and refit (after Friday).
  **Done in round 6:** 41 records, coefficient 0.53 → 0.42; see the entry "ΔT lunar-ephemeris term refitted on 41 records" above. The numbers of this entry are the round-5 ones.
- **Tests:** `DeltaTTests.SMH_matches_the_published_table` compares `Seconds` with published + correction (one line
  edited, compiled, not run). Tests pinned to places at ancient UT dates will move by ΔT's change (Moon 1′ at
  763 BCE, 7′ at 3000 BCE): listed in TESTS-DEFERRED.md.
- Owner question 10 (default applied: on): keep this measured term, or show the authors' ΔT unchanged and accept
  eclipse limits 40–120 s off Stephenson's.

## 2026-12-10 Binary stars: centre-of-mass and 25-year proper motions (Fable round 5)
- **What:** 135 rows of `stars.csv` have a new proper motion (three also a parallax or radial velocity), written by
  `scripts/data/apply_binary_motions.py` (run last; idempotent; it asserts that no other cell changes). The list with
  old and new values, source and effect is `scripts/data/binary_motions.csv`. α Cen untouched.
- **Explicit systems** (shift of the J2000-frame place):

  | Star | V | Hipparcos pm (mas/yr) | New | 3000 BCE | 10,000 BCE | Source |
  |---|---|---|---|---|---|---|
  | Sirius | −1.44 | −546.01, −1223.07 | −544.25, −1202.31; RV −5.5 → −7.7 | 2.2′ | 6.5′ | Hipparcos place 1991.25 → Gaia DR3 place of Sirius B 2016.0 less B's orbital offset (orbit, a_A/a, system velocity: Bond et al. 2017, ApJ 840, 70) |
  | Procyon | 0.40 | −714.59, −1036.80 | −710.29, −1022.90 | 1.2′ | 2.9′ | FK5 (Fricke et al. 1988, I/149A): −4.755 s/cy, −102.29″/cy |
  | η Cas | 3.46 | 1086.59, −559.43 | 1103.09, −521.04 | 3.5′ | 8.5′ | Gaia DR3 A, B; masses 0.972 (Boyajian et al. 2012), 0.57 |
  | 70 Oph | 4.03 | 124.16, −962.82 | 263.64, −1089.80 | 15.6′ | 36.9′ | Gaia DR3 A, B; masses 0.89, 0.73 (Eggenberger et al. 2008) |
  | 36 Oph A | 4.33 | −465.31, −1140.97 | −482.23, −1145.16 | 1.5′ | 3.5′ | Gaia DR3 A, B; equal stars |
  | ξ Boo | 4.54 | 154.98, −66.43 | 129.97, −100.43 | 3.5′ | 8.5′ | Gaia DR3 A, B; masses 0.90, 0.66 |
  | 61 Cyg A | 5.20 | 4168.31, 3269.20 | 4134.48, 3203.90; plx 286.00; RV −65.2 | 5.1′ | 9.5′ | Gaia DR3 A, B; masses 0.690, 0.605 (Kervella et al. 2008) |
  | 61 Cyg B | 6.05 | 4106.90, 3144.68 | same as A | 4.5′ | 8.3′ | the pair now keeps its J2000 offset (31″) at every date; it was 9′ apart at 3000 BCE |

  A pair's centre of mass from Gaia is exact whatever the orbit: pm_A + f (pm_B − pm_A), f = M_B/(M_A + M_B); taken
  from 2016.0 to 2000.0 with the perspective term (2.5 mas/yr for 61 Cyg, nothing for the rest). Checks against the
  classical values: 70 Oph 1.121″/yr towards 166.4° (1.12″, 167°), η Cas 1.220″ towards 115.3° (1.22″, 115°), 61 Cyg
  5.231″ towards 52.2° (5.22″, 52°). Mass-ratio uncertainty: ± 3–4 mas/yr (20″ at 3000 BCE).
  The masses (70 Oph, 61 Cyg, η Cas A, ξ Boo) and the classical proper motions are the published values as
  remembered; those papers were **not re-read today**. Read today: the Gaia DR3 rows, the FK5 rows, Bond et al.
  2015 and 2017 (arXiv:1510.00485, 1703.10625).
- **Sirius, what Hipparcos did.** Sirius A's orbital motion in 1991 was 300, 365 mas/yr (Bond's orbit), yet
  Hipparcos's proper motion is within 21 mas/yr of the centre of mass: its entry evidently has the orbit taken out,
  and its place is the centre of mass, not the star. Evidence: joining the Hipparcos place to the 2016 centre of
  mass gives −1202.3 in declination if the place is the centre of mass, −1249.8 if it is star A; Gaia's proper
  motion of B less B's orbital velocity gives −539.5, −1202.1; FK5 gives −552.7, −1205.3. Declination is settled
  (21 mas/yr from Hipparcos); right ascension is not known better than ± 5 mas/yr (0.4′ at 3000 BCE) and stays
  near Hipparcos. Bond et al. give no centre-of-mass proper motion (neither paper), so none could be quoted.
  Procyon is not in Gaia; FK5 is the only long-baseline value at hand (same sense and size of correction as for
  Sirius; uncertainty about 4 mas/yr, 0.3′ at 3000 BCE).
- **The rule for the rest:** V < 6.5, Hipparcos proper motion at least 12 mas/yr (1′ at 3000 BCE) from the
  Hipparcos–Gaia 25-year proper motion in Brandt's catalogue, error under 1 mas/yr: 127 stars get the 25-year
  value. Largest: Ankaa 4.2′ at 3000 BCE (10.2′ at 10,000 BCE), b Her 4.1′, 36 Dor 3.5′, Errai (γ Cep) 3.4′,
  ε Cep 2.9′, ι Cas 2.8′, χ¹ Ori 2.4′; all 127 move 1.0–4.2′. Not applied where Gaia's and Hipparcos's own proper
  motions agree with each other better than with the 25-year one (the two places are then not of the same point:
  a close pair blended by Hipparcos); Porrima left out by hand for the same reason. For periods under about 25
  years this is the centre of mass; for longer ones an average over eight times more of the orbit than Hipparcos
  had. The blend test is a heuristic: a resolved pair it misses would get a wrong 25-year value of this size.
- **Licence gate.** Gaia DR3 (VizieR I/355): ESA's Gaia data are free to use with the acknowledgement now in
  Settings (ESA's terms page was not re-read today). Hipparcos–Gaia Catalog of Accelerations (Brandt 2021, ApJS
  254, 42; VizieR J/ApJS/254/42) and FK5 (I/149A): CDS catalogues; no licence line seen (the CfA mirror's ftp tree
  does not carry their ReadMe files, CDS itself answered 404 again; the tables came through the mirror's VizieR
  query service), the same position as III/252 and V/50: measurements, credited. Only derived numbers for 135
  stars are in the repo, no catalogue file. Kervella et al. 2022 (J/A+A/657/A7) and FK6 (I/264; it has no Sirius
  or Procyon) were read for comparison and are not used. Owner question 9 covers these too.
- **Not done:** Castor (A–B 460 years, about 3′ at 3000 BCE: neither star is in Gaia DR3), γ Vir, ζ Her, ξ UMa
  (Tycho-2 motion, already long-baseline), stars fainter than 6.5 (about 250 more over the threshold; more blended
  pairs among them). Orbital motion itself is still ignored (a few arcseconds).

## 2026-12-10 Grid lines culled to the view (Fable round 5)
- A grid line is skipped whole when its circle is farther from the view's centre than the view's corner (one
  arcsine per line); otherwise only the points inside that cone, and their neighbours, are projected. The
  equatorial grids keep their points as horizon vectors (matrix and refraction already applied) until the sky's
  matrix or the refraction option changes: turning and zooming the view then costs a projection per visible point.
- Same picture: the grid segments that touch the screen are identical, coordinate for coordinate, to the old
  code's in 72 views (48,580 segments; fields 1° to 185°, three grids, rolled and unrolled).
- Cost of the grid per draw (Node, do-nothing canvas, 411 × 755, panning; before → after): RA/Dec at 110° 1.7 → 0.23 ms,
  at 60° 1.6 → 0.10, at 30° and under 1.6–1.9 → 0.01–0.06, at 185° 1.7 → 0.35; alt/az 0.5 → 0.22 (110°), 0.03 (≤ 30°).
  While the clock runs fast (a new matrix every draw) the RA/Dec grid still costs 1.4 ms (was 1.7): left.

## 2026-12-10 Sky view observing aids: field of view, moonlight, grid of date, idle redraw
- **Field of view.** One instrument at a time, chosen in Layers; the list lives in Settings and in `SkyOptions`
  (same JSON blob as every other sky option: a missing property keeps its initial value, so options saved by older
  versions load unchanged and get the two seeded examples; an older build reading new options ignores the extra
  properties). The outline is built on the sphere and projected point by point rather than drawn as a screen circle,
  so it is right off-centre, in the all-sky view and in camera mode. Telescope field = apparent field ÷
  magnification (the usual approximation; a field-stop entry would be exact, not added). A camera frame lies level
  with the horizon, with a per-instrument turn angle: a tripod is the common case, and an equatorially aligned
  frame would need the parallactic angle and a second option.
- **Moonlight: Krisciunas & Schaefer 1991, in the painter.** B = f(ρ) I* 10^(−0.4 k X(Moon)) (1 − 10^(−0.4 k X(Z))),
  the paper's own form with its X(Z) = (1 − 0.96 sin²Z)^−½ along the line of sight. Not `SchaeferVisibility.Sky`'s
  moon term, which adds Schaefer's daylight multiple-scattering term (440000 (1 − c)): that keeps the sky bright
  while the source sets, right for the Sun, wrong for a Moon on the horizon. The Moon's own dimming uses the frame's
  extinction table (true air mass), so moonlight fades out smoothly at moonset instead of stopping at X = 5.
  B separates into (altitude looked at) × (distance from the Moon), so a 33 × 65 table holds the answer for every
  direction; each star costs one square root and a bilinear lookup, only while the Moon is up.
  The loss of limiting magnitude uses the same Schaefer relation between limit and sky brightness that the Milky
  Way and Match my sky already use (limit 6.6 ↔ 21.8 mag/arcsec²), with the sky's own brightness from the NELM
  slider (or twilight's limit): under a light-polluted sky the Moon costs less, as it should. Full Moon 50° up,
  k 0.25, looking 45° up and 90° from it: 3.6 mag/arcsec² brighter and 2.3 mag lost; quarter Moon 1.3 and 0.7.
- **Atlas mode and the Moon.** The atlas thins a wide view (limit 4.8 at 110°) for clarity, not for physics. The
  Moon takes only what it would take from a dark sky's 6.6, so those "spare" magnitudes go first and a wide view at
  quarter Moon is unchanged; zoomed past 6.6 the chart is a telescope's view and loses the full amount. Deep-sky
  marks and planets are dimmed only in Match my sky (in the atlas they are a catalogue, as before).
- **Sky tint.** The owner asked for no grey wash from light pollution; moonlight is a blue tint capped at 45 %
  towards (34, 48, 82), about (12, 18, 35) for a full Moon away from it: visible, still a dark sky.
- **On by default**, like the Milky Way, because it is what the sky does; the toggle sits beside Daylight. With
  Daylight off the stars are "as at night at any hour", and the Moon then dims them at any hour too.
- **Grid of date = mean equator and equinox of date** (Vondrák 2011 matrix sent with each frame, 9 numbers).
  Nutation is left out on purpose: historical catalogues are mean places, and 17″ is under a pixel at any field
  where a grid is useful. The grid is rebuilt when the date moves 0.05 yr (2.5″). Both grids got labels because an
  unlabelled grid cannot say which equinox it is; the of-date one is violet and says "equinox of date (−1499.3)".
- **Idle redraw from the sky's speed, not a fixed step.** Was: every 500 ms above a 5° field, every 33 ms below.
  Now: when the sky has turned half a device pixel (15.04″/s × rate × scale, a third more for the edges), clamped
  to 33 ms–5 s. On the phone (411 px, dpr 3.5) that is the 5 s cap at a 110° field (the .NET frame every 5 s
  redraws anyway); 1.3 s at 20°; 0.3 s at 5°; 63 ms at 1°; 33 ms from 0.5° down. Between 1° and 5° it draws less
  than before with no step larger than half a device pixel; touches, animations, live sky and new frames still draw
  on the next display frame. Rates above 30× keep 33 ms.

## 2026-12-10 Historical eclipse tool: ΔT sweeps by turning the site, and what the numbers agree with
- **What:** Tools › Historical eclipses (`AstroTool.Core/Sky/HistoricalEclipses.cs`, `Components/Pages/HistoricalEclipsesCard.razor`).
  For a place and a span of years: every solar and lunar eclipse with local circumstances at ΔT − 2σ, − σ, nominal,
  + σ, + 2σ (σ = `DeltaT.CautiousSigmaSeconds`), and for central solar eclipses the ΔT range that puts the place inside
  the path of totality or annularity (searched over ± 5σ, at least ± 2 h, at most ± 6 h).
- **ΔT as a rotation of the site.** Sun, Moon and shadow are functions of TT; ΔT only sets the Earth's rotation angle
  at a given TT. ΔT + δ means an earlier UT, so the Earth has turned 360.9856°/day × δ less: the site stands
  0.0041781°/s × δ (15.041°/h) further **west** in space and the eclipse falls that much further **east** on the
  map; every event is δ earlier on the local clock. The tool computes "ΔT + δ here" as "nominal ΔT at a site moved
  west by that angle". In this engine that is exact, not an approximation: precession and nutation depend on TT, only
  the Earth rotation angle on UT. Left out is only what the engine does not model at all (polar motion, ΔT changing
  within the hours of one eclipse): far below a second.
- **Checked against a real ΔT change.** `DeltaT.ShiftOnThisThread(seconds)` (new, thread-static, in our `DeltaT.cs`,
  not in the vendored file) adds a constant to the ΔT the engine uses. With it, the engine's own
  `SearchLocalSolarEclipse` at the true site for δ = −2000, 0, +1500 s, ten place-and-eclipse cases from 1223 BCE to
  2017: same type every time (e.g. 763 BCE Nineveh partial, partial, total; 136 BCE Babylon partial, total, partial),
  first and last contact within 0.02 s (one case 0.6 s), Sun altitude at maximum equal to 0.01°, time of maximum
  within 0.7 s (the minimum is flat). The Moon's altitude at a lunar maximum under ± 2σ: equal to 0.0001°. So the
  sign and the rate are right.
- **A finding about the engine:** for ancient dates its second and third contacts are each 0.15–0.17 s too far out
  (|umbra radius| − distance = −100 to −125 m at its contact times, against ± 8 m at ours, evaluated without
  interpolation from the public API; for 2017 both are within 1 m). Harmless, not fixed (vendored file).
- **Own geometry class instead of calling the engine per ΔT.** The engine's local search skips eclipses not seen at
  the site (it runs on to the next visible one, years away) and cannot say "partial, but the Sun was down". So Sun and
  Moon are tabulated once per eclipse (TT, every 6 min for ± 4 h, cubic interpolation, under a metre) and the site is
  turned analytically; one shadow evaluation costs tens of nanoseconds, a full ΔT scan (every 20 s of ΔT, minima
  refined so a path a few km wide is not stepped over) a few milliseconds. Shadow cone as the engine: Moon's mean radius
  1737.4 km, Sun 695,700 km; no lunar limb profile, so a path edge is good to a few km (1–2 s of ΔT).
- **Conventions:** magnitude = fraction of the Sun's diameter covered (diameter ratio when central); obscuration = area;
  both at geometric maximum, with the largest phase actually above the horizon given separately when the Sun rises or
  sets eclipsed. "Up" = upper limb above a flat horizon with standard refraction (centre above −0.833° airless).
  Times: local apparent solar time (sundial) and local mean time, labelled as such; never zone time. Lunar: Earth's
  shadow with the engine's 88 km atmosphere.
- **Validation (harness outside the repo, numbers of 2026-12-10; ΔT model SMH 2016/2020):**

  | Eclipse, place | Nominal ΔT ± σ | At nominal ΔT | Central here for ΔT | Note |
  |---|---|---|---|---|
  | 15 Jun 763 BCE, Nineveh 36.36°N 43.15°E | 21,205 ± 294 s | partial, magnitude 0.983, sundial 10:51, Sun 70° | 21,868–23,686 s | total needs +2.3σ (1 %); 0.998 at +2σ |
  | same, Ashur 35.46°N 43.26°E | same | partial 0.954 | 22,823–24,398 s | +5.5σ |
  | 5 Mar 1223 BCE, Ugarit 35.60°N 35.78°E | 29,506 ± 1,119 s | partial 0.928, sundial 13:40, Sun 38° | 30,857–31,702 s | +1.2σ to +2.0σ (9 %); σ was 700 s before the source check |
  | 28 May 585 BCE, 40.0°N 34.5°E on the Halys (battle site unknown) | 18,213 ± 158 s | partial 0.949, sundial 18:27, Sun 8°, sets eclipsed | 19,520–21,396 s | +8σ |
  | same, Miletus 37.53°N 27.28°E | same | partial 0.981, Sun 12° | 16,090–17,711 s | −3.2σ; the path runs south-east across Anatolia at sunset |
  | 15 Apr 136 BCE, Babylon 32.54°N 44.42°E | 11,968 ± 103 s | total 2 min 48 s, sundial 08:26, Sun 35° | **11,258–12,181 s** | 98 %. SMH 2016 (suppl. S3, table S10): 11,220–12,140 s |
  | 17 Jul 709 BCE, Qufu 35.60°N 116.99°E | 20,169 ± 174 s | partial 0.993, Sun 41° | 20,282–21,217 s | +0.65σ (26 %). SMH 2016 (table S10, for 35.53°N 117.02°E): 20,160–21,100 s |
  | 4 Mar 181 BCE, Chang'an 34.35°N 108.88°E | 12,519 ± 108 s | total 2 min 46 s, Sun 34° | 11,828–12,751 s | 98 %. SMH 2016 (table S10): 11,780–12,700 s |
  | 2 Aug 1133, Salzburg 47.80°N 13.04°E | 1,108 ± 15 s | total 4 min 13 s | 262–1,440 s | |
  | 21 Aug 2017, Carbondale 37.727°N 89.217°W | 68.8 ± 0.05 s | total 2 min 42 s, magnitude 1.0315 | −217–480 s | NASA: 2 min 40 s and 1.0306 at greatest eclipse |

  The limits of Stephenson, Morrison & Hohenkerk 2016 (read in their supplement, see "Source check of from-memory
  values") are below ours at both ends: by 38–41 s for 136 BCE, 48–51 s for 181 BCE, 117–122 s for 709 BCE. They
  use an analytical lunar ephemeris with −26.00″/cy², and a Qufu 0.07° south of ours; not taken apart further.
  The 1223 BCE row's σ and probability were recomputed for the corrected Huber formula (arithmetic on the table's
  own limits, the tool was not rerun).
  None of the three famous "candidates" (763, 1223, 585 BCE) is total at the usual site with the nominal ΔT; each
  is a deep partial eclipse (0.93–0.98), and the table says how far ΔT would have to move.
- **Against NASA's Five Millennium Canon (Espenak & Meeus; catalogue pages fetched 2026-12-10):**

  | Eclipse | TD of greatest: Canon / ours | γ: Canon / ours | Central point: Canon / ours (with Espenak–Meeus ΔT) |
  |---|---|---|---|
  | −1222 Mar 05 | 18:48:58 / 18:51:40 (+162 s) | 0.6280 / 0.6280 | 27N 14E / 27.21N 13.41E |
  | −762 Jun 15 | 14:07:32 / 14:09:08 (+96 s) | 0.2715 / 0.2715 | 39N 54E / 38.86N 54.33E |
  | −708 Jul 17 | 12:28:51 / 12:30:22 (+91 s) | 0.4756 / 0.4755 | 50N 87E / 50.45N 86.94E |
  | −584 May 28 | 19:28:50 / 19:29:55 (+65 s) | 0.3201 / 0.3198 | 38N 45W / 38.14N 44.93W |
  | −180 Mar 04 | 09:53:23 / 09:54:03 (+40 s) | 0.4546 / 0.4545 | 18N 79E / 18.32N 79.43E |
  | −135 Apr 15 | 09:27:08 / 09:27:39 (+31 s) | 0.7119 / 0.7119 | 47N 59E / 46.85N 59.03E |
  | 2017 Aug 21 | 18:26:40 / 18:26:38 (−2 s) | 0.4367 / 0.4367 | 37N 88W / 36.97N 87.65W |
  | −720 Mar 20 (lunar) | 00:20:20 / 00:21:55 (+95 s) | umbral magnitude 1.5227 / 1.5295 | durations 356.8, 225.6, 96.7 / 357.7, 226.4, 97.5 min |
  | 2025 Mar 14 (lunar) | 06:59:56 / 06:59:54 (−2 s) | umbral 1.1784 / 1.1837 | 362.6, 218.3, 65.4 / 363.3, 219.0, 66.5 min |

  Geometry (γ, magnitudes, where the axis lands) agrees to the Canon's printed precision. The time of greatest eclipse
  runs later than the Canon's by an amount that grows into the past: 31 s at 136 BCE, 96 s at 763 BCE, 162 s at
  1223 BCE. That is the lunar ephemeris, not this tool: the Canon uses ELP2000-82 with a tidal acceleration of
  −25.858″/cy², we follow DE441. Checked directly: the engine's geometric Moon and Sun against JPL Horizons (DE441)
  at JD(TT) 1442903.0 (763 BCE), 1274863.25 (1223 BCE), 1671884.0 (136 BCE): elongation within 1.2″, 0.9″, 0.3″ (about
  2 s of time); Moon's latitude within 2.4″; its distance 130–310 km off (the long-term fit corrects longitude and
  latitude only; worth a few km at a path edge). So a ΔT limit from this tool is on the DE441 Moon and sits 30–160 s
  above one worked on the Canon's ephemeris for the same record; the tool's own uncertainty is estimated (not
  measured) at 10–20 s of ΔT, from the Moon's distance and latitude errors and the missing limb profile.
- **Also found:** the engine's `DeltaT_EspenakMeeus` (our "Espenak–Meeus 2006" model) leaves out the Canon's own
  correction c = −0.000012932 (y − 1955)² s for its lunar ephemeris. The Canon's catalogue prints 21,211 s for
  763 BCE and 11,969 s for 136 BCE; the model here gives 21,307 and 12,026. Not changed (vendored file, and whether
  the correction belongs depends on the ephemeris, which here is DE441); the card shows the model's value as it is.
- **Lunar eclipses** come out 0.005–0.007 larger in magnitude and about a minute longer in each phase than the Canon
  (different rule for the size of the Earth's shadow). Said on the card.
- **Speed** (this PC, Release, one thread): a century of solar eclipses (237) 1.0–1.6 s, of lunar (239) 0.4 s; 500 years
  of both 9 s; 3100–3000 BCE at 58°N, where ± 2σ was ± 4.6 h (± 5.0 h since the source check; not timed again), 3.7 s. Runs in `Task.Run` with progress and Cancel; one
  search is capped at 500 years; the list shows 200 rows at a time. Not measured on the phone.
- **Not done:** no path map; no horizon profile (flat horizon only); no ΔT limits from partial-eclipse records
  ("the Sun was not wholly covered") or from timed contacts, which is the other half of Stephenson's method; hybrid
  eclipses are typed by what the site sees; "Sky ›" shows the app's site, not a place typed into the card.

## 2026-12-10 Missing bright stars restored (stars.csv), and the deep-sky marking limit
- **Cause.** `stars.csv` was the join of Hipparcos magnitudes (I/239) with new-reduction astrometry (I/311), and both
  build scripts skipped any star without an I/311 row. Three kinds of bright star cannot come out of that join:
  1. *Hipparcos entries with no astrometric solution.* 263 entries of I/239 have a magnitude but no position
     (components of double and multiple systems the reduction could not solve); I/311 omits exactly those 263.
     17 of them are listed brighter than V 8: ξ UMa (3.79), ξ Sco (4.16), HR 2366 (6.18) ...
  2. *Stars Hipparcos never observed*: γ¹ Vel, η Car, the V 4.9 star 90″ from Acrux, 24 Tau, θ² Ori B and others,
     mostly companions within a few arcminutes of a brighter star, plus five isolated K giants of V 6.0 to 6.6
     that the Hipparcos Input Catalogue missed (HD 169326, 126111, 124163, 146630, 189754; checked in SAO/ASCC-2.5).
  3. *Wide companions under one Hipparcos number* whose row is one star only: Mizar B (14″ from A, both HIP 65378),
     p Eri B, one star of φ² Cnc. Tycho-2 lists them, tagged with the same HIP number, so the faint-star build
     dropped them as "already in stars.csv".
- **Fix at the source:** `scripts/data/star_fallbacks.py`, used by `build_sky_data.py` (V < 6.6), `extend_stars.py`
  (to V 8) and `build_tycho.py`. Its docstring has the rules in full. In short: position (J2000) and proper motion
  from Tycho-2 (I/259), no parallax (the app then treats the star as far away: no distance row, straight-line
  motion without perspective); V, B−V, spectral type and HD from I/239 for Hipparcos entries, from the Bright Star
  Catalogue (Hoffleit & Warren 1991, V/50; within 6″ and 1 mag) for the others, else V = VT − 0.090 (BT − VT) as
  the faint file does. Names and Bayer letters: the existing source (d3-celestial, by HIP number) for Hipparcos
  entries; the Bright Star Catalogue's designation for the rest, unless another star already carries it (so ν Sco's
  companion is "HD 145501", not a second ν Sco). Both scripts now read the whole Hipparcos tables and filter by
  magnitude themselves; rerun on fresh downloads they reproduce every one of the 41,057 old rows exactly and add 38.
- **Unsolved entries: which V.** The I/239 magnitude of an unsolved entry is trusted when Tycho-2 agrees within
  0.3 mag (ξ UMa 3.79 against 3.73 summed; ξ Sco 4.16 against 4.32). Otherwise Tycho-2's is used: several such entries
  are the faint star of a 10 to 20″ pair and carry the blended light of both (HIP 115125 = 94 Aqr B is listed at
  5.19, which is A; Tycho-2 gives 6.89). Unsolved entries with no Tycho-2 star at their position are left out:
  six of V 7.2 to 7.8 (HIP 2189, 24539, 31500, 35195, 50572, 51426), each 12 to 18″ from a sibling entry of the same
  listed brightness, i.e. a duplicate of light the list already has. Four more resolve to V 8 or fainter and stay in
  the faint file (HIP 31999, 32000, 34716, 59273).
- **Ids (the decision the Tycho-2 entry left open).** The first column of `stars.csv` stays an integer. A star with
  no Hipparcos entry of its own gets 1,000,000,000 + the packed Tycho-2 name ((TYC1·16384 + TYC2)·4 + TYC3 − 1; fits
  an int32, Hipparcos numbers end near 120,000). The app id stays `hip:<number>`, so the sky view, selection, search
  and saved ids need no change. `CatalogStar.HasHip/TychoName/CatalogueIds` unpack it: the sheet shows
  "TYC 8140-6534-1 · HD 68243" and a "Source" row; the name falls back to the HD number, then the TYC name; search
  finds these stars by "HD …" and by "TYC …" (a TYC name in the main list wins over the faint file). Rejected:
  HR numbers as ids (five of the stars have none), a new text id column (every reader changes), negative numbers.
- **Stars added or changed** (38 rows added, none changed, none removed; V as listed):
  - Unsolved Hipparcos entries (7): ξ UMa HIP 55203 3.79; ξ Sco HIP 78727 4.16; HIP 80579 (ε Nor B) 6.13 (Tycho-2;
    I/239 says 6.69); HIP 31067 = HR 2366 6.18; HIP 115125 (94 Aqr B) 6.89 (Tycho-2); HIP 52800 7.55 (Tycho-2;
    I/239 says 6.94); HIP 69192 7.72.
  - Wide companions under another star's HIP number (3): Mizar B (HD 116657) 3.95; p Eri B (HD 10361) 5.76;
    φ² Cnc second star (HR 3310) 6.32.
  - Not in Hipparcos, in the Bright Star Catalogue (18): γ¹ Vel 4.27; HR 4729 beside Acrux (HD 108250) 4.86;
    HR 2322 5.98; HR 5343 5.98; HR 2950 6.02; HR 1982 (γ Lep B, HD 38392) 6.15; HR 5034 6.18; η Car 6.21 (the
    catalogue's value; the star is near 4.5 today and varies); HR 6026 (ν Sco CD) 6.30; HR 4619 6.37; HR 1704 6.37;
    HR 6660 6.38; HR 4764 (γ Cru's neighbour) 6.42; HR 6263 6.45; HR 2341 6.51; HR 1932 (σ Ori E) 6.65; HR 6848
    6.84; HR 1851 (δ Ori C) 6.85.
  - Not in Hipparcos or the Bright Star Catalogue, Tycho-2 photometry (10): TYC 8745-250-1 5.97; TYC 8605-492-1
    (x Vel B) 6.06; TYC 4774-934-1 (θ² Ori B) 6.20; TYC 1800-2201-1 (24 Tau) 6.27; TYC 8277-3279-1 6.39;
    TYC 1625-1943-1 6.51; TYC 7812-2670-1 6.52; TYC 7876-2254-1 6.55; TYC 8594-3178-1 6.59; TYC 8324-1544-1 6.59.
    These show under their TYC name (no HD number in the sources used).
  - Name: ξ Sco came out of the name source as "Grafias", which ζ² Sco already carries; `NAME_FIXES` blanks it for
    ξ Sco (the IAU list has no name for it). The Ursa Major figure's vertex at ξ UMa is now tied to the star.
- **Nothing drawn twice.** `build_tycho.py` leaves out (a) stars `stars.csv` has under their TYC name (31), (b) any
  star within 3″ of a `stars.csv` star that is brighter or within 0.3 mag: a component whose light the list's V
  already holds (21: the Tycho-2 components of the restored entries and 12 old cases the build used to print as
  "near a stars.csv star"), and keeps (c) 14 wide companions that share a listed star's HIP number but are stars of
  their own (V 6.8 to 9.4), which the old build dropped. `tycho2.bin`: 314,300 stars, 3,296,332 bytes (was 314,330
  and 3,296,628); nothing brighter than V 6.6 is left in it. `stars.csv`: 41,095 stars, 3,039,062 bytes (+3,186).
  Rows of equal V between 6.60 and 7.99 come out in a different order than before (the order of the download).
- **Against the Bright Star Catalogue** (9,096 stars with a magnitude; the 8,751 of V < 6.6 checked by position):
  every one now has a `stars.csv` star at its place except eight: seven long-period variables and a recurrent nova
  that the catalogue lists at maximum while Hipparcos has them at V 8.7 to 10.6: R Aur (HR 1707), U Ori (2063),
  R Leo (3882), T UMa (4800), R Ser (5894), T CrB (5958, listed at 2.0), R Aqr (8992), R Cas (9066). They are in
  the faint file where Tycho-2 measured them. Not added: a fixed V near 10 would not be the star people look for;
  a variable-star layer is the right home. Also seen: 24 stars the list has at Hipparcos's own V where the
  catalogue gives a maximum or a pair's summed light (Mira 6.47 against 3.04, χ Cyg 7.91 against 4.23, R Hor,
  κ Hyi's misprint); 117 catalogue entries that share a row with a close companion (one row, summed light, pairs
  under about 10″: γ Ari, Castor, γ Vir ...). Four more sit 11 to 15″ from their row: three fast stars whose J2000
  place in the catalogue is rough (61 Cyg A), and one star of the 10″ pair k Pup, which is one row.
- **Licences.** I/239 ReadMe: "License: CC-BY-NC-3.0 IGO" (read again today at the CfA mirror); Settings > Data and
  accuracy now says so for the Hipparcos line as it does for Tycho-2, with the changes made. I/311 and V/50 state no
  licence in their ReadMe: cited. Downloads: CfA VizieR mirror (CDS answered 404), generic User-Agent, kept outside
  the repo.
- **Deep-sky marks in Atlas mode.** `drawDeepSky` in `sky.js` hid objects fainter than the star limit + 4, so at
  limit 10 it marked everything the list has (to 12.5, named ones to 14). Now the cut is the star limit + 4 but
  never beyond 12. Why a fixed 12 and not limit + 2: the chart's limit is at most the Settings value (default 6.5)
  whatever the zoom, so limit + 2 would have stopped a zoomed default view at 8.5 where it now shows NGC/IC objects
  to 10.5: a loss nobody asked for. With the cap, nothing changes for limits up to 8 (default view, every Messier
  object, wide fields); only limits above 8 are cut: 12 instead of 12.5 to 14. Why 12: an object's listed magnitude
  is its whole light spread over its area, so 2 mag past a V 10 star limit is already beyond the instrument that
  shows those stars; and the list is complete to 12.5 only, so the marks past 12 were a patchy sample of named
  galaxies. Match my sky has its own rule (object magnitude + 1 against the eye's limit) and is unchanged.

## 2026-12-10 Date-range warning and the ΔT uncertainty shown to the user
- **What:** `AstroTool.Core/Sky/DateReliability.cs` rates a date Ok / Caution / Outside. Outside = before 9501 BCE or
  after 3000 CE (astronomical years −9500…3000, the span of `LongTermFit`), where the README's measurements apply
  (Moon about 1°, Jupiter and Saturn degrees). Caution = inside the span but ΔT uncertain by more than 15 minutes.
- **ΔT uncertainty.** The SMH 2016/2020 table gives the authors' own error to 2000 BCE (1,000 s there); the app
  scaled it by t² beyond (27 min at 3000 BCE, 53 min at 5000 BCE). That is optimistic for an extrapolation. P. J. Huber,
  "Modeling the length of day and extrapolating the rotation of the Earth", J. Geodesy 80 (2006) 283–303,
  doi:10.1007/s00190-006-0067-3, models the length of day as a Brownian motion plus decadal terms and gives the
  standard error of ΔT extrapolated N years beyond the data: σ = 365.25 · N · √(N·Q/3 · (1 + N/M)) ms, with
  Q = 0.058 ms²/yr and M = 2500 yr (**corrected the same day; this entry first had 1750 yr and N counted from
  720 BCE: see "Source check of from-memory values"**). Shown to the user: the larger of the model's figure and
  Huber's, with N counted from 500 BCE and from 2019: `DeltaT.CautiousSigmaSeconds`. Values: 12 min at 1000 BCE
  (SMH's), 32 min at 1500 BCE, 62 min at 2000 BCE, 2.5 h at 3000 BCE, 7.1 h at 5000 BCE, over a day before about
  9160 BCE; 31 min at 3000 CE. `DeltaT.SigmaSeconds` itself is unchanged (tests pin it).
- **How the formula was checked.** The paper is behind a paywall; I could read only its abstract (Springer page,
  2026-12-10), which says the model "predicts a standard error of 1 h" in ΔT "for extrapolation by 1,500 years from
  500 to 2000 BC". The formula and constants are now those printed by Espenak & Meeus after Huber
  (https://eclipse.gsfc.nasa.gov/SEhelp/uncertainty2004.html); with N = 1500 they give 3,732 s = 1.04 h. If someone
  has the paper, check Q and M against it.
- **What ΔT moves (wording in the app).** The user picks a clock time (UT side). An error in ΔT shifts the instant of
  uniform time, so the Moon's place at that clock time moves by σ × 0.549°/h and the Sun's by σ × 0.041°/h; and an
  event fixed by orbital motion (eclipse, phase, conjunction) falls at a clock time uncertain by σ, when the Earth is
  turned by σ × 15.04°/h. Not moved: sunrise, sunset and star risings on the local clock, rising and setting
  directions of Sun and stars, declinations (solstices, lunar extremes, standstill limits), star positions.
- **Why 15 minutes for the caution.** The Moon moves a quarter of its width (0.14°) and the Earth turns 3.8°: about
  where an occultation, a close conjunction or an eclipse at the horizon starts to change. It puts the caution from
  about 1130 BCE back and from about 2650 CE on (1300 BCE and 2600 CE before the source check). Earlier dates with a smaller error show nothing, to keep the notice
  worth reading.
- **Where it shows.** Nothing new covers the sky: a few words after the rate in the time bar (sky and solar-system
  views; "ΔT ± 2.3 h", or red "⚠ outside checked range"), and `Components/Sky/DateNotice.razor` (one line that
  opens in place, a `<details>`) in the Time panel (for the date being typed, and for a range's far end), at the top
  of Tools and of Events. Not in the Sightline panel: it sits on the sky view under the same time bar, and its
  numbers (obliquity, precession) do not depend on the fit or on ΔT.
- **Pluto.** One string, `DateReliability.PlutoCaveat`, shown in the detail text for dates before 1 CE. Set it to
  null when Pluto is corrected. It does not raise the level (so 1–1300 BCE shows nothing about Pluto).
- **Rejected:** a banner over the sky (covers it on a phone); a modal; changing `DeltaT.SigmaSeconds` itself.

## 2026-12-10 Fainter stars: Tycho-2 to V 10, in a tiled file the sky view loads only when it goes that deep
- **What:** 314,330 stars from V 4.9 to 10.0 that the Hipparcos list (`stars.csv`, V < 8) does not have, in
  `AstroTool/wwwroot/data/tycho2.bin` (3,296,628 bytes; about 2.87 MB deflated in the APK), built by
  `scripts/data/build_tycho.py`. 309,647 of them are V 8 to 10; 4,683 are brighter stars Hipparcos lacks (below).
- **Licence gate (checked before any data went in):** The Tycho-2 Catalogue, Høg E., Fabricius C., Makarov V.V.,
  Urban S., Corbin T., Wycoff G., Bastian U., Schwekendiek P., Wicenec A., 2000, Astron. Astrophys. 355, L27
  (2000A&A...355L..27H), CDS VizieR I/259. The catalogue's own ReadMe ends "License: CC-BY-NC-3.0 IGO"
  (https://vizier.cfa.harvard.edu/ftp/cats/I/259/ReadMe, the CfA mirror of CDS; cdsarc.cds.unistra.fr answered
  "Page unavailable" on the day), and ESA's page for the mission's catalogues says they "are distributed under the
  CC BY-NC 3.0 IGO licence" and asks for "Credit: ESA" (https://www.cosmos.esa.int/web/hipparcos/catalogues; that
  page names the Hipparcos and Tycho Catalogues, the Tycho-2 page itself states no terms, so the ReadMe is the direct
  statement). CC BY-NC 3.0 IGO allows copying and adapting for non-commercial purposes with credit, a link to the
  licence and a note of the changes. So: fine for a free app with no ads; **the app must never be sold or carry ads
  while it ships this file** (the same condition the DSS photos already set), and anyone reusing the repo
  commercially must leave the file out. Credit, licence and changes are stated in the file's own header, in the
  build script and in Settings > Data and accuracy. The Hipparcos tables the app has used since the start (I/239)
  carry the same licence line in their ReadMe; the credit line there says ESA but not the licence: worth adding.
- **Fetch:** two VizieR ASU-TSV requests to the CfA mirror (main catalogue with VT < 10.4, 484,885 rows, 55 MB;
  supplement-1 whole, 17,588 rows), generic User-Agent, a pause between them. Kept outside the repo.
- **Which stars:** every Tycho-2 (and supplement-1) star with 4.9 <= V < 10.0 whose Hipparcos number is not already
  in `stars.csv`. 43,505 rows were dropped as already present (they keep their Hipparcos astrometry). 67,180 kept
  stars do have a Hipparcos number (HIP stars of V >= 8): they are named by their TYC number only. Four stars with
  no VT are left out, as are five brighter than V 4.9 (next point).
- **Found on the way (not fixed here):** the Hipparcos-built `stars.csv` lacks some naked-eye stars. Tycho-2 has 31
  stars brighter than V 6.6 with no counterpart there, among them the two components at the position of ξ UMa
  (V 4.3 and 4.7; HIP 55203 is not in stars.csv), a V 4.3 star at the position of ξ Sco, a V 4.2 star 41″ from
  γ² Vel (γ¹ Vel) and a V 4.8 star 90″ from Acrux. The 26 of them from V 4.9 up are in the new file, so they show
  only once a view goes past V 6.6; the five brighter ones are in neither file. The right fix is in the main list
  (it is keyed by HIP number, so it needs a decision about ids): for the owner. Also about 1,090 stars of V 6.6 to 7.5
  and 3,566 of V 7.5 to 8 that Hipparcos does not have are now filled in from Tycho-2.
- **V and colour:** V = VT − 0.090 (BT − VT), B−V = 0.850 (BT − VT): the catalogue's own approximate relation
  (ReadMe note 7; ESA SP-1200 vol. 1 sect. 1.3). Good to a few hundredths for ordinary colours, worse for very red
  stars. 78 stars have no BT (no colour: drawn as B−V 0.6, sheet shows none); 1,119 fall outside −0.5 to 2.02 and
  are clamped (sheet says "2.0 or redder"). The sheet marks V and B−V as derived.
- **Positions:** the catalogue's mean position at epoch J2000 (already carried there by its own proper motions).
  587 stars have none (pflag X): observed position, epoch about 1991.5, no motion. Supplement-1 positions (J1991.25)
  are moved to J2000 with their proper motion where there is one. Proper motions are kept too (2 bytes a star, as
  sign·c²·0.25 mas/yr, about 5 % coarse) because this app is used thousands of years from now: the view moves the
  stars to the catalogue's epoch, re-doing it when the date moves 20 years. No parallax or radial velocity exists.
- **File:** tiles are the 9,537 GSC regions, which are the first number of every TYC name: a name leads straight to
  its tile, and the star record needs only the other two numbers (2 bytes). Per star 10 bytes: position as two
  16-bit offsets inside the tile's box (worst rounding 0.14″), TYC2/TYC3, V in 9 bits (0.01 mag) with B−V in 7
  (0.02 mag), proper motion. Columns rather than records, so typed arrays read them in place. Within a tile stars
  are brightest first, so a tile stops at the limit. Rejected: rows in `stars.csv` (parsed at start-up: 8 times
  the rows), one sorted all-sky list (every frame would walk all 314,000), HEALPix tiles (4 more bytes a star for
  the name), Git LFS (not wanted).
- **Loading and drawing (`sky.js`, "faint stars" section):** the file is fetched the first time a frame's limit is
  above V 6.6, after a paint: never at default settings (limit 6.5; Match my sky 6.0 with no reach), never at
  start-up. Each frame: tiles outside the view cone are dropped by a dot product, the rest by where their centre
  lands on screen; tiles under the horizon are skipped when the ground or the eye's limit hides them; a tile is
  unpacked the first time it is drawn. A wide field holds too many (97,000 on a phone screen at a 110° field to
  V 10): the limit is lowered in 0.1 mag steps until about 6,000 are expected, so wide views show the brightest and
  zooming in shows them all (on a phone held upright, below a field of about 15°). Same marks as the other stars: discs sized
  and faded against the limit, blue rings in Match my sky for what only optical help reaches.
- **Limits and settings:** the atlas limit that deepens with zoom now runs to 10 (was capped at 8): 8 at a 27°
  field, 10 at 12°. Settings > "Faintest stars on the chart" goes to 10 (default still 6.5, so nothing changes until
  it is raised). Match my sky: nothing new to set; the reach slider now has stars behind it down to 10.
  Milky Way code untouched: the map had its single stars removed, so points over the glow do not count twice.
- **Tap and search:** a tap gives `tyc:R-N-C`. .NET does not read the file: the view hands over the tapped star's
  record (`AstroTool.sky.faintStar`), kept in `FaintStars`, and the details sheet shows name, V, B−V, position now
  and at J2000, rise/set, proper motion and the source; the survey photo works too. Search accepts a full
  "TYC 1-13-1". Rejected: a second reader in .NET (3 MB twice in memory, and `OpenAppPackageFileAsync` on Android
  could not be tried now).
- **Speed (desktop, Node, sky.js's own work with a do-nothing canvas, 411 x 755; not rasterising, not the phone):**
  default settings unchanged within noise (0.7 to 0.9 ms a frame at a 110° field, before and after; the only new
  work is one comparison). File fetched and indexed once, in 20 to 100 ms on a busy machine. Binocular view, limit 10, 12° field:
  3.3 ms with 2,073 faint stars; first frame over new tiles 3 to 4 ms. Both star loops now skip stars outside the
  view cone before projecting them, which also sped up what existed: limit 8 at a 20° field went from 13.5 ms to
  1.8 ms. Match my sky with 4 mag of reach at a 110° field: about 21 ms against 16 to 18 ms with reach 2 before
  (the 41,000 Hipparcos stars are most of it; that mode was already the heaviest). Start-up: nothing added (no
  .NET work, no fetch; 270 more lines of script to parse). To be confirmed on the phone (perf.log has a new
  `faint` phase and `faintMax`).

## 2026-12-09 Milky Way layer: brightness map from ESA's Gaia EDR3 all-sky picture
- **What:** the sky view draws the Milky Way under the stars from a bundled brightness map
  (`AstroTool/wwwroot/data/milkyway.bin`, 102 KB), fetched by `sky.js` after the first full picture of the sky.
  Layers > "Milky Way" (`SkyOptions.MilkyWay`, on by default).
- **Source and licence:** "The colour of the sky from Gaia's Early Data Release 3 - equirectangular projection",
  4000 x 2000 px, https://sci.esa.int/web/gaia/-/the-colour-of-the-sky-from-gaia-s-early-data-release-3-equirectangular-projection
  Credit ESA/Gaia/DPAC, acknowledgement A. Moitinho, **CC BY-SA 3.0 IGO** (stated on that page). It is the summed
  light of 1.8 billion Gaia stars, so the dark clouds (Great Rift, Coalsack, Pipe and the "dark horse") and both
  Magellanic Clouds are there as the eye sees them. Share-alike is handled as for OpenNGC: the adapted file is itself
  shared under CC BY-SA 3.0 IGO, with source, credit, licence and the list of changes in the file's own ASCII header,
  in Settings > Data and accuracy, and in `scripts/data/build_milkyway.py`. The app's code is not a derivative.
- **Changes made to the source** (`scripts/data/build_milkyway.py`; the 17 MB picture is downloaded by hand, not
  kept in the repo): luminance only; single stars removed with medians (the app draws stars from Hipparcos);
  light blur; tone curve that cuts the faint halo no eye sees as "Milky Way" (picture luminance 0.33 -> 0,
  0.97 -> 1, gamma 0.8); resampled to a cube map in the J2000 frame, 6 faces of 128 x 128 bytes plus a 1-texel border.
- **Rejected:** d3-celestial `mw.json` (BSD-3 code, but the outlines come from a third party's Milky Way outline
  catalogue whose own licence I did not verify, and a few flat contour levels look like a cartoon band);
  Mellinger's panorama (non-commercial, no redistribution); a density map queried from the Gaia archive (a full-table
  query, with nothing gained over the published picture for a naked-eye layer).
- **Why a cube map of J2000 directions:** lookup is two divisions and four byte reads, no trigonometry, no pole
  problems, and precession over deep time comes free from the frame matrix (the map is as fixed as the stars).
- **Drawing:** a texture of about 12,000 texels (one per ~5 CSS px on a phone) is repainted only when the view, the
  sky's rotation (0.05 degrees or a quarter pixel) or the sky's darkness changes, then scaled up smoothly under the
  grid, lines and stars. Same method as the sky gradient, so it is right in every camera mode (dome, horizon,
  window, table chart mirrored, camera's gnomonic lens). Only the texture's alpha is written.
- **Visibility model** (a depiction tied to real quantities, not photometry): a map byte is brightness on a scale
  about linear in magnitudes, 3.2 mag from 0 to 255. The sky sets a "floor" that is subtracted: 0 for a naked-eye
  limit of 6.6 or better, otherwise the difference in sky surface brightness from Schaefer's (1990) relation between
  limiting magnitude and sky brightness, divided by 3.2. The limit is "Match my sky"'s NELM (and twilight's limit
  when Daylight is on); without Match it is twilight alone. So the faint winter Milky Way goes first, Cygnus is
  patchy at NELM 6, only the Sagittarius/Scutum clouds are left at 5.5, traces at 5.0, nothing from about 4.6.
  Extinction (the frame's Schaefer table, as for stars) adds to the floor towards the horizon; at half weight
  when not matching the eye, because the atlas leaves its stars undimmed. Nothing is drawn below the horizon
  unless the ground is off in atlas mode (whole sphere, like the stars). Peak opacity 0.42 of a cool white, so no
  grey wash: three quarters of the sky has a zero in the map. Night vision stays red (it is a CSS filter on the app).
- **Not done then:** moonlight did not dim it (done later for stars and Milky Way together, see the observing aids entry);
  refraction is ignored for the glow (under the map's resolution).

## 2026-12-09 Archaeo audit: conventions fixed in code (full findings in docs/ARCHAEO-AUDIT.md)
- **Arcus visionis = Sun's depression with the star at true altitude 0°** (Ptolemy, Schoch), not 1° as before. Why:
  published AV values and the physical model's "implied arcus visionis" use that definition; the old one made the same
  number about 1° stricter (Sirius at Memphis, AV 10°: 19 July became 18 July Julian, 2000 BCE). The default AV formula
  (11.5 + 1.1 m) is unchanged; it is at the early end for stars of magnitude 1 and fainter (owner question in the audit).
- **One refraction law in both directions:** Bennett 1982 for apparent to true, and its numerical inverse for true to
  apparent (was Sæmundsson held constant below −1° true, 3′ to 11′ short for skylines at −0.5° to −1°). Pressure and
  temperature are optional inputs of the Sightline panel only; the default stays the formula's 1010 hPa and 10 °C
  everywhere so that the panel, the declination lines and the engine's drawn Sun and Moon agree. Site-height pressure
  for the whole engine is proposed, not done (it belongs in SkyEngine).
  Tested 2026-12-11 (ArchaeoAuditTests): the engine's `RefractionAngle(Normal)` below −1° true (1.9.0) is Bennett's
  inverse less a 0.50′ join offset, times Astronomy Engine's nadir taper (h + 90)/89, so it falls short of
  `RefractionForTrue` by 0.50′ at −1°, 1.23′ at −2.2° and 1.44′ at −2.5°. The deferred check's "within 1.2′ from −1°
  to −2.5°" was an estimate that ignored the taper; the test pins the computed 0.50′ and 1.44′ (±0.01′) instead of
  loosening a bound. Below the refraction spread at the horizon (±0.15°), so the engine code is left as it is.
- **Lunar targets are quoted at their geocentric declination** (ε ± i) and compared with the parallax-corrected
  Moon-centre declination of the sightline (Thom's and Ruggles' practice), instead of shifting the target by the
  parallax and showing that shifted number under the standstill's name.
- **Disc convention is the centre** everywhere (lines, labels, extremes); the Sightline panel and the Tools Epoch card
  also give the upper limb (and the panel the lower limb). Mean semi-diameters 16.0′ and 15.5′, mean lunar parallax
  57.0′, except the lunar extremes list, which uses the parallax of each night.
- **Standstill lines stay at the mean limits ε ± i**; the ±0.15° swing is stated in the labels and the scan gives the
  actual monthly extremes. **Cross-quarter lines stay at solar longitude 45° etc.**; the Tools page adds the
  declinations by time (halfway between solstice and equinox; halfway between the solstices).

## 2026-12-09 Survey photo on tap: DSS2 colour via CDS hips2fits
- **What:** the details sheet of a star or deep-sky object has a "Survey photo" button. On tap only (never
  automatically) the phone fetches one JPEG cutout of that patch of sky from CDS hips2fits, caches it
  (`FileSystem.CacheDirectory/survey`, 50 MB, least-recently-used eviction) and shows it with its credit line.
  Nothing is bundled in the app.
- **Survey: DSS2 colour (`CDS/P/DSS2/color`) everywhere.** It is the only one of the candidates with all-sky
  coverage (`moc_sky_fraction = 1`) and explicitly written terms that cover software applications.
  Pan-STARRS DR1 colour covers 76-78% of the sky (dec > -30°) and DESI Legacy Surveys less; mixing surveys would mean two
  credit lines and a coverage test for a first version, so not now. Pan-STARRS is the obvious upgrade for small
  northern galaxies later (see below for its terms).
- **Terms found (checked 2026-12-09):**
  - DSS (all plates, and the colour images derived from them): STScI "Copyright Notice" says the images are not public
    domain, "may be used freely for all scientific, educational, and non-profit purposes", naming software
    applications and websites as examples, under CC BY-NC-SA 4.0, which forbids for-profit use.
    Copyright holders: POSS-II plates © Caltech; UK Schmidt plates © UK SERC/PPARC (to 1993) and the
    Anglo-Australian Observatory Board (from 1993); colour images keep the rights of their plates.
    https://archive.stsci.edu/dss/copyright.html ; MAST data-use page repeats the DSS/GSC exception:
    https://archive.stsci.edu/publishing/data-use
  - The CDS HiPS (`https://alasky.cds.unistra.fr/DSS/DSSColor/properties`): `obs_copyright = Digitized Sky Survey -
    STScI/NASA, Colored & Healpixed by CDS`, `obs_copyright_url = http://archive.stsci.edu/dss/copyright.html`,
    `hips_copyright = CNRS/Unistra`, plus a long `obs_ack` (STScI grant NAG W-2166, Palomar/Caltech, UK Schmidt/ROE/AAO).
  - hips2fits (https://alasky.cds.unistra.fr/hips-image-services/hips2fits): public, no key, no stated terms of use
    or rate limit. The only limit stated is 50 million pixels per cutout. It asks research use to acknowledge
    "This research made use of hips2fits, a service provided by CDS." No User-Agent rule was found; we send
    `AstroTool/1.0 (open-source astronomy app; +https://github.com/SquidPony/astrotool)` (no personal data).
  - Pan-STARRS DR1 (not used yet): served from MAST, whose default is public domain (CC0) except listed exceptions
    (DSS/GSC, HLSPs); PS1 asks publications to use its long acknowledgement and cite Chambers et al. 2016.
    https://outerspace.stsci.edu/spaces/PANSTARRS/overview , https://archive.stsci.edu/publishing/data-use
  - DESI Legacy Surveys: its acknowledgement page could not be fetched (TLS error); not used.
- **Why this is allowed:** AstroTool is free, open source and non-profit. Each image is fetched on the user's own
  device, for their own viewing, with the credit and licence shown next to it. The cached copy stays on the device
  and is never redistributed. The NC clause means **the app must never be sold or carry ads while it shows DSS images**;
  if that ever changes, switch to a public-domain survey (e.g. Pan-STARRS from MAST) or remove the feature.
- **Credit shown under every image** (`SurveyImageSource.DssCredit`): "Digitized Sky Survey (DSS2) – STScI/NASA;
  POSS-II plates © Caltech/Palomar, UK Schmidt plates © UK SERC/PPARC and AAO. Coloured by CDS (CNRS/Unistra);
  cutout from CDS hips2fits. CC BY-NC-SA 4.0." (sentence text is the code's constant; links to the STScI notice).
- **Load:** one request of about 100 KB per tap, cached so that each field is fetched once. That is less than a
  browser session in Aladin Lite.

## 2026-12-09 Telescope targets: the dark window and the list
- **Dark window:** Sun's centre (geometric) below −12°, i.e. from nautical dusk to nautical dawn; astronomical darkness
  (−18°) never comes in summer at the latitudes of Britain and north, so −12° keeps a usable list all year. If it is
  already dark, from now to dawn; otherwise the next window within 24 h. No −12° night: −6°, then the horizon, each with
  a note; midnight sun: the 6 h around the Sun's lowest point; polar night: 24 h. Sun sampled every 10 min, crossings
  bisected to ~10 s; objects sampled every 10 min plus the window's ends (apparent altitude, refraction on).
  Tested 2026-12-11 (ShowpiecesTests): the polar-night branch needs the Sun below −12° all day: noon altitude
  90° − φ − 23.44° < −12°, i.e. φ above 78.56° even at the December solstice. The deferred check's 78° N is just
  short of it (noon Sun −11.4°, a 21.6 h window ending near noon, no note: correct by the rule), so the test checks
  that and uses 80° N for the 24 h polar-night window. Code unchanged.
- **Equipment filter is an exact match** on the least equipment that shows an object well (eye / binoculars / small
  70-100 mm / larger 150 mm+), not "everything this equipment can reach": with "up to" semantics the largest class
  would be the whole list.
- **Notes only state figures we are sure of** (WDS separations and magnitudes, GCVS ranges and periods, rounded);
  others are left out. Objects missing from the app's catalogues were added from OpenNGC (deep sky) or dropped (stars).

## 2026-12-03 Replace the hand-rolled ephemeris with Astronomy Engine
- **What:** AstroTool.Core computes Sun/Moon/planet/Galilean-moon positions, rise/set/culmination, moon phases,
  eclipses and seasons with Astronomy Engine (`CosineKitty.AstronomyEngine` 2.1.19, MIT, zero dependencies).
- **Why:** accuracy is the top requirement of the original brief (PR #1 prompt). The old engine (Copilot, 2026-04)
  was simplified VSOP87 "secular elements" + a 15-term lunar series, and its star code was outright wrong
  (e.g. Altair RA 9.72h vs true 19.85h on 2026-12-03: the proper-motion step garbles RA), yet its 88 tests passed.
  Astronomy Engine is validated against JPL Horizons/NOVAS to ~1 arcminute.
- **Checked before adding (standing rule):** OSV query for the NuGet package returned no advisories; the release is
  from 2023-12-14; no transitive dependencies.
- **Stars:** catalog J2000 positions + proper motion, rotated to the observer's horizon with Astronomy Engine's
  precession/nutation matrices (one matrix per frame), refraction applied. Annual aberration (<=20") ignored.
- **Star catalogue to V 8.0 (2026-12-08):** 41,057 Hipparcos stars (was 9,827 to V 6.59). The conventional naked-eye
  limit is 6.5, but practised observers at the darkest sites reach 7.6 to 8.0 (Bortle class 1), so the old file could
  not show everything the best eyes see. Rows from `scripts/data/extend_stars.py` (CfA VizieR mirror; CDS was down),
  checked against the old rows: identical positions for all 9,827. Hipparcos is complete to V 7.3 at worst, so the
  last half-magnitude is slightly thin. No names for the added stars.
- **Owner latitude (2026-12-03):** all previous code/UI was made by older agents and may be discarded freely.

## 2026-12-03 Automated UI testing via WebView2 DevTools, app runs offscreen
- `scripts/qa/start-app.ps1` launches the Windows build on StudioKit's hidden desktop with
  `--remote-debugging-port`; `scripts/qa/cdp.ps1` drives it (JS eval, screenshots). No app changes needed, and it
  keeps windows off the owner's screen (StudioKit quiet rule).
- Note: Blazor caches JS interop function lookups, so wrapping `window.AstroTool.*` after load does not intercept calls.

## 2026-12-03: Vendor Astronomy Engine and correct it for deep time
Measured against JPL DE441 (Horizons), Astronomy Engine 2.1.19 drifts far from the present: at 2000 BCE the Moon is
~54' off, the Sun 4.5', Jupiter 21'; at 3000 BCE the Moon ~98'. Precession and nutation are fine (< 0.4').
The Moon's error is mostly a t-squared term (its 1954 lunar theory uses an older tidal acceleration).
For an archaeoastronomy user this matters (lunar standstills, solstice alignments), so we vendored the single MIT
source file (`AstroTool.Core/Vendor/AstronomyEngine`, exact v2.1.19) and patched in empirical corrections to Earth's,
the planets' and the Moon's coordinates, fitted to DE441 at 2,400 random epochs 3000 BCE – 3000 CE and checked on 400
others (results table in the Vendor README; Sun 0.1', Moon 1', Venus 0.13', Saturn 13.5' worst case).
A regular sampling grid was tried first and aliased the periodic errors into the fit: use random epochs.
Alternatives rejected for now: shipping Chebyshev fits of DE441 (tens of MB), porting ELP/MPP02 (large, slower to verify).
Also: time is `SkyTime` (UT days since J2000) everywhere, so BCE dates work; calendars are proleptic Julian/Gregorian
with astronomical year numbering; the observer clock uses the time zone 1900–2200 and local mean time otherwise.

## 2026-12-09: Engine precession on Vondrák 2011; corrections refitted in segments to 9501 BCE
- **Precession.** The engine's `precession_rot`, mean obliquity and sidereal time now use Vondrák, Capitaine & Wallace
  2011 (`Sky/Precession.cs`), which the ecliptic of date already used. IAU 2006 is a polynomial: against Vondrák its
  pole is 0.5' off at 3000 BCE and 3.6' at 5000 BCE, almost all in declination, so in rising and setting azimuths.
  Near the present the two agree to 0.001". Sidereal time is the integral of the equinox's motion along the equator
  from the same matrix, so hour angles stay consistent (an IAU 2006 sidereal-time polynomial with a Vondrák matrix
  would be 10" out at 3000 BCE). The IAU code stays in the file behind `Astronomy.Iau2006PrecessionOnThisThread`.
- **The old fit failed outside its span.** Holding only the polynomial at the edge let slow resonant terms run on:
  Jupiter and Saturn were tens of degrees off within decades of 3000 BCE, over 100° near 5000 BCE. The main user works
  at 3000-5000 BCE, so this was fixed here and not left as a note. Now the fit runs from 9501 BCE (Horizons serves
  DE441 from 9999 BCE) to 3000 CE in five 2,500-year segments (one polynomial cannot follow 125 centuries), and
  outside it the correction is held in a way that stays bounded (see `LongTermFit.MinT`).
- **More terms.** Trials on held-out instants showed the error floor came from missing arguments, not from segment
  length: adding lunar arguments, harmonics of each planet's anomaly and great-inequality combinations cut Saturn's
  worst case for 3000 BCE - 3000 CE from 13.5' to 1.3', Mercury's from 4.7' to 0.5', the Moon's from 1.1' to 0.2'.
  Rejected: one segment for the whole span (with the old terms the Moon was 28' off at worst), 10 or more segments (no gain).
- **Moon target.** The Moon is fitted to DE441's geometric vector. The old samples were astrometric directions, 20"
  away (Earth's motion during the light time); once the basis had a term at the lunar month it fitted that offset
  and the apparent Moon came out 0.36' wrong at the present, which is how it was found.
- **Earth-Sun distance** is corrected too: its error (245 ppm RMS at 5000-3000 BCE) moved Venus by up to 2'.
- **Fit method.** Normal equations on unit-length columns with a 1e-9 ridge: in the old fit slow terms and the
  polynomial cancelled by thousands of arcminutes, which is what ran away outside the span.
- **Reference for the frame of date.** No outside check of Vondrák was possible: Horizons' apparent places use its
  own long-term frame, which differs from Vondrák by 0.4' in declination at 5000 BCE (IAU 2006 differs by 3.4').

## 2026-12-10: Pluto from a Chebyshev series fitted to DE441, not a correction of the integrator
- **What:** inside 9551 BCE – 4050 CE `CalcPluto` no longer uses the engine's state table and 146-day integrator. It
  reads the Pluto system barycentre's position from the solar-system barycentre out of a Chebyshev series fitted to
  JPL DE441 (`Vendor/AstronomyEngine/PlutoFit.cs`, generated `PlutoFit.Coefficients.cs`, built by
  `scripts/data/build_pluto_fit.py`). Velocity is the series' derivative. Heliocentric = series minus the Sun's place
  about the barycentre from the engine's corrected Jupiter–Neptune (as the engine always did).
- **Result:** heliocentric direction within 0.004′ (0.25″) of DE441 at 2,000 instants the fit never saw, every era
  from 9551 BCE to 4050 CE; distance within 1.3 ppm. Before: RMS/worst 1.1′/3.0′ for 1000–3000 CE, 2.5′/4.9′ for
  1–1000 CE, 16′/43′ for 1001–1 BCE, 39′/86′ for 3001–1001 BCE, 46′/89′ for 5001–3001 BCE, 29′/53′ for 9501–7001 BCE.
- **Why a series and not a fitted correction like the planets:** the other bodies have an analytic theory (VSOP87,
  the lunar series) whose error is a smooth sum of a few slow terms, so a small fitted correction works. Pluto has no
  theory in the engine, only a numerical integration from a table that is itself 3′ from DE441 at 1000 CE, and the
  integration's error grows with the distance from the table and depends on the corrected giant planets. Correcting
  that means fitting the error of an error. Pluto itself is easy: 248-year period, nothing fast in its barycentric
  motion, so 16 terms per century and coordinate reproduce DE441 to 0.25″.
- **Why barycentric:** the heliocentric path carries the Sun's wobble about the barycentre (Jupiter's 12 years,
  0.005 AU = 0.4′ at Pluto), which would need about three times the terms. The engine already has the Sun's
  barycentric place; its error from the giant planets' residual errors is under 1e-5 AU here.
- **Size:** 136 centuries × 3 coordinates × 16 integers in units of 1e-7 AU: 48 KB of source, 26 KB in the assembly.
  Degree chosen from the check set: degree 13 leaves 1.0″ worst, 15 leaves 0.25″, 19 leaves 0.08″ (the floor is the
  rounding and the 32 nodes per century); 15 is far inside what anything else in the app can show.
- **Span:** starts half a century before the other corrections (9551 BCE) and runs to 4050 CE, the end of the stock
  engine's own Pluto table, so no date gets worse than stock. Pieces meet to 1e-5 AU (0.07″); not forced to be
  continuous, because that is below every other error.
- **Beyond the span** the engine's integrator carries on, but starting from the series' end state (position and
  velocity) instead of from the stock table, with the steps remembered as before. Measured against DE441:
  9990–9551 BCE 0.6′ RMS, 1.8′ worst; 4050–5000 CE 1.1′ RMS, 2.2′ worst. No jump at the hand-over (1e-7 AU).
- **Speed** (microseconds per call, 20,000 random instants, this PC, Release): `HelioVector(Pluto)` before year 0
  14–15 → 10–11; `GeoVector(Pluto)` with aberration 42–48 → 32–36; `BaryState(Pluto)` 14.5 → 0.3. What is left is the
  Sun's barycentric place (four VSOP planets with corrections); `HelioVector` now skips their velocities. The first
  call in deep time no longer crawls from year 0: 470 ms → 3 ms at 9400 BCE. `PlutoReadyAt` is true anywhere in the
  series, so the solar-system view never waits for Pluto inside 9551 BCE – 4050 CE.
- **Kept:** `RawEngineOnThisThread` still gives the stock table and the stock crawl from its ends (to measure against).
- **What the number means:** agreement with DE441, the same standard as the other bodies. DE441 itself rests on
  about a century of observations, under half of one Pluto orbit, so Pluto's true place thousands of years
  back is less certain than this agreement; JPL does not publish that uncertainty for deep time.
- **Tests:** `PlutoDeepTimeTests` reference values changed on purpose (they were the stock crawl's output; now DE441
  from Horizons, 5e-5 AU tolerance inside the series). Not run (tests deferred until 2026-12-11).

## 2026-12-10: Radial velocities for the stars; α Centauri on its centre of mass
- **What:** `stars.csv` has a last column `rv_kms` (empty = not known). `CatalogStar.RadialVelocityKms` feeds
  `StarMotion.Propagate`, so every star with a parallax and a radial velocity moves in a straight line in three
  dimensions: its proper motion grows as it nears, and its path bends on the sky (perspective acceleration).
- **Licence gate (checked before the data went in):** Pulkovo Compilation of Radial Velocities for 35,495 Hipparcos
  stars, G. A. Gontcharov 2006, Astronomy Letters 32, 759 (2006AstL...32..759G), CDS VizieR III/252. Its ReadMe
  (https://vizier.cfa.harvard.edu/ftp/cats/III/252/ReadMe, read today; cdsarc.cds.unistra.fr answered 404 all day)
  has **no licence line**, the same as I/311 and V/50, which the app already uses on citation. What I rely on: the
  values are measurements (facts) compiled from 203 published papers; CDS distributes its catalogues free of charge
  for scientific use and asks for citation of the catalogue and of VizieR; the app is free, open-source, ad-free and
  already non-commercial-only because of the Hipparcos licence. The wording of CDS's own "Rules of usage of VizieR data" page was read later the same day from the Internet
  Archive (CDS still down): free "in a scientific context" with citation, no word on redistribution; see "Source
  check of from-memory values", item 4. Owner question 9 (default
  applied: ship with credit; the column can be emptied with one script run if the answer is no).
  Gaia DR3 was not used: it has no velocities for the brightest stars (the ones that matter here) and would have
  needed a HIP cross-match; GCRV/XHIP are compilations with the same licence position and no gain.
- **Fallback for bright stars:** Pulkovo leaves out most spectroscopic binaries and many hot stars (Spica, Alnitak,
  Menkalinan ...). Where it has nothing, the Bright Star Catalogue (V/50, already a source of this file; whole
  km/s) is used by HD number. Their effect is small (at 3000 BCE the largest is 49″, for a V 6.8 star; then 16″
  for τ¹ Eri; five are over 10″), but the details sheet
  can then show a radial velocity for nearly every naked-eye star.
- **Counts:** 23,431 of 41,095 stars have a value (Pulkovo 22,388, Bright Star Catalogue 1,041, α Cen 2);
  4,998 of the 5,001 brighter than V 6.0; 9,327 of 9,859 brighter than V 6.6. File 3,039,062 → 3,177,053 bytes.
- **α Centauri A and B are two rows** (HIP 71683, 71681), and Hipparcos gave each star its own three-year motion,
  which includes the 80-year orbit: the two proper motions differ by 0.34″/yr, so the app drew the pair 28′ apart
  at 3000 BCE and 66′ apart at 10,000 BCE (they never part by more than 22″). Both rows now carry the motion of
  the centre of mass: proper motion −3619.9, +693.8 mas/yr, parallax 747.17 mas, radial velocity −22.393 km/s
  (Kervella, Mignard, Mérand & Thévenin 2016, A&A 594, A107, table 1; read from the paper today, arXiv:1610.06079).
  J2000 places unchanged, so the pair keeps its J2000 offset (15″) at every date. Together with the radial velocity
  this moves A by 32′ and B by 27′ at 3000 BCE (24′ of it is the radial velocity), 2.2° at 10,000 BCE.
  **These are the only two rows whose old cells changed**; the script asserts it.
- **Other doubles, noted and not changed:** 61 Cyg A/B (HIP 104214, 104217; V 5.2, 6.1; period about 680 years)
  have the same fault at a smaller scale: their Hipparcos motions differ by 0.14″/yr, so they are drawn 9′ apart
  at 3000 BCE and 17′ at 10,000 BCE (0.5′ at J2000). Sirius and Procyon have unseen-to-the-eye companions (50 and 41 years); Hipparcos's three-year proper
  motion of each includes some orbital motion, which long-baseline catalogues (FK5/FK6) average out. I did not
  measure this today; from the size of the orbits it is of the order of 1′ at 3000 BCE, about the size of the
  radial-velocity term for Sirius. Next step if wanted: long-term proper motions from FK6 (Wielen et al. 1999,
  CDS I/264) for the bright astrometric binaries, and a centre of mass for 61 Cyg. Orbital motion itself (the star
  circling the centre of mass) is at most a few arcseconds for any of them and is ignored.
- **The model, checked:** `StarMotion.Propagate` is the standard model of stellar motion (ESA 1997, The Hipparcos
  and Tycho Catalogues, vol. 1, §1.5.5): position vector from parallax, velocity from proper motion and radial
  velocity, r(t) = r₀ + v·t, then back to a direction. It was already written that way; only the radial velocity
  was missing (0 everywhere). It leaves out light-time and special relativity, which SOFA's iauStarpm includes.
  `scripts/data/check_space_motion.py` holds a line-for-line copy of the C# and an independent Python port of
  iauStarpv + iauStarpm. Over all 23,206 stars with a radial velocity and a usable parallax, at 10,000 BCE the two
  differ by more than 1″ for six stars; the largest is 3.0″ (Groombridge 1830). The app's own code, run through a
  scratch console program on the new file, agrees with the Python copy to 5e-10″ (123,285 positions).
  Published check: straight-line motion from the new α Cen values gives closest approach 0.967 pc, 27,955 years
  after J2000; the figures usually quoted are about 0.9–1.0 pc and 27–28 thousand years.
- **Bad parallaxes:** parallax ≤ 0 (422 stars: no solution, or negative) means distance unknown: great-circle motion
  at the catalogue rate, radial velocity ignored. A small positive parallax needs no cap, because the radial term
  scales with v_r·t·parallax and nothing is divided by it: among the 1,200 stars under 1 mas the largest
  radial-velocity shift at 10,000 BCE is 1.9″. No non-finite result for any star at ±12,000 years.
- **What it changes** (shift of the J2000-frame place from using the radial velocity; last columns: this model
  against SOFA). 3000 BCE = 5,000 years before J2000, 10,000 BCE = 12,000.

  | Star | V | RV km/s | shift 3000 BCE | vs SOFA | shift 10,000 BCE | vs SOFA |
  |---|---|---|---|---|---|---|
  | α Cen A and B (centre of mass) | −0.01, 1.35 | −22.4 | 24.0′ | 0.05″ | 120.9′ | 0.27″ |
  | Sirius | −1.44 | −5.5 | 1.2′ | 0.00″ | 6.6′ | 0.00″ |
  | Arcturus | −0.05 | −5.2 | 26.8″ | 0.00″ | 2.5′ | 0.01″ |
  | Vega | 0.03 | −20.6 | 23.7″ | 0.00″ | 2.2′ | 0.00″ |
  | Capella | 0.08 | +29.5 | 25.2″ | 0.00″ | 2.5′ | 0.01″ |
  | Procyon | 0.40 | −3.3 | 30.1″ | 0.00″ | 2.9′ | 0.00″ |
  | Altair | 0.76 | −26.6 | 1.4′ | 0.00″ | 7.9′ | 0.02″ |
  | Aldebaran | 0.87 | +54.2 | 13.7″ | 0.00″ | 1.3′ | 0.01″ |
  | Pollux | 1.16 | +3.2 | 5.0″ | 0.00″ | 28.7″ | 0.00″ |
  | Fomalhaut | 1.17 | +6.5 | 8.0″ | 0.00″ | 46.2″ | 0.00″ |
  | Canopus | −0.62 | +20.3 | 0.17″ | 0.00″ | 1.0″ | 0.00″ |
  | Rigel, Betelgeuse, Antares, Spica, Polaris | | | under 0.2″ | | under 1″ | |
  | Alcyone (Pleiades) | 2.85 | +5.4 | 0.05″ | 0.00″ | 0.31″ | 0.00″ |
  | τ Cet | 3.49 | −16.8 | 3.7′ | 0.01″ | 20.3′ | 0.04″ |
  | δ Pav | 3.55 | −21.4 | 2.4′ | 0.01″ | 13.5′ | 0.03″ |
  | ε Eri | 3.72 | +16.3 | 2.2′ | 0.00″ | 12.9′ | 0.02″ |
  | e Eri (82 Eri) | 4.26 | +87.4 | 20.7′ | 0.18″ | 129.6′ | 1.1″ |
  | 40 Eri A | 4.43 | −42.5 | 14.1′ | 0.07″ | 73.7′ | 0.44″ |
  | ε Ind | 4.69 | −40.0 | 20.7′ | 0.10″ | 105.3′ | 0.58″ |
  | μ Cas | 5.17 | −98.9 | 19.6′ | 0.20″ | 100.4′ | 1.1″ |
  | 61 Cyg A | 5.20 | −65.9 | 38.3′ | 0.27″ | 185.0′ | 1.4″ |
  | Groombridge 1830 | 6.42 | −98.3 | 30.0′ | 0.44″ | 143.9′ | 3.0″ |
  | Lacaille 9352 | 7.35 | +8.0 | 7.1′ | 0.00″ | 36.6′ | 0.08″ |
  | Lalande 21185 | 7.49 | −85.8 | 58.1′ | 0.46″ | 265.6′ | 1.9″ |

  At 3000 BCE the shift is over 1′ for 44 of the stars brighter than V 6.6 (67 of the whole list), over 10″ for
  202 (402), over 1″ for 1,282 (3,010). Barnard's star (V 9.5) and Kapteyn's star (V 8.9) are fainter than this
  list: they are Tycho-2 stars in the sky view and move at their catalogue rate.
- **Every place a star is put at another date** goes through `CatalogStar.PositionAt` or `StarProjector`, which
  both call `StarMotion.Propagate` with the radial velocity: the sky view's star list (`SkyScene.BuildCatalog`,
  `StarBlock`; sky.js gets finished J2000-frame places and does no star motion of its own for these stars), the
  sightline and alignment matches (`Archaeo`), heliacal risings and settings by arcus visionis and by Schaefer's
  model (`Heliacal`, `HeliacalPhysical`), the details sheet (`ObjectInfo`, which also lists the radial
  velocity), tonight's telescope targets (`Showpieces`, `StarProjector.Altitude`). Lunar extremes use no stars.
- **Tycho-2 faint stars** (`FaintStars.cs`, `unpackTile` in sky.js) have no parallax or radial velocity in the
  file: they move in a straight line at infinite distance (a great circle at the catalogue rate). That is right for
  them: they are far (the near, fast stars are almost all in the Hipparcos list), and their proper motions are
  kept to about 5 % anyway. Not changed.
- **Data format:** the new column is last; rows, ids and order are as they were. The reader takes rows with or
  without it. Nothing saved by the app holds star data (saved things hold ids such as `hip:32349`); the sky view's
  packed star list is places and magnitudes, unchanged in shape. `build_tycho.py` reads columns by number from the
  front: not affected. Build order: `build_sky_data.py`, `extend_stars.py`, then `add_radial_velocities.py`.
- **Speed:** nothing new on the per-frame path (stars are placed once per 0.1-year step of the date, in .NET).
  Placing all 41,095 stars: 4–5 ms on this PC with or without radial velocities (same arithmetic; the value was
  a zero before).

## 2026-12-10: DE441 corrections and Pluto series extended to 9999 BCE – 9999 CE (Fable round 6)
- **How far DE441 can be had.** DE441 runs from 13,200 BCE to 17,191 CE, but JPL Horizons serves it only from
  9999 BCE Mar 21 to 9999 CE Dec 30, for every body and for vectors as well as observer tables (asked 2026-12-10:
  "No ephemeris for target "Moon" prior to B.C. 9999-MAR-21 00:00:00.0006 TT", "... after A.D. 9999-DEC-30
  12:00:00.0011 TT"). The fit now covers all of that: T = −119.977 … +79.998 (7 April 9999 BCE – 18 December 9999 CE).
  That is also everything the app's date fields accept (years 1–9999, BCE or CE). The Upper Palaeolithic
  (before 10,000 BCE) is still out of reach: it needs the DE441 kernel files themselves (`de441_part-1.bsp`,
  about 1.5 GB, public on JPL's ftp area) and a Chebyshev reader for them. Not done: the task allowed Horizons only,
  and a download of that size wants the owner's word. The fitting code would take such samples unchanged.
- **Segments.** Nine instead of five: edges at T = −119.977, −105, −90, −65, −40, −15, +10, +35, +60, +79.998. The four
  from 6501 BCE to 3000 CE are the 2026-12-09 ones, refitted on the same instants (results there differ by a few
  hundredths of an arcminute at most). Before 8001 BCE the segments are 1,500 years and the sampling is doubled: the
  stock engine's errors grow fastest there (Moon 14° RMS at 9999–9501 BCE) and the Moon's worst case in a 2,500-year
  segment was already 2.7′. Same basis, same blend (±250 years), same fit (normal equations, 1e-9 ridge).
- **Result** (worst case on 1,310 held-out instants, arcminutes; full table in `Vendor/AstronomyEngine/README.md`):
  9999–9501 BCE Moon 2.4, Jupiter 4.8, Saturn 3.1, Sun 0.13; 9501–7001 BCE Moon 2.6, Jupiter 3.0, Saturn 2.6;
  3000–5500 CE Moon 0.10, Jupiter 0.5, Saturn 0.6; 5500–8000 CE Moon 0.19, Jupiter 1.1, Saturn 0.8; 8000–9999 CE
  Moon 0.40, Jupiter 1.5, Saturn 1.3. Before: held at the 9501 BCE edge, 9990–9510 BCE was Moon 62′ RMS / 138′ worst,
  Jupiter 3.6° / 8.4°, Saturn 8° / 17°; after 3000 CE was never measured (stock engine there: Moon 15′ RMS at
  3000–5500 CE, 106′ at 8000–9999 CE; Saturn 6.6′ and 116′).
- **Jupiter's 4.8′ at 9999–9501 BCE** is the largest figure in the table (RMS 1.8′) and sits at the outer edge of
  the data, where a segment has samples on one side only. Left as measured: it is the same class as the neighbouring
  era (3.0′), and nothing earlier can be fetched to pin the edge.
- **Size.** `LongTermFit.Coefficients.cs` 220 → 313 KB, `PlutoFit.Coefficients.cs` 48 → 70 KB: +115 KB of source.
  Coefficients are now written with 12 significant digits instead of 17 (the largest are a few thousand arcminutes,
  so 1e-8′ is kept); with 17 the nine segments would have taken about 400 KB.
- **Speed** unchanged: one more comparison per call to find the segment. Measured (microseconds, Release, 20,000
  random instants, before → after, same run-to-run scatter of about 20 %): `GeoMoon` 5.6–8.0 → 5.5–6.8;
  `HelioVector(Jupiter)` 2.9–5.3 → 2.6–2.9; `HelioVector(Pluto)` 10.2–14.8 → 9.2–10.0.
- **Joins.** Smoothstep blend as before. Measured end to end: the second difference of each body's geocentric
  direction over one minute at every edge and blend limit equals that 15 minutes away (Moon 0.006″).
- **Pluto.** The series now has 200 pieces of 36,520.43 days over the same span (was 136 centuries, 9551 BCE –
  4050 CE), same 16 terms; 0.27″ worst from DE441 as seen from the barycentre, heliocentric 0.004′ worst in every
  era on 3,000 held-out instants. The integrator is now needed only outside 9999 BCE – 9999 CE.
- **How it was run.** No test was run (tests are deferred until 2026-12-11). `DeepTimeDiagnostics.WriteCoefficients`
  and `ReportCheckSet` were called from a small console program outside the repo that references the test assembly
  (`ASTROTOOL_REPO` tells `WriteCoefficients` which checkout to write into); they are the fit's build and check
  tools, not assertions. The Horizons samples and that program are in the session scratch folder, not in the repo.
- **Date notice.** `DateReliability.FirstYear/LastYear` = 9999 BCE / 9999 CE; the accuracy table has ten eras. The
  "outside checked range" notice can now only appear for dates entered some other way than the date fields; its text
  no longer quotes measured errors (none can be measured there) but says the drift is unmeasured.
  The historical-eclipse card's year fields accept up to 9999.
- **ΔT that far back** (looked at, not changed; `DeltaT.cs` untouched): both models continue their parabola. At
  9999 BCE ΔT = 127.6 h (SMH 2016/2020) or 125.8 h (Espenak & Meeus), with σ = 28.6 h from Huber's extrapolation
  formula for both; 9501 BCE 116.9 h ± 25.8 h; 8000 BCE 87.8 h ± 18.3 h; 5000 BCE 42.1 h ± 7.1 h. Forward: 5000 CE
  9.1 h ± 3.4 h (SMH) or 9.0 h ± 7.4 h (E&M); 9999 CE 60.2 h ± 20.6 h or 59.5 h ± 53.2 h. The uncertainty stays
  finite and grows smoothly; from about 7000 BCE back it exceeds 12 h, where the notice already says the time of
  day of an eclipse or Moon phase is not known and gives the Moon's place at a clock time as ± 8° to ± 16°. The two
  models' σ differ after 3000 CE by a factor of 2 or more (SMH's own formula against Huber's); left for the
  ΔT work in progress. Positions at a TT instant do not depend on any of this.
- **Tests:** `PlutoDeepTimeTests.ContinuousAcrossSegmentEdges` edge list changed on purpose (the series' ends and
  piece length moved); comments there updated. `DeepTimeDiagnostics` era list follows the new span. Nothing run.

## 2026-12-10: Lunar crescent visibility, month starts and the Lunar Six (Fable round 7)
Code: `AstroTool.Core/Sky/LunarCrescent.cs`, card `AstroTool/Components/Pages/LunarCrescentCard.razor` (one line in
ToolsPage). Compiled only; nothing run in the app, no tests written (rule until 2026-12-11). Numbers below are from a
console harness outside the repo (session scratchpad `lc/work/harness`); papers fetched to `lc/dl`.
- **Sources read (fetched, formulas taken from the text):** Yallop 1997, NAO Technical Note 69 (Utrecht copy,
  webspace.science.uu.nl/~gent0113/islam/downloads/naotn_69.pdf): definitions of ARCL, ARCV, DAZ (geocentric, no
  refraction, DAZ = Sun − Moon), W′ = SD′(1 − cos ARCL), SD = 0.27245π, SD′ = SD(1 + sin h sin π), q (eq. 6.1), the
  class limits of Table 5, best time Ts + 4/9 Lag (eq. 4.1), and his fits of Maunder (3.1), the Indian/Schoch table (3.2)
  and Bruin (3.3–3.4). Odeh 2004, Exp. Astron. 18, 39 (astronomycenter.net/pdf/2006_cri.pdf): V (eq. 2), topocentric
  airless ARCV, topocentric W in arcminutes, zones at 5.65, 2, −0.96, best time as Yallop's. Sachs and Hunger 1988,
  Diaries vol. I, introduction (as reproduced at spirasolaris.ca/SHDiariesA12.pdf): the six intervals, the month names,
  UŠ. Brack-Bernsen, "Babylonian astronomy: observational foundation" (Regensburg epub 58021): the same definitions.
  Brack-Bernsen and Hunger 2002, SCIAMVS 3 (TU 11): the 10 UŠ visibility limit for NA. Brack-Bernsen, "Prediction of
  Days and Pattern of the Babylonian Lunar Six" (fetched): the dating of ME and GE₆ and one month of Huber's computed
  Lunar Six (below).
- **Constants checked against the fetched text (Opus, finishing round 7):** Yallop q polynomial (eq. 6.1: 11.8371,
  6.3226, 0.7319, 0.1018), the class limits +0.216, −0.014, −0.160, −0.232, −0.293 (Table 5), SD = 0.27245 π (3.8),
  SD′ (3.9, h geocentric), W′ (3.10), best time (5 Ts + 4 Tm)/9 (4.1), Maunder (3.1), Indian (3.2), Bruin (3.3–3.4,
  W = 15′(1 − cos ARCL)); Odeh eq. 2 (7.1651, 6.3226, 0.7319, 0.1018) and the zone limits 5.65, 2, −0.96, and V at those
  limits reproduces all 27 entries of Odeh's Table V (ARCV1–3 for W 0.1′–0.9′) to 0.05°; W in arcminutes, ARCV and W
  topocentric and airless (his section 5). TU 11's 10 UŠ is quoted in both Brack-Bernsen papers.
- **From memory, not checked against a source** (Source check 2: all but the VAT 4956 values now sourced): Fotheringham's curve as ARCV > 12.0 − 0.008 DAZ² (shown as rule "F" in
  the table only, not offered for month starts); the "Babylonian rule" of lag ≥ 48 min = 12 UŠ as the modern literature
  quotes it (Bruin 1977, Ilyas); three recorded values of VAT 4956 marked (m) below; Nisannu 1 of Nebuchadnezzar 37 =
  the evening of 22 April 568 BCE.
- **Yallop check.** Eight rows of TN 69 Table 4 (Nos. 86, 159, 274, 266, 270, 71, 72, 75; 1879–1984, latitudes −34° to
  38°): ARCL, ARCV, DAZ agree to 0.1°, age to 0.1 h, lag to 0.1 min, parallax to 0.1′, q to 0.001 (e.g. No. 86 Cape Town
  1913-11-28: q −0.001 both; No. 159: +0.034 both; No. 75: +2.433 against our +2.432). No row of Odeh's Table VI was
  read, so V is checked only as a formula.
- **Schaefer model for the crescent.** `LunarCrescent.Physical` reuses `SchaeferVisibility` (extinction, twilight and
  daylight sky, eye threshold) every 2 minutes from an hour before sunset to moonset. The crescent is taken as one
  source holding all its light: V = −12.73 + 0.026|α| + 4×10⁻⁹α⁴ (Krisciunas and Schaefer 1991 eq. 9, the app's
  moonlight phase law) moved to the day's distance, B−V 0.92. The Swiss Ephemeris heliacal module treats the Moon the
  same way (from memory of swehel.c). Approximated: the crescent is a line some 20′–30′ long and under 1′ wide, and the
  eye does not add light along it perfectly; the phase law is extrapolated past α ≈ 150°; horn shortening near the
  Danjon limit is not modelled; no moonlight in the sky term; V band. Schaefer's own crescent algorithm (QJRAS 29,
  511, 1988) is not published in enough detail to follow (from memory; the paper was not fetched). Measured bias:
  Babylon, 1990–2019, 371 lunations, derived k: margin 0 falls at q ≈ −0.10 (62 % of twilights with −0.10 < q ≤ −0.05
  pass, 36 % with −0.16 < q ≤ −0.10, 6 % with −0.232 < q ≤ −0.16, none below, 92 % with −0.014 < q ≤ 0.05, all above),
  i.e. about a magnitude generous against Yallop's A–B limit. First evening the same as Yallop A–B in 347 lunations,
  earlier in 23, later in 1. No constant was tuned to close the gap; the card says so. At 65° N the model is far
  stricter than Yallop for thick crescents low in bright summer twilight (same 36, later 11 of 47); neither is
  calibrated there.
- **How the rules differ** (same 371 lunations, first evening against Yallop A–B): Yallop A–C earlier 41; Odeh A later
  47; Odeh A–B earlier 40; lag ≥ 48 min later 33, earlier 2; lag ≥ 40 min earlier 30, later 12; Indian later 4; Maunder
  later 8.
- **Lunar Six conventions.** Definitions as Sachs–Hunger. Risings and settings: topocentric Moon, the upper limbs of
  Sun and Moon on the apparent horizon (first and last gleam) by default, centres as an option; refraction by the
  inverse of Bennett's formula (`Archaeo.RefractionForTrue`) at the site's pressure and a temperature the user can
  set; the measured skyline if chosen (first appearance, last disappearance); no dip. None of the fetched papers states
  the limb convention of Huber's or Moshier's programs, so the default is our choice; the record of VAT 4956 XII 12
  below fits upper limbs (with centres that morning is still ŠÚ). NA and KUR hardly depend on it (0.03 UŠ); ŠÚ, na,
  ME and GE₆ move by about 0.65 UŠ, and the day of the change-over moves when an interval is under that.
  Day 1 begins at the sunset of first visibility by the rule chosen. ŠÚ, na and KUR take the day of their morning;
  ME and GE₆ the day that begins at their sunset, so they fall on consecutive days. (Round 7 first gave ME the day
  ending at its sunset, a day early: the Goal-Year text SE 194 writes "the 15th ME … the 16th GE₆", and Brack-Bernsen's
  note 10 says ME, measured at the end of day 12, is recorded under day 13. Fixed before merge.)
- **Lunar Six against Huber's computed values.** Brack-Bernsen quotes one month of Huber's Creslong.dat: GN 10767
  (= GN 8537, SE 1 month I, plus 10 Saros), month IV, begun on "day 30" (month III 29 days) with NAN 12.8, month IV
  30 days, ŠÚ 13.1 on day 12, na 2.2 day 13, ME 8.0 day 13, GE₆ 1.3 day 14. Ours (Babylon, Yallop A–B, conjunction
  18 July 131 BCE 03:54 UT, first sunset 19 July): month III 29 days, NAN 12.8, month 30 days, ŠÚ 13.3 d12, na 2.0
  d13, ME 7.9 d13, GE₆ 1.4 d14 with upper limbs (every day and both lengths agree, values within 0.2 UŠ); with centres
  ŠÚ 14.0, na 1.3, ME 7.2, GE₆ 2.0 (0.7 UŠ off), so Huber's convention behaves like upper limbs. ΔT ± σ (103 s): ± 0.1.
  This is the only computed month found in the fetched papers (Huber and Steele 2007, SCIAMVS 8, not found online).
- **Goal-Year text SE 194 (Hunger 2006, p. 271, quoted by Brack-Bernsen):** year SE 176 month I: ŠÚ 14th 4°10′, ME 15th
  3°20′, na 15th 4° (measured), GE₆ 16th 10°40′ (others predicted, "I did not watch"), NAN 21°, month before 30 days.
  Ours for the month begun 17 March 136 BCE: ŠÚ d14 4.1, na d15 2.2, ME d15 6.0, GE₆ d16 7.7 (ME + GE₆ 13.7 against
  14.0): the four days agree. NAN comes out 11.0 (q −0.011, borderline) and the month before 29 days, against the text's
  21° and 30: not explained (the text's NAN is a Babylonian prediction); a weak check of days only. (Round 10: this was the wrong month, XII₂ SE 175; see "Goal-Year Moon sections" at the top.)
- **Lunar Six against records.** Also checked against recorded values of the diary VAT 4956
  (568/567 BCE), Babylon 32.55° N 44.42° E, Yallop A–B, upper limbs, level horizon, 1010 hPa, 10 °C.
  Recorded → computed: XI 1 NA 14°30′ → 17.15 UŠ; XII 12 na 1°30′ → 0.57 UŠ on day 12 (both records read in the fetched
  Sachs–Hunger text); I 14 na 4° (m) → 3.76 on day 14; III 1 NA 20° (m) → 22.82; III 15 na 7°30′ (m) → 8.25 on day 15.
  Every day number agrees; Nisannu 1 comes out on the evening of 22 April 568 BCE; differences 0.2–0.9 UŠ at full moon
  and 2.7–2.8 UŠ for NA (a thin crescent is lost in the haze before it sets). This checks the definitions and the day
  count, not the last tenth of a UŠ. ΔT ± σ (157 s) changes these by ± 0.03 UŠ.
- **ΔT.** Where the cautious σ is 30 s or more each lunation is repeated at ΔT − σ and ΔT + σ
  (`DeltaT.ShiftOnThisThread`): the table shows q at both, the month list says when the first evening moves, the
  Lunar Six table gives the spread or "another day". At 2000 BCE (σ 62 min, Moon ± 0.53°) 1 month start in 26 moved.
- **Month names.** Nisannu = the first month beginning on or after the spring equinox (within a month of it); months
  of a year whose Nisannu lies before the list stay unnamed (the card searches 400 days back to avoid that); a 13th
  month is marked, not assigned to VI₂ or XII₂. The actual intercalations (Parker and Dubberstein) are not in the app.
- **29 or 30 days.** With the box ticked a month start is pulled to 30 days (or pushed to 29) after the one before, as
  the Babylonian calendar did when the crescent was missed; such rows are marked.
- **Speed (PC):** 6 ms per lunation today, 14 ms at 500 BCE and 22 ms at 2000 BCE (three ΔT values); 1,300 months
  (the card's limit) 8–29 s, off the UI thread with progress and Cancel. Lunar Six of one month 25–155 ms.
- **Left:** the dip for a raised observer (the walls of Babylon); Parker–Dubberstein intercalations; a line-source
  threshold for the crescent (Blackwell 1946 / Crumey 2014) in place of the whole-light approximation; Lunar Six
  against more of Huber's or Huber–Steele's tables when a copy is at hand; a row of Odeh's table; the rules' sunset is the almanac one
  even where a skyline is set.

## 2026-12-11: Tier 3 phone checks (night run, 1.18.0)
- **Measured on the S24 Ultra:** long Tools runs take 1.5–2.5× the PC time (crescent 1300 months 12.9 s, eclipses
  500 years 12.7 s, Saros 300 years 16.4 s), all off the UI thread with progress; no cap change needed. Default kept
  for the queued owner question on the eclipse tool: the 500-year cap stays on the phone.
- **Grid culling:** with an RA/Dec grid the `lines` phase still costs +1.7 ms while panning at 110° (target was within
  0.3 ms); frames stay at p50 4.4 ms, so it is left open as a speed item rather than treated as a regression.
- **Method:** the release WebView cannot be debugged, so phone checks drive the app with `adb input` and time cards
  from polled screenshots (scripts kept out of the repo; resolution about ±0.5 s). Checks that need the phone moved,
  upright, offline or the owner's clipboard are marked [needs owner] in TESTS-DEFERRED.

## 2026-12-18: Export events to calendar (.ics)
- **Where.** A collapsible card on the Events page, under Alerts: the events belong with the Events list, and the
  card shares the alert card's look. Core: `AstroTool.Core/Sky/SiteEventCalendar.cs` (what and when),
  `AstroTool.Core/Services/IcsCalendar.cs` (RFC 5545 text). The file is `astrotool-export-site-events.ics`
  (`text/calendar`) in the app cache, through the share sheet on Android and named in place on Windows.
- **Range.** From today to 10 years ahead, checked against the real clock (not the sky's simulated time): this is for
  real visits. Past starts, BCE dates and longer ranges are refused with a note pointing to the Time panel and the
  Tools cards. Default: today to 12 months ahead.
- **Rise and set.** First and last gleam of the upper limb (topocentric, the Sun's and the Moon's real semi-diameters),
  refraction by `Archaeo.RefractionForTrue` (1010 hPa, 10 °C), against the skyline's apparent altitude at the body's
  azimuth, 0° with no skyline. One method for level and profiled horizons; on a level horizon it agrees with the
  engine's almanac search within 30 s and with USNO to the minute (Callanish, 21 June 2027: 03:21 and 21:36 UT).
  Found by 4-minute sampling and bisection to 0.5 s; a ridge crossed within 4 minutes can be missed. On a jagged
  skyline the first rising and the last setting of the local day are taken. Where the skyline states a ±, the event is
  found again with the skyline moved by ± that much and half the spread is given in time and azimuth.
- **Season days.** The local calendar day (site's zone) holding the Sun's apparent longitude 0°/90°/180°/270°, and
  45°/135°/225°/315° for the cross-quarters (halfway in longitude, as the Time panel jumps; said in the text).
- **Lunar extremes.** Moonrise and moonset nearest each monthly extreme (`LunarExtremes.Find`). "Near standstills" =
  within ± 1.5 years of a major (Ω = 0°) or minor (Ω = 180°) standstill by the mean node (Meeus 1998 eq. 47.7): the
  extremes are then within about 0.64° of the standstill's. The engine's true-node standstill (TimeJumps) lies within a
  few months of the mean-node epoch (tested). From 2026-12 the next season is the minor standstill of mid-2034 (late 2032 to
  late 2035), so the default exports no lunar extremes for the next year and says so; "every month" is the choice now.
- **Eclipses.** Lunar and local solar eclipses from Astronomy Engine, kept when the body's upper limb is above the
  skyline at some 2-minute sample of the umbral (lunar) or partial (solar) phase; DTSTART–DTEND span the whole eclipse
  (penumbral for lunar), the description lists every contact with local time, altitude and "below the skyline".
- **Heliacal risings.** `TimeJumps.HeliacalRising` (classical arcus visionis, default for the star's magnitude, level
  horizon) repeated year by year; 17 suggested bright stars, none ticked by default (the slowest choice).
- **Twilight and visit dates.** Twilight (civil, nautical, astronomical: Sun's centre 6°/12°/18° down, geometric, level)
  on the season days and on typed visit dates; a visit date also gets sunrise, sunset, moonrise and moonset. A visit date
  that is a season day is not doubled.
- **UIDs.** `{event}-{local date yyyymmdd}-{site}@astrotool`; site = the saved site's id, or the coordinates to 4
  decimals for an unsaved place (`n58p1975-w6p7449`). The same site, event and day give the same UID on every export,
  so a calendar updates instead of copying. SEQUENCE = whole minutes since 2026-01-01 UTC at export, so a re-export
  outranks the earlier copy in calendars that compare sequences.
- **Times.** DTSTART/DTEND in UTC ("Z"); the engine's UT is within 0.9 s of UTC, said in each description with ΔT and
  its σ and model. TRANSP:TRANSPARENT (sky events do not block the day). An instant has no DTEND. Optional display
  alarm (at the time, 15 min, 1 h, 1 day before); default none.

## 2026-12-18: Parapegma (Tools card, near-miss from the feature-gap survey)
- **Phases and model:** the four visible phases (morning rising, evening rising, morning setting, evening setting) by
  the classical arcus visionis, the same definition as Tools › Heliacal rising (star at true altitude 0°, Sun's centre
  without refraction): rising crossings are "seen" when the Sun is at least AV down; morning rising = first seen rising
  after unseen ones with the Sun in the east, evening rising = last seen rising with the Sun in the west; settings
  likewise. The morning rising agrees with `Heliacal.Find` to the day (Sirius, Memphis, 2000 BCE: 18 July).
- **AV for the phases opposite the Sun:** 4° smaller by default (evening rising, morning setting), after P. V.
  Neugebauer 1925, Tafel 28 (11° against 7° for a first-magnitude star, as quoted by Hannah 2018); adjustable, 0 = one
  value. The main AV stays the app's by-magnitude default (11.5° + 1.1° V) plus an offset.
- **Comparison data:** only values read in a citable source are bundled: Euktemon's entries in Geminus's parapegma from
  the Pleiades' to the Dog's morning rising, with Hannah's Julian equivalents and his computed dates (R. Hannah,
  arXiv:1801.05851, 2018; Athens, 430 BCE, Neugebauer's method). Fed Hannah's Sun depressions, the engine lands within
  2 days of all ten of his computed dates (test). No Ptolemy *Phaseis* table: no edition was at hand; a paste box takes
  any dates (sign day, days from the solstice or Julian date). Δ is counted from the June solstice so it is
  epoch-robust; Julian Δ is meaningful only near the source's epoch.
- **Dating:** year from the June solstice (Cancer 1, as Geminus begins); sign day by the Sun's true longitude, day 1 =
  the local day of the ingress (Geminus counts Kallippos's schematic signs, so his day numbers may differ by a day or
  two); local mean time; Egyptian civil date by the Calendars code (the *Phaseis* uses the fixed Alexandrian year, not
  given).
- **Spread:** AV ±1° from the same daily track (no recompute); ΔT ±σ (cautious σ) recomputed only for 13 days around
  each phase: 20 stars at Athens take 3.4 s plain and 3.8 s with the spread on the loaded PC. At 430 BCE ΔT
  moves no phase.
- **Physical model:** optional check of morning risings and evening settings with `HeliacalPhysical` (k editable,
  default 0.25); not for the two opposite phases, which its twilight-only search skips by design.
- **Stars:** 20, one catalogue star per group (η Tau for the Pleiades, Aldebaran for the Hyades, γ Ori for Orion's
  shoulder, κ Ori for "all of Orion", β Del for the Dolphin…), as Hannah chooses where he gives a choice.

## 2026-12-18: Where visible (latitude bands of a star at an epoch)
- **What.** For a star (catalogue, or a Tycho-2 faint star the sky view has handed over) or a deep-sky object at any epoch
  from 13,000 BCE to 12,999 CE: the latitudes where it never rises, rises but stays low, rises well, is circumpolar, and
  passes within ±1° (settable) of the zenith. The Sun, Moon and planets are refused (no fixed place). Same question as
  Stellarium 26.3's Object Visibility plugin, answered by latitude: the bands do not depend on longitude.
  Core `AstroTool.Core/Sky/WhereVisible.cs`; card `WhereVisibleCard.razor` on the Tools page (under Close approaches) and on
  its own page `/where-visible?id=…`, opened by a "Where visible…" button in the details sheet of a star or deep-sky object.
- **Declination.** Apparent declination of date from `SkyEngine.StarProjector` (the sky view's own path: space motion,
  Vondrák–Capitaine–Wallace 2011 precession, nutation, annual aberration) at 1 July 0h UT of the year; its range over
  the year (12 monthly samples, up to about 0.01°) is given in the method text. The epoch-crossing search uses the mean
  declination of date (no nutation or aberration, under 30″) for speed. Checked: J2000 boundaries = ±(90° − |δ|) for six
  stars against SIMBAD declinations; the deep-time declination against the IAU 1976 (Lieske) angles, within 0.3′ at
  3000 BCE; Canopus at Rhodes and Alexandria about 100 BCE against Posidonius (grazing at Rhodes, about 6° at
  Alexandria: his 7.5° is a round figure); Arcturus and Sirius as the zenith stars of Hawaiʻi and Tahiti.
- **Altitudes.** "Rises" = apparent altitude 0° at upper culmination on a level horizon; "rises well" = 1° (settable),
  or "by magnitude": the lowest altitude at which the object is seen in a dark moonless sky by the Schaefer model the
  physical heliacal tool uses (extinction derived for the site's height and latitude, averaged over four seasons, 40 %
  humidity, or a typed k; the default eye). Circumpolar = lower culmination at or above the rising altitude. Apparent
  altitudes go to geometric with Bennett's refraction (1010 hPa, 10 °C; 34.5′ at the horizon), the same formula as the
  rest of the archaeo tools, so every horizon boundary sits about 0.57° beyond the textbook 90° − |δ|. The text says
  horizon refraction varies by about ±0.15° night to night (Schaefer and Liller 1990), so no boundary is sharper.
- **Crossings.** For a chosen latitude (this site by default, or a saved site, or typed): the years in 13,000 BCE –
  12,999 CE at which the object first or last rises (and rises well) there, sampled every 20 years and bisected to
  0.1 year, each with the years per 0.1° of refraction, horizon or declination (Acrux at Stonehenge's latitude: lost
  about 2617 BCE (epoch −2615.3), 24 years per 0.1°).
- **Skyline.** At the current site with a horizon profile: the best clearance above the skyline along the whole diurnal
  path (hour angle every 0.25°), since a notch can show a star the culmination direction hides.
- **No world map.** The bands are latitude-only, so a map adds context, not information; Natural Earth coastlines at a
  usable size would add a few hundred KB to the APK and a second drawing path. Left out; the strip marks this site and up
  to five saved sites instead.

## 2026-12-18: Names in other cultures (star details section and Tools card, near-miss from the feature-gap survey)
- **Only reusable sources.** Bundled: Stellarium sky cultures whose own `description.md` says CC BY-SA 4.0 (Chinese,
  Song-dynasty Chinese, Indian Vedic, Hawaiian star lines, Māori, Samoan, Tongan, Tahitian Ruanui, Anutan, Vanuatu
  Netwar, Boorong, Mongolian, Seri, Russian Siberian) or CC BY 4.0 (`indian_nakshatras`, `norse_edda`), read at
  commit c13f4e1; the IAU WGSN's "Origin" and "Language" columns (exopla.net, retrieved 2026-12-18; the WGSN states
  its texts are "CC BY normally", the names free to use); the app's own MUL.APIN (CC BY-SA 3.0) and decan (CC BY 4.0)
  identifications. Left out: BY-ND, NC and GPL sky cultures (licence), Ojibwe and Lakota (withdrawn), the Hawaiian Star
  Compass (needs Nainoa Thompson's permission). Every input is pinned by SHA-256 in
  `scripts/skycultures/build_star_names.py`, which also checks each culture's licence line before use.
- **Two files by licence.** `Data/StarNames/star-names-cc-by-sa.csv` holds every share-alike row (with
  `LICENSE-CC-BY-SA.md`; its MUL.APIN rows stay CC BY-SA 3.0 like `data/mulapin.json`), `star-names-cc-by.csv` the
  rest, so that the share-alike terms reach no other file. Licence and source per row.
- **Size.** About 560 rows: names of stars to V 3.5, but V 2.0 for traditional Chinese and 2.5 for Song-dynasty Chinese
  and the IAU origins (the Chinese sets name thousands of faint stars); asterisms of at most 8 stars (nakshatras,
  Norse Edda, MUL.APIN, decans) attached to all their stars and marked "group of N". Japanese (mostly the Chinese names),
  `norse` ("incomplete", one web source) and the constellation-only BY-SA cultures (Tibetan, Sami, Tikuna, Tukano) are
  left out to keep it small.
- **Certainty.** The source's own label where it has one: firm / probable / uncertain for MUL.APIN and decans, the Norse
  Edda culture's own "not always certain (in some cases even speculative)", else "as given by <source>" (neither
  Stellarium nor the WGSN has a per-name certainty). "Evidence" is Stellarium's class for the culture (traditional,
  ethnographic, historical, single) or ours for the app's tables. The nakshatra rows carry the description's own
  remarks (Vishakha: only α, β Lib certain; Mula: stars or dark clouds; …).
- **Mapping.** Name = transliteration or pronunciation if the source gives one, else the native form when it is in Latin
  letters; native script kept apart; meaning = the source's English when it differs from the name. When only an
  "english" field is given, it is the name (Boorong). Anutan gives a name and its translation as two entries: joined.
  Song-dynasty stars named only "determinative star" (距星) get their asterism's name with that role; stars that also
  have a name get a note. Ruanui's codes of a modern alphanumeric nomenclature (Prokop: "A2a", "A7/9") are
  catalogue labels, not names: left out. Text is NFC-normalised (Greek oxia and tonos compare equal).
- **IAU origins.** Only the first sentence of the WGSN's "Origin" text (shortened, marked so): the texts are long and
  lean on Kunitzsch & Smart 2006, which the row cites; a native-script form only for languages not written in Latin
  letters, and never a lone Bayer letter. No meaning is extracted automatically (tried: quoted phrases gave wrong
  meanings for Uridim and Sargas).
- **UI.** The object sheet folds the list (Sirius has 18 names): culture · name (native) · "meaning" · certainty tag;
  a tap opens refers-to, the group's stars, certainty, evidence, region and period, note, source and licence. Tools ›
  Star names across cultures: star picker (stars with names, brightest first, with counts; "All stars"), culture
  filter, default Sirius. Both show the note that the list is partial and that communities restrict knowledge.
- **Credits.** Settings › Data and accuracy names every Stellarium culture id with its authors, the IAU WGSN and both
  files' licences; `StarNamesTests` checks that every licence and culture id used is there.

## 2026-12-18: Full backup (Settings › Backup)
- **Why.** The field log exists only on the phone; a lost phone is a lost season (gap report §6 question 8, default:
  file export plus an "export everything" backup, import only adds). Core `AstroTool.Core/Services/Backup.cs`,
  `BackupWriter.cs`, `BackupReader.cs`, `BackupRestore.cs` (tests: BackupTests); app `AstroTool/Services/BackupService.cs`,
  card `AstroTool/Components/Pages/BackupCard.razor` in Settings under Observer.
- **The file.** `astrotool-export-backup-YYYY-MM-DD.zip` in the app's cache, through `ExportFiles.WriteStream` (so the
  name keeps the one export prefix rather than the `astrotool-backup-` the brief named), read back and checked, then
  offered through the share sheet (Windows: named in place, Show in folder). Inside: `manifest.json` (written last:
  format `astrotool-backup` version 1, app version, time, device model and OS, counts, every other member's size and
  SHA-256, photos named in the data but missing, notes), `data/measurements.v1.json`, `data/surveysets.v1.json`,
  `data/photoorphans.v1.json` exactly as stored, `data/sites.v1.json`, `data/settings.json` (every other setting with
  its kind: string, bool, int or double, values as invariant text), `photos/…` (stored, not deflated), and for use
  without the app `readable/field-data.csv` and `readable/field-data.geojson` (with the photo columns), plus a README.
  Streamed: each photo is read once into the ZIP. Refused above 1024 MB (a field season at 2048 px is far below; the
  share sheet and cloud apps cope with that) with a message pointing to the per-set ZIP exports.
- **What is covered** (every place the app keeps the user's data, found by grepping Preferences, SkySettings.Load/Store
  and the app data folder; `BackupKeys.Settings` holds the list and a test scans the source for keys it lacks):
  field log `measurements.v1`, survey sets `surveysets.v1`, kept photos of deleted sightlines `photoorphans.v1`;
  photos (`<AppData>/photos/`, own names only); saved sites with their horizons and sources (`<AppData>/sites.v1.json`);
  `sky.options.v1` (layers, display, my lines = UserLines, instruments and field of view, cultural lists, Perf, Targets),
  `sky.defaults.v2`, `deltat.model.v1`; the single saved site of earlier versions `observer.location.v1`; alerts
  `alerts.v1`; instrument reductions `instrument.session`; sightline panel memory `sightline.methodKind`, `.instrument`,
  `.northType`, `.readingDate`, `.declSource`, `.statedDecl`, `.statedDeclErr`, `.utmZone`; live sky and sensor
  corrections `camera.scale`, `sensor.headingCorrection`, `.altitudeCorrection`, `.rollCorrection`,
  `.headingCorrectionOrigin`, `.tiltCorrectionOrigin`, `.liveMode`, `.startLive`, `.cameraOn`, `.calibration`,
  `.headingSource`; screen `screen.orientation`, `screen.fullscreen`, `screen.tapsky`, `screen.dim`, `ui.night`; and the
  horizons saved per position for places that are not saved sites, `horizon.v1.<lat>,<lon>` and
  `horizonsrc.horizon.v1.<lat>,<lon>` (found by listing the platform's settings: Android's default shared preferences,
  which MAUI uses; on Windows MAUI's `Settings/preferences.dat` beside the data folder; plus every saved site's position
  and the current place in case listing fails). The Calendars card keeps no saved choices (component state only).
- **Not covered, on purpose.** Caches (`Cache/looks`, `survey`, `terrarium`), logs (perf.log, the app log), Android's
  alarm list for alerts (`astrotool.alerts`: `alerts.scheduledCount`, `alerts.pending.v1`, made again from `alerts.v1`),
  the web view's copy of night mode (localStorage `astro.night`), SiteStore's own `.bak`/`.tmp`/`.unreadable-*` files,
  the safety copies themselves (`<AppData>/backups`), restore staging, and `backup.last.v1` (this phone's own note).
  Nothing secret is kept by the app, so nothing had to be left out for that reason.
- **Reading a backup.** Refused, with nothing kept, when: not a ZIP or damaged; no manifest, another format or a newer
  version; a member the manifest names is missing, doubled, larger or smaller than stated, or fails its SHA-256; a path
  the format does not use (only the fixed data paths and `photos/<own photo name>`); data that does not read as the app's
  types. Files the manifest does not name are listed in the preview and never read. Settings with unknown keys or values
  that do not read as their kind are left out and listed.
- **Add (default).** Only what is missing is added; nothing on the phone is changed or removed. Matching: sightlines by
  the same sighting (FieldData.SameSighting; they have no id), survey sets and sites by id (sites also by name and place),
  photos by name with their SHA-256 compared (a different picture of the same name: the phone's kept, reported), my
  lines by kind, value, place and label, instruments by name, settings by key. Allowed additions to existing things:
  a sightline already here gains photo records it lacks; the survey-set list, site list and sky options' lines and
  instruments gain entries. A sightline whose survey set is closed on the phone is added outside the set (reported). The
  active survey set and current site change only if the phone has none. Add is refused when the phone's own field log
  does not read (adding would write over it); Replace still works then.
- **Replace everything.** Only after choosing it and a second "Yes, replace everything". First a safety copy of the
  phone's data, with photos, goes to `<AppData>/backups/astrotool-export-before-restore-<stamp>.zip` and is read back
  and checked; if that fails nothing is changed. Then the field log, survey sets, kept-photo list, sites and every
  setting become the backup's (settings it lacks are reset to the default). Photos are never deleted: the phone's photos
  the backup lacks stay and are listed as kept photos; a phone photo of the same name but other content is replaced
  (it is in the checked safety copy). The card says where the safety copy is and offers to share it (app storage goes
  with an uninstall). Add also writes a safety copy first, without photos (Add changes no photo).
- **Never half-applied.** Commit plans again against the phone as it is then, then copies photos in (to a temporary
  name, checked against its SHA-256, moved without overwriting), writes the site list, then the settings (kept photos,
  then survey sets, then the log, then the rest); every step pushes its undo, and any failure undoes them all in reverse
  and says so. A crash in the middle of a commit cannot be undone that way: the safety copy is the way back.
- **After a restore** the services that hold data in memory read it again: MeasurementStore.Reload (new, additive),
  sky options copied into the live object, LocationService.Restore (the current site and horizon), alerts re-read and
  rescheduled; after Replace also ΔT model, night mode, dimmer and screen settings. SiteStore gained Snapshot and
  ReplaceAll.
- **Last backup.** `backup.last.v1` notes when, the counts and each sightline's key; Settings shows the date and, when
  sightlines were recorded or imported since, how many are not in it. "Written" means written, checked and offered to the
  share sheet: the app cannot know where she saved it.

## 2026-12-18: Review fixes (docs/research/review-2026-12-18.md)
- **#1 A new horizon base keeps every measured source.** `HorizonProfile.WithBase` skipped layer 0, so a survey entered at
  a site with no horizon yet (it becomes the base) was dropped by the next terrain skyline or import. Now every measured
  layer is kept on top; a measured base, which `FromLayers` widened to the whole circle, gets back the arc its points span
  (`HorizonLayer.SpanOf`), or stays all round when its points go all round (the message then says it still covers the
  new skyline everywhere). The terrain and import messages name each kept source and its range
  (`HorizonSources.KeptText`). Second safety beyond `sites.v1.json.bak` (which the next site save rotates away):
  `LocationService.SetHorizon` copies a profile that held measured points the new one lacks
  (`HorizonSources.MeasuredLost`: same label and points) to `set-aside/horizon-<place>-<UTC stamp>.txt` in the app
  data folder before replacing it (also on removing a measured source and on "flat horizon"); the file is the storage
  text with one comment line, so pasting it back into Settings › Horizon profile restores the sources. New files never
  overwrite (`SetAside.Write`, FileMode.CreateNew); the app never deletes them.
- **#2 Methods paragraph: the phone ± as recorded.** The fixed "±1.0° after a compass correction, ±2.0° without one"
  sentence is gone (it contradicted the recorded ± since the compass trust pack). For compass readings the paragraph now
  gives the range of azimuth ± recorded and describes the live heading model with the model's own constants
  (`HeadingQualityModel`: phone accuracy or status ±5/10/20/30°, field-check widening, WMM declination σ in quadrature,
  calibration sight ± with a 25 %→100 % share over 120 min, staleness 12 h / 1 km / 5 %). Rows from versions before 1.23.0
  (`MethodsParagraph.LiveHeadingSigmaSince`) are said to carry that version's fixed figure, and rows without a version are
  said to be unknown, rather than guessed. Gyro readings get their recorded range after the existing drift-model
  sentence; the phone altitude ± is given as the recorded range and called a working figure.
- **#3 Instrument targets read off the profile.** A target with no vertical reading now takes the profile's altitude and
  the ± of the source in force at its true azimuth (`HorizonProfile.At`), rounded up to 0.001° as the Sightline panel
  does, and its note is `FromProfileNote: <source>`, so the methods paragraph counts it and names the source
  (`InstrumentReduction.AltitudeFromProfile`). A source that states no ± still gets the old 0.2°, and the note says
  "± not stated there; 0.2° assumed". "Save to log" refuses a second save of the same target from the same set-up (an
  earlier Sun-sight-reduced sightline with `FieldData.SameSighting`): an identical one is "already in the log"; one with a
  changed altitude or ± asks her to delete or edit the earlier row first, so no two rows share time and azimuth (which the
  import merge would also treat as one).
- **#4 Tilt origin only when the tilt changes.** `SensorService.SetCorrections` relabelled the tilt/roll origin on every
  call, so a compass sight below 3° (which hands the current tilt back) took the credit for a horizon-match tilt. Now the
  origin changes only when the tilt or roll value changes, or both become zero (`SkyCalibration.TiltOriginChanges`),
  as the gyro branch of `ApplySight` already did by calling it only when `TiltUsed`.
- **#5 GPS takes a saved site only when standing at it.** The old rule switched to any saved site within
  max(30 m, the fix's accuracy), so an outlier stone 20 m from the main one could never get its own position, and a
  network fix (±hundreds of metres) took whatever site was near. Now (`SavedSites.MatchGps`): within 15 m, or the fix's
  accuracy when that is smaller, switch to the site as before; within 150 m (or the accuracy when larger) but not at it,
  Settings › Observer asks "Use <site>" / "Add a new site here" (`LocationService.PendingGps`, `ResolveGps`); further off,
  add a new site. The question is dropped when another site is chosen. The first-run GPS on a phone (no sites yet) never
  asks. The 15 m figure matches `SavedSites.SamePlaceM`.
- **#6 The field log, survey sets and kept-photo list are guarded like the site file.** They loaded through
  `SkySettings.Load`, which returned null on any error, so the store started empty and the next sightline overwrote the
  saved log; `Store` swallowed save errors. Now each goes through `GuardedJson<T>` (Core): a value that does not
  deserialize (or is `null`) is first copied, byte for byte, to `set-aside/<key>-unreadable-<UTC stamp>.json` in the app
  data folder (new file, never overwritten), then the previous good copy (`<key>.prev`) is used if it reads; if the copy
  cannot be written, saving that value is refused so it stays as it is. Every successful save first writes the value it
  replaces to `<key>.prev` (only a value known to read). Load notes and the last save error are shown at the top of the
  Tools › Field log card (`MeasurementStore.Notices`, `SaveError`), and logged. Deleting a sightline with photos keeps it
  when the kept-photo list cannot be saved. Same keys and JSON as before, so older builds read the data unchanged; the
  `.prev` keys are new and ignored by them.
- **#7 Site-file problems shown in Settings.** `SiteStore.LoadProblems` (the set-aside and backup notes of
  `LoadNotes`; a migration is news, not a problem) are shown as warnings at the top of Settings › Saved sites, not only in
  the app log.
- **#8 Gyro σ capped; no recording when it has drifted.** The gyro σ grew without bound (3 h at 1°/min is 180°), so
  a late sightline could hold an azimuth ± the import check rejected. Now `GyroHeading.Estimate` caps the σ shown and
  recorded at 180° (`MaxSigmaDeg`); above ±25° (`MaxRecordSigmaDeg`, about 25 min after an anchor at the assumed drift)
  the chip says "re-anchor" and Record refuses with a message to re-anchor (`RecordRefusal`). The compass σ is not
  refused (its model stays under about 130°). `FieldData.Check` no longer rejects an azimuth ± over 180° (it means the
  direction is unknown), so rows recorded before the cap still import, and the field-log editor lets their note be
  edited without touching that ±.
- **#9 "Use view centre" says what it copied.** In the live sky (`SightlinePanel.Live`, Home's `_ar`) it now copies the
  phone's reading as the Record button does (`Sensors.Azimuth/Altitude`, so in the table and overhead charts too), sets
  the azimuth ± to the live heading σ (rounded up to 0.01°) and the altitude ± by the phone method, keeps the time it
  was read, and saves with `SightlineMethodCapture.Phone` (compass, Sun-calibrated or gyro kind) and source "phone sensor,
  view centre". It refuses, like Record, when the gyro is not anchored or has drifted past ±25°. In the chart panned by
  hand there is no matching kind, so it saves kind Other with instrument `SightlineMethods.ChartViewCentre` ("the sky
  chart's view centre, set by hand: not a measurement"); the values copied are as before. Either label holds only while
  the azimuth is left as copied, the north is true and the altitude is as copied or taken from the horizon profile (its
  note then says so); typing over the azimuth or altitude gives the remembered typed kind.
  The panel opens on the view centre, so opening it does the same (unless a magnetic or grid north is selected).

## 2026-12-18: Home-screen widget (Android, feature survey "field-live-platform" item 6)
- **Why.** PhotoPills sets the bar with fully offline widgets (twilight, Moon rise/set/phase, plans); an archaeoastronomer
  in the field wants today's skyline sunrise and the next alignment day without opening the app. Core
  `AstroTool.Core/Sky/WidgetSnapshot.cs` (tests: WidgetSnapshotTests), app `AstroTool/Platforms/Android/SkyWidgets.cs`,
  layouts `Platforms/Android/Resources/layout/sky_widget*.xml`, `xml/sky_widget*_info.xml`.
- **Two widgets.** "AstroTool: sky today" (4 × 2 by default) and "AstroTool: Sun and Moon" (2 × 1). Both are resizable
  and share the drawing: on Android 12+ the launcher picks among three layouts by size (compact two lines under 220 dp
  wide or 95 dp tall; four lines; eight lines from 165 dp tall with the phase name, the next event on two lines and the
  standstill season); on older Android the size the launcher reports picks. Each line shares the height and shrinks its
  text between 15 and 11 sp (API 26+) rather than clip. White on the app's navy (95% opaque so the wallpaper never shows
  through), red #E5483C on black in night vision (`ui.night`); the next of today's times to come is bold amber (light red
  at night). No grey text.
- **What it shows.** Today = the site's local calendar day (its zone, or LMT/LAT/fixed offset as the site says; the phone's
  zone when the site has none), not "the next 24 hours": the owner plans by date, and the times match the Events list and
  the .ics export for that date. Sunrise and sunset over the saved skyline (SiteEventCalendar.Crossings: upper limb,
  refraction for 1010 hPa and 10 °C, as the .ics export) marked "skyline", else on a level horizon with exactly
  EventEngine's searches (upper limb, standard refraction) marked "level"; civil and astronomical twilight by the Sun's
  centre at −6° and −18° (geometric, as EventEngine; never the skyline); moonrise and moonset (same rule as the Sun) in
  time order; the Moon's % lit and phase name (the details sheet's names: principal phases ±6°). "Sun up/down all day" and
  "none" for polar days and nights.
- **Next site event.** The first sunrise still to come on the local day of a solstice, equinox or cross-quarter (Sun at
  apparent longitude 0, 45, … 315°), with its azimuth over the skyline; a season day without a sunrise (polar winter) is
  skipped. Inside a lunar standstill season (± 1.5 years of the mean-node standstill, SiteEventCalendar's definition) the
  moonrise nearest the next monthly extreme competes and wins when sooner (extremes come every 13.7 days, so in a season
  the widget mostly shows those). Outside a season the tall layout names the next season's start ("Minor standstill
  season from Nov 2032").
- **Updates, battery.** One alarm for all widgets: `AlarmManager.Set(Rtc)` (inexact, does not wake the phone; due while
  asleep it fires on waking) 30 s after the next listed time or the next site event or local midnight, whichever is
  first. Also: the refresh arrow; the app (MainLayout) on start, when the site list or current site changes and when night
  vision changes (debounced 1.5 s, explicit broadcast); BootReceiver after a reboot or app update; the phone's
  TIMEZONE_CHANGED and TIME_SET (allowed for manifest receivers on Android 8+). `updatePeriodMillis` is 0. No network.
  After a failure it retries in an hour. No widget placed: nothing is computed and the alarm is cancelled.
- **Safety.** Computed with `goAsync` on a background thread, 8 s limit. Any exception, the limit, or no saved site:
  the widget says "Open AstroTool" (or "Open AstroTool to choose a site") rather than numbers it is not sure of. The site is
  read with the new `SiteStore.ReadCurrent` (the file or its backup, read only: no migration, nothing moved aside, so it
  cannot disturb the app writing the list), else the single saved place of older versions (no skyline). The ΔT model is
  the app's (restored in MauiProgram, which runs before any receiver).
- **Tap.** Opens the app on the sky view: the intent carries `astrotool.openSky`; MainActivity (with CLEAR_TOP |
  SINGLE_TOP, so a running app is brought forward, not started twice) hands it to `LaunchRequest`, and MainLayout
  navigates to /sky unless the sky is already showing (a live-sky URL is left alone).
- **No new settings key**, so nothing for BackupKeys. Windows: nothing (Android-only code under Platforms/Android or
  `#if ANDROID`).
- **Owner questions (defaults applied).** (1) After the evening's last event, show tomorrow's sunrise instead of today's
  until midnight? Default: no, the calendar day, as the Events list. (2) Should the next event include heliacal risings of
  chosen stars or the site's own saved alignments (My lines)? Default: not yet (solstices, equinoxes, cross-quarters and
  standstill extremes only). (3) Wear OS tile or complication? Default: not started.

## 2026-12-18: Altitude graph and ephemeris (Tools card, details sheet "Altitude graph…")
- **What.** Core `AstroTool.Core/Sky/Ephemeris.cs` (EphemerisTarget, EphemerisPoint), `AltitudeGraph.cs` (sampling,
  moments, windows, hour ticks), `EphemerisTable.cs` (rows, CSV); tests AltitudeGraphTests. App
  `Components/Pages/AltitudeGraphCard.razor` (Tools, `#altitude-graph`) and `/altitude-graph?id=…` (from the details
  sheet, for every object it can follow: Sun, Moon, planets, Pluto, Jupiter's four moons, stars, faint stars, deep-sky
  objects, famous pictures' centres).
- **Positions.** Each sample is computed afresh with the sky view's own functions (SkyEngine.Place, PlaceGalileanMoons,
  StarProjector), so any era works and the graph agrees with the sky to the digit. Curve = apparent altitude of the
  centre with Astronomy Engine's normal refraction (Sæmundsson, 1010 hPa, 10 °C; Bennett's inverse below −1°), as drawn.
- **Level rise and set = the almanac convention of the event list**: the upper limb of the Sun and Moon (centre of
  anything else) at geometric −34′ × air density at the site height, bisected to 0.5 s. They agree with EventEngine to
  under a second (tests, 2026 and 2500 BCE). Not "the curve crossing 0°": that would differ from every other rise time in
  the app by up to ~20 s. Transit = hour angle 0 against apparent sidereal time (agrees with EventEngine's culmination).
- **Skyline moments**: the chosen limb (upper by default = first and last gleam; centre or lower limb selectable for the
  Sun and Moon when a skyline is saved) as geometric limb refracted at its own altitude, against the skyline's stored
  (apparent) altitude at the object's azimuth. Agrees with SiteEventCalendar.Crossings (the .ics export and widget, which
  use Bennett) to a few seconds (test). With no skyline no skyline moments are listed (the level rise and set say it).
  The skyline's stated ± becomes a time spread: ± / the rate the limb climbs past the skyline (null when unstated,
  "grazing" when the rate is ~0). In the table a row is "uncertain" when |clearance| ≤ that ±.
- **ΔT per moment.** Each moment is solved again with ΔT + 1σ (cautious σ: the larger of the model's and Huber's) by
  DeltaT.ShiftOnThisThread; the shift is shown when ≥ 1 s. Stars come out ~0 (a star's place at a given UT does not
  depend on ΔT), the Sun seconds, the Moon minutes in deep time. The CSV header explains this rather than giving a
  blanket "times ± σ".
- **Windows.** Night = sunset (AE search from local noon of the date) to the next sunrise; Day = sunrise to sunset of
  the date; 24 h = local noon to noon (keeps a night whole); Custom = a date and time plus hours (0.5 to 9,000). Polar
  day/night fall back to noon-to-noon (or midnight-to-midnight) with a note. Picking the Sun switches Night to Day.
  Graph sampling: about 360 samples on a "nice" step (1 min upward), so a dip shorter than one step can be missed (said in
  the method note). Windows over 4 days are not drawn (the table still covers them).
- **Twilight bands** from the Sun's geometric centre at −6/−12/−18°; "day" while the upper limb is above the level
  horizon by the rise convention. Colours differ in lightness so they survive the red night filter.
- **Table/CSV.** Steps 1 min to 1 day, at most 5,000 rows (stated in the header when cut). Columns: jd_ut, UT and local
  date/time (astronomical years, calendar column J/G), apparent and geometric altitude, azimuth, RA/Dec of date, distance
  (au and km) and lit fraction/phase angle where relevant, the Sun's geometric altitude, skyline altitude and ±, the
  limb's altitude, clearance, above_skyline yes/no/uncertain. Numbers invariant ("." decimals) at 3 decimals of a degree
  (the engine is good to ~1′), RA to 1e-5 h. The header block ("# " lines, as the curvigram and horizon exports) states
  site, window, clock, calendar convention, ΔT model/value/σ, ephemeris and star/deep-sky sources, coordinate frame,
  refraction and atmosphere, rise convention, skyline source and the moments of the graph when it covers the same window.
  Shared through FileTransfer as `astrotool-export-ephemeris.csv`.
- **No new settings key** (nothing for BackupKeys). Choices on the card are not remembered between visits.
- **Owner questions (defaults applied).** (1) Should "rise/set over a level horizon" follow the chosen limb rather than
  the almanac's upper limb? Default: almanac, so the times match the event list. (2) Should the card remember its object,
  window and step? Default: no (the sheet passes the object; the Tools card starts on the Moon). (3) Is a 5,000-row cap
  enough (1-min step = 3.5 days)? Default: yes.

## 2026-12-18: Second review fixes (docs/research/review2-2026-12-18.md)
- **#1 A backup holds what the app holds, and is checked as a restore reads it.** When a stored field-log value did not
  read, the app showed its previous copy but the key kept the bad text, and the backup copied that text, so Restore
  refused the whole file. Two ways were possible: back up the in-memory lists, or have `GuardedJson` write the recovered
  value back after a fallback. The in-memory lists are safer and were chosen: they also cover a Blocked store and a failed
  save (sightlines that exist only on screen), which writing back cannot, and they write nothing to the phone's settings
  while loading. `IBackupStore.HeldText` (the app: `MeasurementStore.HeldJson`, read on the main thread) gives each
  field-log value as held; when the stored text differs and does not read, it goes into the ZIP as its own member
  `unreadable/<key>.txt` (kind `unreadable`), named in the README and in a manifest note. The reader never parses such a
  member, restores everything else and says so in the preview; the text stays in the backup file. A backup written
  before this fix (the unreadable text as `data/measurements.v1.json` with its note) is no longer refused: that member is
  set apart only when the manifest's own note flags it (unflagged damage is still refused), and Replace then keeps the
  phone's own value and its photos. `BackupReader.Verify` now runs the reader's full parse (photos hashed, not
  extracted; `BackupReader.Check`), so "Back up everything" and the safety copy before a restore cannot report success
  for a file Restore would refuse; the backup is also refused if it reads back a different number of sightlines. The
  "last backup" note takes its sightline keys from the file as read back, not from the screen. Backup messages now show
  the manifest's notes.
- **#2 Calibration stays with its device.** `BackupKeys.DeviceBound` names the settings that calibrate one phone's
  sensors: `sensor.headingCorrection`, `.altitudeCorrection`, `.rollCorrection`, `.headingCorrectionOrigin`,
  `.tiltCorrectionOrigin`, `.calibration`, `camera.scale`, and `sensor.headingSource` (compass or gyro, chosen for that
  phone's sensors; gyro anchors are not persisted, so there is nothing else). They are still backed up, but Add and
  Replace set them only when the backup's new `manifest.deviceId` equals this device's; otherwise this device keeps its
  own (Replace neither sets nor removes them) and the preview says "Sensor calibration … left out, because the backup
  was made on another device (…)" or "does not say which device it was made on" (every backup before this fix). The
  model string in `manifest.device` was not used for the match: the likely replacement for a lost phone is the same
  model. The identity is a hash of ANDROID_ID on Android (survives a reinstall, differs on another phone, not copied by
  Android's own app-data backup) and elsewhere a random id under `device.id.v1`, which is never backed up. After a
  restore `SensorService.ReloadCorrections` re-reads the corrections, so the live sky applies what Settings shows at
  once. Remaining gap, not changed here: `android:allowBackup="true"` lets Android's own backup carry all preferences,
  calibration included, to a new phone restored from a Google account.
- **#3 A restore starts the field log afresh, never drops what is only on screen, and moves `.prev` with it.**
  `MeasurementStore.Reload` now makes new `GuardedJson` guards and loads through them: the notices, save error and
  Blocked state from before the restore go (fresh ones are shown), and the next save keeps the restored value as the
  previous copy. A restore (preview and commit, `BackupService.RefuseWhileUnsaved`) is refused while
  `MeasurementStore.UnsavedReason` is set (a failed save, or a value that could not be read or set aside so saving is
  refused), with what to do: Back up everything first (since #1 it holds what is on screen), free space and make a change
  so it saves, or restart; then restore. Refusing was preferred to only relying on the safety copy (which, since #1,
  holds the in-memory items too): with the refusal nothing on screen can vanish silently. `BackupRestore.Commit` now
  writes `<key>.prev` with each field-log key (set to the restored value, or removed with it), undone with it on
  failure, so a later fallback to the previous copy cannot bring back the data from before the restore. Unchanged
  settings are no longer rewritten by a restore.
- **#4 The two-points kind holds only with its points.** The Sightline panel never remembers "Two GNSS or surveyed
  points" as the kind for the next reading (`SightlineMethods.RememberableKind`: an instrument, a map or other; a
  two-points kind remembered by the build before this reads as an instrument). When the azimuth, its ± or the north no
  longer match what the points gave, the points are dropped and the kind goes back to the remembered one, so a reading
  typed afterwards is saved with its own kind. The two-points option shows in the picker only while the points are in
  use (it cannot be picked by hand), and picking another kind drops them. In the field-log editor, changing a row's kind
  away from two points drops its points (`SightlineMethods.WithKind`), so Summary and the CSV no longer list them; the
  option stays there, for correcting a row's kind by hand. The methods paragraph says a row was computed from two points
  by Vincenty's method only when the row carries its points; for rows of that kind without points it says "the two-point
  kind was recorded but the points were not stored, so how its azimuth was obtained is not stated here".
- **#5 Kept copies are backed up and can be reached.** The full backup now holds the files of the set-aside folder
  (replaced horizon surveys, unreadable field-log values) and the saved-site files moved aside as unreadable
  (`sites.v1.json.unreadable-*` beside the site file), byte for byte under `kept/set-aside/` and `kept/sites/`
  (`KeptCopies`, member kind `kept`, counted in `manifest.counts.keptCopies`, named in the README). Only names the app
  writes are taken (ASCII letters, digits, `.-_`; in the site folder only the unreadable copies; never the live
  `sites.v1.json`, a link or a `.tmp`), and the reader refuses any other `kept/` path. Add and Replace alike put a copy
  back only where no file of that name is; a different file of that name stays and the preview says so. Settings ›
  Backup has a "Kept copies…" list of every set-aside file, unreadable site file and safety copy (`backups/`), with what
  each is, its date and size, Share (Windows: copy to the export folder) and on Windows Show in folder. A copy is shared
  through the cache under `astrotool-export-kept-<name>.{txt,json}` (the export kinds gain `txt` and `json`), or as the
  safety copy ZIP it is. Safety copies are listed but not put into backups (each is itself a backup).
- **#6 Sky options and the instrument session are guarded.** `sky.options.v1` (my lines, instruments, layers) and
  `instrument.session` (the typed Sun sights of a set-up in progress) now go through `GuardedJson` as the field log does
  (`SkySettings.Guard`): stored text that does not read is copied to `set-aside/` before anything is saved over it, the
  previous good copy (`<key>.prev`) is used if it reads, a failed save is logged, and if the copy cannot be written
  saving is refused. The sky options' notes show at the top of Settings › Backup (the copy is under Kept copies); the
  instrument card shows its own above its rows. After a restore `SkySettings.Reload` loads through a fresh guard and
  puts the stored options, or the defaults when there are none or they do not read, into the same `Options` object, so
  the options from before the restore can no longer be saved over the restored ones. The backup reader leaves out
  (as "not one this version uses") a `sky.options.v1` or `instrument.session` that is not a JSON object, and a restore
  sets or removes their `.prev` with them (`BackupKeys.Guarded`).
- **#7 The two points as numbers in the CSV.** Ten columns, `point_from_lat_deg`, `point_from_lon_deg`,
  `point_from_err_m`, `point_from_height_m`, `point_from_height_err_m` and the same for `point_to`
  (`SightlineMethods.CsvPointColumns`): WGS84 degrees to 8 decimals, metres, invariant culture, ASCII minus, empty when
  not recorded. They are added after every other column of each CSV the app writes (the field log, the backup's
  readable copy, the bundles with their photo columns and the survey-set CSV with its set columns), so no column
  written before them moves; positional readers keep working and readers by header name (skyscapeR, QGIS, the
  Curvigram list) find them. `point_from` and `point_to` keep their readable descriptions (with the point's label),
  `point_distance_m` and `altitude_from_heights` are unchanged. The app's own field-data import reads GeoJSON/JSON
  (the full saved record), not the CSV, so it needed no change; the Curvigram's CSV reader finds its columns by name
  and was checked by its test.

## 2026-12-18 ΔT uncertainty as areas (W25)

- **What moves.** At a fixed UT the Earth has turned the same amount whatever ΔT is; only TT = UT + ΔT changes, so the
  Moon, Sun and planets move along their paths while the stars and the horizon stay put. Every spread is the engine's
  own place at the same UT with ΔT − σ and + σ (`DeltaT.ShiftOnThisThread`), never a rate × σ (Core `DeltaTSpread`).
  σ is `DeltaT.CautiousSigmaSeconds`, the figure the date notice and the altitude graph use.
- **Sky view.** Layers › "ΔT uncertainty (before 1000 CE)", `SkyOptions.DeltaTArcs`, default on (options saved before it
  load as on; no new Preferences key, it lives in sky.options.v1). Drawn only before 1000 CE (`ShownBeforeYear`) and only
  for bodies whose − σ … + σ spread is at least 0.5′ (`MinDrawnArcmin`): in practice the Moon from a few centuries BCE,
  the Sun and the faster planets in deep time. An arc (3 to 17 samples, more when it is degrees long) rather than an
  ellipse: ΔT moves a body along one line. Drawn as a translucent band as wide as the disc, behind it, with a dotted
  centre line and end dots labelled "ΔT −1σ" / "ΔT +1σ" (the altitude graph's words). The arcs are computed in
  `AstronomyService.BuildFrame` (10 minutes of sky time between recomputations, or on a move or ΔT model change) as
  offsets from the nominal place and moved onto the disc every frame, so they never lag it. ±1σ only, not ±2σ: the
  eclipse tool already shows ±2σ in its table, and a 2σ band would dominate the view in deep time.
- **Details sheet.** Sun, Moon and planets, before 1000 CE: a "ΔT uncertainty" section with ΔT ± σ, the place's spread
  ("… along its path from ΔT −1σ to +1σ", and in disc widths for the Sun and Moon), the next rise and set each with
  "ΔT −1σ: … · ΔT +1σ: …" (same phrase and sign convention as the altitude graph's "ΔT +1σ: +3 min", later positive)
  and the rise/set azimuth range when it spans 0.05° or more, and a "Why" row. The altitude graph's wording was left as
  it was (it already says how far a moment moves if ΔT is σ larger); a test checks that the sheet's moonrise shift equals
  the graph's to 10 s. The rise and set under ± σ are searched from an hour (or 2σ) before the nominal one.
- **Eclipse band.** Historical eclipses card, central solar eclipses: "Path on a parallel with ΔT ± σ" under the sketch.
  Core `HistoricalEclipses.PathAtLatitude` finds where the path crosses a parallel at nominal ΔT with the sketch's own
  geometry (axis crossings of the parallel bisected in time, plus a 0.1° scan along it for a path whose edge reaches it
  but whose axis does not; each widened to the umbra/antumbra limits, 0.2 km). ΔT + δ moves it east by
  `RotationDegPerSecond` × δ exactly (the class's equivalence), so the ± σ range is that crossing widened by σ's turn
  each way. `SiteInBand` gives all / some / none of ΔT ± σ for the place on its own parallel, the ΔT range inside, the
  fraction of ± σ and the normal-distribution chance. Tested: at Babylon 136 BCE the band reproduces the engine's
  central window (11,256–12,179 s) to 0.1 s, and points 0.03° inside and outside the ± σ edges are and are not central
  in `SolarAt` with that shift. The verdict is geometric (no Sun-up test at mid-eclipse, unlike the central-window rows);
  the card says so. The latitude field defaults to the place's and is not remembered.
- **Owner questions (defaults applied).** (1) Should the sky arcs span ±2σ (95 %) instead of ±1σ? Default ±1σ, to match
  the "ΔT +1σ" wording elsewhere. (2) Should the arcs show for any date with a visible spread, not only before 1000 CE?
  Default: before 1000 CE as asked (after that the Moon's spread is under a few arcseconds anyway). (3) Should the eclipse
  card draw the ± σ longitude range on the sketch as a shaded band rather than the existing blue/pink dashed outlines?
  Default: keep the outlines and give the numbers in text.

## 2026-12-18: Deposit bundle (feature-gaps 2026-12 item 10; archaeo-tools §3 #17)

- **What it is.** A fourth export next to the ZIP with photos, in the field log and in each survey set: the same data
  files and photos plus `sites/`, `methods.txt`, `metadata.json`, `README.md` (in place of README.txt) and
  `checksums.sha256`. Core: `DepositBundle`, `CsvDictionary`; the ZIP writer is `FieldBundle.WriteZip`, the one the
  photo bundle uses, so the size limit (200 MB, checked against an estimate before writing) and the streamed writing
  are the same. Files: `astrotool-export-field-data-deposit.zip`, `astrotool-export-survey-set-deposit.zip`.
- **Sites.** Each sightline goes to the nearest saved site within 15 m (`SavedSites.GpsAtSiteM`, the rule that makes a
  GPS fix "at" a site). Sightlines with no saved site within 15 m are grouped within 15 m of the first of them; that
  sightline's position, height, GPS ± and most common site name stand for the group, it is marked `saved_site = no`,
  and it gets no horizon (none was saved for it; inventing one from the current site would be wrong).
  `sites/sites.csv` starts with the saved-site CSV's six columns so Settings › Saved sites can import it back, then
  datum (WGS84: the app's datum for all positions, typed ones included), accuracy, folder, count, what horizon files
  there are and the horizon's full source text.
- **Horizon files.** For a saved site with a horizon: `landscape.ini` + `horizon.txt` (the existing Stellarium
  writer, loose in the site's folder: copy the folder into Stellarium's landscapes folder, or zip it), the skyscapeR
  `az,alt` CSV (named `horizon-skyscaper.csv`) and `horizon-sources.csv` (one row per azimuth range from
  `HorizonProfile.Spans`, with the kind, the source's label as recorded, ± range, ± in words and DEM error). There is no
  separate instrument field in the horizon sources; the label is what the user or the terrain tool recorded, so the
  column is called `instrument_or_model` and says so. The horizon is the one saved at export; each sightline's
  `horizon_source` says what was loaded when it was measured, and the README says that.
- **Methods.** `methods.txt` is `MethodsParagraph.Write` for exactly the bundled sightlines (the survey-set overload for
  a set), with the app version and ΔT model in force.
- **Column dictionary that cannot drift.** `CsvDictionary` holds unit and meaning for every column; the README and
  metadata describe the columns read from the header row of each CSV actually written (files in site folders share one
  entry), and a test fails when any column array the app writes (`Measurements.CsvBaseColumns`, now an array the header
  is built from, the method, point, survey-set, photo, sites and horizon-sources columns) has no entry, and when the
  field log header is not exactly those arrays.
- **ΔT, said honestly.** The reduction of a sightline to declination is geometric and does not use ΔT; the metadata says
  so, names the model in force at export, and gives every model's ΔT (and σ) at the first and last sightline. The model
  in force when a Sun sight was taken is not stored with the sightline, and the README says that too.
- **Conventions written out.** Azimuth from true north clockwise; apparent altitude; declination of date (the equator at
  the sightline's time, no precession), refraction removed, no parallax; WGS84; heights above sea level (EGM2008 when the
  phone converted a GPS height, Android 14+, else possibly ellipsoidal); UT with Julian dates before 1582.
- **Licence and citation left to her.** The README and metadata say "LICENCE: to be chosen by the author"; the citation
  is a stub "AstroTool <version> [software]. Author(s), year and URL or DOI: to be completed by the author." No URL is
  invented.
- **Personal data.** Nothing is added beyond what was recorded; the README says the phone's maker and model are in the
  method records (instrument column) and that the photos keep their EXIF (possibly a position), so she checks notes and
  photos before publishing.
- **Checksums.** SHA-256 of every other entry, hashed as written (photos while streaming), in `sha256sum` format
  (hex, two spaces, path), written last; checked by a test against the unzipped bytes.

## 2026-12-18 Device-bound settings stay on the device (Android's own backup)

The second review (#2) kept sensor calibration (`BackupKeys.DeviceBound`: heading, altitude and roll corrections, their
origins, `sensor.calibration`, `camera.scale`, `sensor.headingSource`) out of an in-app restore onto another device.
But the manifest has `android:allowBackup="true"`, so Android's Auto Backup and its transfer to a new phone copied all
of the default SharedPreferences, calibration included: every compass azimuth on a new phone would carry the old
phone's correction and be labelled Sun-calibrated. Android's backup stays on (it is a safety net for the field log).

- **Own file.** The device-bound settings are kept under the MAUI Preferences shared name `device_bound`
  (Android `shared_prefs/device_bound.xml`; Windows a `device_bound` section of preferences.dat), read and written only
  through `DeviceBoundPrefs` (SensorService, the camera scale in Home and Settings, the backup's `DeviceBackupStore`).
  `SightlineMethodCapture` reads them through SensorService, unchanged.
- **The move.** The first read or write of a run moves them out of the default file (Core
  `DeviceBoundSettings.Migrate`): a value is copied, read back, and only when it reads back the same is it removed from
  the default file; a value already in the new file is the one in use and the old copy goes. A key whose move fails is
  logged and stays where it was, is read from there, and is moved on a later read. Moving twice moves nothing.
  Writes go to the new file and remove any copy left in the default one.
- **The in-app backup** reads and restores these keys from and into the new file (restored only onto the same device,
  as before); its format is unchanged. `device.id.v1` (the random id where there is no ANDROID_ID) stays in the default
  file and out of the in-app backup; on Android the id comes from ANDROID_ID, never stored.
- **Android rules.** `android:fullBackupContent="@xml/backup_rules"` (Android 11 and earlier) and
  `android:dataExtractionRules="@xml/data_extraction_rules"` (Android 12+, `cloud-backup` and `device-transfer`)
  exclude `sharedpref` `device_bound.xml` everywhere. The cache is never in Android's backup.
- **Photos are left out of the cloud backup** (Android 11 and earlier: of Android's backup altogether). Auto Backup has a
  25 MB quota per app, and above it Android backs up *nothing* of the app; a photo may be up to 25 MB and the field
  photos together soon pass it, which would silently stop the field log's backup too. Photos are in the app's own
  backup (Settings › Back up everything) and, on Android 12+, in a transfer to a new phone (no quota there).
  Also left out of the cloud: the safety copies before a restore (`files/backups/`, whole backups with photos) and the
  restore's working folder; everywhere: `restore-staging/`, `perf.log` (diagnostics, up to 5 MB, in the external files
  folder) and `app_webview` (the web view's profile: caches and a night-mode hint). Kept in Android's backup: the field
  log, survey sets and kept photos list (default SharedPreferences), saved sites (`files/sites.v1.json`), the
  set-aside copies and every other setting.
- **Not covered.** An Android backup made by an earlier version (calibration still in the default file), restored onto
  a new phone, brings the old phone's calibration with it, and this version then moves it into `device_bound.xml`: the
  values cannot be told apart from the phone's own. Once this version has run on the old phone, its next Android
  backup no longer holds them. Tools that copy app data without honouring the rules (some makers' switch tools, root
  backups) can also carry the file. Settings › Live sky › Reset corrections clears them. Owner question below.
- **Owner question (default applied):** photos stay out of Google's cloud backup so the field log keeps backing up;
  say if you would rather include them and accept that the whole app backup stops once they pass 25 MB.

## 2026-12-18 Share this view (W28; Stellarium issue #4888 asks for screenshot metadata)

- **Where.** Sky view › Layers › "Share this view (picture, details, link) ›" opens one small panel
  (`Components/Sky/ShareViewPanel.razor`): Share picture, Copy view details, Copy view link, and a field to paste a link
  and open it (the way in on Windows, and on a phone when a mail app does not make the link tappable). Logic in Core:
  `ViewLink`, `ViewCaption`, `PngText` (ShareViewTests).
- **Picture.** The sky canvas as drawn (device pixels) with a dark strip below holding the caption lines and the link,
  drawn by sky.js `snapshot`; the camera image behind the canvas is not in it. The same facts go into PNG text chunks
  after IHDR: the standard keywords Title, Description (the legend text), Software, then `AstroTool.*` fields with plain
  invariant values (ISO UT with its calendar, JD UT, local time and zone label, az/alt/fov, ΔT model, value and σ, refraction,
  horizon, link). Latin-1 values go in tEXt (what most readers show); values Latin-1 cannot hold (Δ, −, Greek place names)
  go in uncompressed iTXt (UTF-8). Written as `astrotool-export-sky-view.png` (new export kind png, image/png).
- **Caption.** Place, coordinates (5 decimals, N/S E/W), height; local date and time with the zone label (LMT for
  historical dates), UT, JD; BCE years as the historical year with the astronomical year beside it; the calendar of the
  date and the convention (Julian before 15 Oct 1582 for Auto); az, alt, field width; ΔT and its σ (the cautious σ,
  as the details sheet shows) with the model; refraction (Saemundsson 1986 standard atmosphere, Bennett inverse below −1°,
  or none); horizon source (or level, or "source not stated"); app version.
- **Link.** `astrotool://sky?v=1&lat&lon&h&name&t&tcal&az&alt&fov&layers&grid&dt`. Time as ISO UT with an astronomical year
  in the calendar of that date and `tcal` naming it (so a reader never has to guess Julian or Gregorian); `t=JD…` is read too.
  `layers` lists the layers that are on (every other listed layer off). Reading is strict: out-of-range values, non-numbers
  (NaN, hex, a decimal comma), a field twice, lat without lon, a day that does not exist refuse the whole link with the
  reason, and nothing changes. Unknown fields, layer names, grids and ΔT codes are left out with a note. What the link
  leaves out is kept from the view on screen; a place without a height is at 0 m.
- **Opening a link never changes her saved sites**: a place other than the one on screen is a guest visit (the eclipse
  tool's way, "↩ my site" at the top). The link carries no time zone, so the visit keeps local mean time; UT is exact.
  Time is set and paused. Layers are drawn but not saved (her own come back at the next start unless she changes one).
  The ΔT model is not switched (it is a setting that moves alerts too): the panel says when the link was made with the
  other model. The live sky is turned off so the view stays where the link points.
- **Android.** An `IntentFilter` attribute on MainActivity (VIEW, DEFAULT + BROWSABLE, scheme astrotool, host sky); no
  edit to AndroidManifest.xml. MainActivity is now `LaunchMode.SingleTask` so a link tapped in another app reaches the
  running app's OnNewIntent instead of starting a second copy inside that app's task. A start from Recents
  (LaunchedFromHistory) or a recreated activity does not apply the link again. The link goes through `ViewLinkInbox` and
  `LaunchRequest.Open("sky")`, as the widget does; the sky view opens the Share panel, which shows what it did.
- **Not done (kept tight):** no time-zone field in the link, no reading of a shared PNG back into a view (the PNG holds
  the link, so pasting the Description works), no https form of the link (web pages and some chat apps do not make
  custom schemes tappable).

## 2026-12-18 Comfort settings: text size, colour-blind-safe lines, live-sky steadiness (W29)

Three settings, each saved in Preferences and backed up (BackupKeys: `ui.textSize`, `ui.colorSafe`,
`sensor.steadiness`); the defaults leave the app as it was.

- **Text size** (Settings › Display): Normal / Large / Larger = 100 / 115 / 130 %. The layout sets the CSS variable
  `--ts` on `.astro-app` (ComfortSettings); every `font-size: Npx` in app.css and the components' scoped CSS became
  `calc(Npx * var(--ts))` (a script, so none was missed), and the app's base size is `16px * --ts`, so text that
  inherits its size grows too. **Not scaled, by choice:** the bottom tabs and the landscape rail, the time bar, the
  round sky buttons and the live-sky mode bar: they have fixed heights and widths (40 px tabs, a 52 px rail, 38–44 px
  circles, a one-row live bar) and their labels already ellipsize at 100 % on a narrow phone. The sky view's header
  line (direction, place, compass chip) grows to 115 % at most, because the panels open at a fixed 50 px below it.
  SVG text in the graphs (font-size attributes) scales with the graph already and was left alone. The sky's own
  labels scale through sky.js `fnt(weight, px)` and queueLabel's height (so the collision boxes match); the azimuth
  scale's labels likewise. Nothing else on the canvas changed.
- **Colour-blind-safe lines** (Settings › Display, off by default): sky.js keeps both colour sets in one table,
  `INKS.usual` (the colours as they were, value for value) and `INKS.safe`, built on Okabe and Ito's palette: solar
  lines orange, lunar standstill lines sky blue, Sun's path yellow, Moon's path a pale blue, ecliptic reddish purple,
  a body's track vermillion, equator bluish green, skyline a neutral blue-grey (it was green beside the orange
  astronomical horizon and azimuth scale, the worst red-green pair), deep-sky types purple / yellow / sky blue /
  bluish green. Blue #0072B2 is too dark on the night sky and is not used; some others are lifted a little. Night
  vision needs no code: app.css's filter over the whole app turns either set red, as before. Grid colours (only one
  grid shows at a time), the user's own My lines (her chosen colours) and the bodies' own colours are not swapped.
- **Steadiness** (Settings › Live sky): "Quick" (blend 0.6), "Normal" (0.35, the old constant) or "Steady" (0.15
  and a 0.3° dead band: a reading within 0.3° of the smoothed direction is ignored). The maths is
  `AstroTool.Core.Sky.SensorSmoothing.Step`, unit-tested; Normal is the old `Normalize(Lerp(prev, new, 0.35))`
  exactly. The dead band is applied separately to the view direction and the screen's up vector, so the display can
  lag a slow turn by up to 0.3° until it adds up. The setting is cached in a static field (the sensor callbacks run
  many times a second) and read again after a restore.

## 2026-12-18 Meteor showers (W30)

- **Source**: IMO *2026 Meteor Shower Calendar* (J. Rendtel, ed., IMO INFO(3-25)), Table 5 for λ☉ of the maximum,
  activity period, radiant, V∞, r and ZHR; Table 6 (radiant every five days) for the daily drift, taken as the
  difference of the two entries either side of the peak over the days between them. The Calendar states no licence;
  only its numbers are used, as facts, none of its prose. In the PDF's text layer the r/ZHR column is out of line with
  the rows; the pairs were matched by order and checked against the per-shower paragraphs (PER 2.2/100, GEM 2.6/150,
  LEO 2.5/15, ORI 2.5/20, LYR 2.1/18, DRA 2.6/5 all agree). Parent bodies as the Calendar names them, otherwise
  Jenniskens 2006; SDA (96P/Machholz complex) and CAP (169P/NEAT) are marked "(proposed)".
- **Which showers**: the seven majors asked for plus Southern δ Aquariids, α Capricornids, Draconids, Southern and
  Northern Taurids and Ursids (all on the working list with a well-defined maximum). Left out: the Antihelion Source
  (no single peak), the variable or very weak minors, and the daytime radio showers.
- **Peaks** are the instant the Sun's geocentric longitude on the mean ecliptic and equinox of J2000.0 (Astronomy
  Engine `GeoVector` with aberration, rotated by `Rotation_EQJ_ECL`) equals the table's λ☉, found by Newton steps;
  never fixed calendar dates. The IMO's own 2026 UT times for LYR, PER, LEO and GEM are matched to within an hour (test).
  Because the frame is fixed, the calendar date drifts with precession: Perseids about 10 August in 1800, 15 August in
  2200. Activity periods are stored as days before/after the maximum (from the 2026 dates) and shown as "active about".
- **Window: 1800–2200 CE** (calendar years, UT). Streams evolve: nodes move by planetary perturbation, new filaments
  appear and old ones disperse, and some of these showers did not exist or peaked elsewhere millennia ago. Two
  centuries either side of the Calendar keeps the shift of the nodes small against the accuracy of the table (λ☉ given
  to 0.01°–1°) without claiming more. Outside it no event is made and the Events page says "Meteor showers are listed
  only for 1800–2200 CE. Streams change over centuries, so they are not modelled for this date." Nothing is
  extrapolated.
- **Circumstances**: the morning chosen is the start of astronomical dawn (Sun's centre 18° below the horizon,
  geometric, as the twilight events use) nearest the peak, as that is when a radiant is highest for most showers and
  the night is still dark. There the event gives the radiant's apparent altitude (J2000 radiant moved by the daily
  drift, then to the horizon with precession, nutation and standard refraction) and the Moon's lit fraction and whether
  it is up. Where the Sun does not reach −18° the figures are for its lowest point ("No full darkness", or "Sun up all
  night" above −0.833°); where it stays below −18° all day (polar night) they are for the peak itself. The radiant
  altitude is not turned into an expected hourly rate (ZHR × sin h and the limiting-magnitude correction): that needs
  the observer's sky and would look more exact than the ZHR is.
- **Events system**: the app's live events are `EventEngine`/`SkyEvent`, not the old `AstronomicalEvent` model (no code
  uses it; its `MeteorShower` value was left as it is). Added category `Meteors` (chip "Meteors", icon ☄) and kind
  `MeteorShowerPeak`, appended to the enums so stored values do not move; `AlertKey` "meteors.meteorshowerpeak". The
  event's time is the peak; `SkyEvent.SeeAt` (new, optional) is the pre-dawn moment, and the Events page's "Sky ›"
  goes there with nothing selected. No alert choice was added: an alert at the peak instant (often daytime) is not
  useful, and a pre-dawn alert is a separate decision.
- **No "Meteor radiants" sky layer**: the layers are drawn in sky.js from per-layer data sent by the page; adding one is
  not trivial, so it was skipped as the brief allowed.
- Line endings: the brief said CRLF, but this repository's files are LF in the index and the working copy
  (`git ls-files --eol`: i/lf w/lf), so the new files are LF to match.

## 2026-12-18 Third review fixes (W31; docs/research/review3-2026-12-18.md)

- **Phone readings while another place is shown: refused, not re-placed.** A sightline from the sensors (● and the
  sightline panel's "Use view centre" in the live sky), a sight on the Sun or a star (☉, compass or gyro) and Match
  horizon are refused while a guest place is shown (view link, eclipse tool, altitude graph "Show in sky"), with the
  way back named. Recording at her own site instead was considered, but the panel's shown results are for the
  visited place, and her saved site is not necessarily where she stands; a refusal with ↩ beside it cannot save
  anything wrong. The check is at the point of recording (`LocationService.PhoneReadingRefusal`), so every way into
  a visit is covered. Tour visits (`Visit`, not a guest) are not covered: a tour is short and restores the place.
- **A phone reading's time is `SkyTime.Now`**, never the view's clock; ● says "at the time now (not the view's
  time)" when the clock is not live. Typed and instrument readings keep the view's time, as before (she sets it).
- **The live sky's magnetic declination is for her own site** (`Places.OwnSite`), not a visited place.
- **Back home offers Live time** whenever the clock is not live after ↩ (not only after a link): a toast with a
  button, not forced, since she may want that time at her own site. Settings' "back home" does not show it (the sky
  view is not open there).
- **A link's layers are for that view only.** `SkySettings.ShowLayers` records her own value of each layer and the
  grid the link changes; every save writes her own for each one she has not changed since (one she changes is hers).
  So turning on the live sky (crosshair, save) or any setting no longer saves the link's set. "Keep these layers"
  saves them; "My layers" puts hers back; the next start shows hers. A save copies the options (JSON) rather than
  swapping values in place, so the screen keeps the link's view.
- **Refraction never comes from a link** (`ViewLink.KeptLayer`): her setting stays, and the panel says when the link
  was made with the other one.
- **Links through `LinkActivity`.** MainActivity is back to the default launch mode; a no-history,
  excluded-from-Recents, `Theme.NoDisplay` activity with an empty task affinity holds the `astrotool://sky` filter and
  forwards the link (VIEW with the same data) to MainActivity with NewTask | ReorderToFront | SingleTop, then
  finishes. MainActivity's existing OnCreate/OnNewIntent path puts it in `ViewLinkInbox`. The widget's intent drops
  ClearTop (NewTask | SingleTop). A link that arrives while the camera is above MainActivity reorders MainActivity in
  front of it rather than closing it; what MAUI does with that capture is a phone check.
- **Widget freshness:** `SetWindow(Rtc, at, 10 min)` (no exact-alarm permission) and "as of Fri 14:05". The day
  number was left out: the header is one line beside the site name and the refresh button. No screen-on redraw
  (that needs a running receiver).

## 2026-12-18 Where visible with extinction (W32)
- **What.** The Where visible card now also answers "from which latitudes could it actually be seen?": beside the band
  where the object rises (the geometric limit with refraction), the band where it culminates high enough for its
  extincted magnitude to beat the naked-eye threshold in a dark moonless sky, e.g. Canopus in 2000 BCE at a sea-level
  site: rises south of 36.0° N, seen south of 34.5° N (needs 1.3° at k = 0.31). Core `WhereVisible.Seen`,
  `SeenText`, `SeenAssumptions`, records `SeenBand`, `SeenLimits`; gap report item "Where a star first becomes visible,
  allowing for extinction".
- **Reuse, not a second model.** The needed altitude is the existing `WhereVisible.ExtinctionLimited` (the "by magnitude"
  option's Schaefer extinction, dark-sky brightness with the Sun 30° down and no Moon, the Schaefer 1993 eye threshold,
  default eye 36 years, Snellen 1, both eyes), with the same options: a typed k, or k derived for the current site's height
  and latitude, averaged over four seasons, 40 % humidity. Its margin function was pulled out (`DarkSkyMargin`) so the
  zenith margin of a too-faint object can be stated; the search itself is unchanged. The site's height feeds k even though
  the bands assume a level sea-level horizon, to match the existing magnitude option; typing k overrides it. The k box is
  now shown whenever the object has a magnitude, since the seen limit always uses it.
- **Seen band.** |φ − δ| ≤ 90° − h_geo for the needed apparent altitude h (Bennett refraction as for the other
  boundaries), with h never below the rising altitude (a raised skyline hides the star first; a negative rising altitude
  does not lower it below the Schaefer scan's 0°). Each edge is null where the band reaches a pole; null altitude (not
  seen even at the zenith) gives a plain "too faint for the naked eye from anywhere … falls x mag short at the zenith".
  No magnitude: no seen limit, and the card says so.
- **Rough ±.** The same question for a clearer and a hazier night, k ÷ and × 4/3 (about 0.24 and 0.42 around the derived
  0.31 at sea level), a sensitivity rather than a statistical uncertainty: the range is roughly the spread of clear-night
  sea-level k in Schaefer's papers, and k dominates the answer for bright stars near the horizon. Canopus 2000 BCE: the
  seen edge runs 35.3° N to 33.4° N over that range. Night-to-night horizon refraction (±0.15°) adds a little more, as the
  method text already says.
- **Deep-sky objects** are run through the point-source threshold with their total magnitude and flagged in the
  assumptions as flattered (their real band is narrower); an extended-source threshold is out of scope.
- **Checked by tests**: Canopus 2000 BCE (seen edge 1.5° south of the rising edge, culmination at the edge equals the needed
  altitude, the k spread moves it the right way), Polaris (no limit on its own side), a V 6 star on the equator (band
  closes in from both sides), a V 8 star (seen nowhere, finite zenith margin), and the needed altitude rising
  monotonically with magnitude (V −1 to 6: 1.2° to 17°) and with k (0.12 to 0.7: 0.2° to 8.2° for V 2.5).

## 2026-12-18 On-target cue (W33)
- **What.** While the live sky follows the phone, she can be guided to a target: "Guide me here" in the details sheet (the
  selected object) or "Guide me there" in the sightline panel, beside "Look there" (its typed true azimuth and altitude,
  so no new form). Either starts the live sky if it is off. A small box just below the crosshair says which way to turn
  ("3.2° left, 1.0° up", with an arrow) and turns green with "● On target" on arrival, when the phone gives one short
  buzz (70 ms). The box carries the tolerance (0.5°, 1° default, 2°), a Voice switch (default off) and Stop; leaving the
  live sky also stops it. Core `OnTargetCue`, `TargetOffset`, `GuideTarget`; app `GuideCue.razor`.
- **On target** is the great-circle separation of the view centre (the phone's corrected true azimuth and apparent
  altitude, the same values that drive the view) from the target, within the tolerance. **Hysteresis:** off again only
  beyond 1.5 × the tolerance; leaving and coming back re-arms the buzz. Changing the tolerance, a new target, or the phone
  laid flat re-arms it too.
- **Left/right is the azimuth turn**, wrapped to ±180° (what she turns her body through, as a compass reads), not the
  angle on the sky; the arrow uses the turn × cos(altitude) so it points the way the sky looks. Roll is ignored (the phone
  held upright). Near the zenith the azimuth turn grows large and means little; the separation test is unaffected.
- **Chart modes** (flat on a table or overhead) have no view centre: the box says "Hold the phone up to aim at …" and the
  cue waits. While Match horizon freezes the view the cue is not fed (it keeps its last state).
- **An object's position** is refreshed every 2 s at the sky's displayed time (the same time the live sky draws), so with
  a paused or shifted clock it guides to where the sky shows the object, not where it is now. The sheet closes on "Guide
  me here" so the sky and the box are not covered; the box names the target.
- **Voice** says "On target. Azimuth 123.4, altitude 2.1": the target's position, not the phone's reading (the phone is
  only within the tolerance and the compass error). Tolerance and Voice are remembered (Preferences `guide.toleranceDeg`,
  `guide.voice`, both in the backup like the other sightline-panel memory).
- **Platforms.** The buzz only on Android and only when `Vibration.Default.IsSupported`; Windows skips it (any error is
  logged, never shown). Android manifest: `VIBRATE` added (it was missing) and a `TTS_SERVICE` intent query, which
  Android 11+ needs for `TextToSpeech`.
- **Visiting another place:** the cue records nothing, so it runs during a visit (the PhoneReadingRefusal rule is for
  recordings only).
- **Re-render cost:** the box is its own component fed from the 50 Hz sensor path; it re-renders at once on a change of
  state and at most about five times a second for the numbers, so the sky page is not redrawn per reading.

## 2026-12-18 Qibla presets (W34)
- **What.** Layers › My lines › "Qibla directions…" lists ten conventions with their azimuth at the site and the sky's
  epoch to 0.1°, an optional measured axis with signed differences, and Add / Add all. Each becomes a My lines entry of
  kind `qibla` with a `convention` id (`SkyLine.Convention`, default "" so older saves load), drawn as the existing
  labelled azimuth line. Core: `AstroTool.Core/Sky/Qibla.cs`. The astronomical ones are recomputed when the sky's year
  moves by more than one (`AstronomyService` cache key now has the year).
- **Main source.** D. A. King, "Islamic sacred geography for finding the qibla by the sun and stars: a survey of the
  historical sources" (2019, muslimheritage.com / academia.edu), read for this work; its p. 15 summary for Córdoba,
  Cairo and Samarqand, p. 21 (Ibn al-Ajdābī), the Gibson appendix, and its bibliography for King 1995 ("The orientation of
  medieval Islamic religious architecture and cities", JHA 26, 253–274), Hawkins & King 1982 (JHA 13) and King 1983
  (al-Bazdawī, JHAS 7). The citations in the app say "after King 2019" (and King 1995 where the 2019 survey cites it for
  the same point); King 1995 itself was not read for this work.
- **Included.** Modern great circle (WGS84 geodesic, Vincenty, with distance; the spherical value is shown too because
  published qiblas are spherical and differ by 0.1–0.15° at London, New York, Cairo); rhumb line (loxodrome on WGS84 by
  isometric latitude, shorter way in longitude); medieval approximate formula; winter sunrise (Companions in Egypt;
  Córdoba), winter sunset (Companions in Iraq and Samarqand; early mosques in Iraq, Iran, Central Asia), summer sunset
  (eastern Yemen, India, S. China, after Ibn al-Ajdābī), rising and setting of Canopus (Cairo suburbs: any direction
  between them; the Kaaba's main axis points to the rising; texts written at Mecca prescribed the rising even for Syria
  and al-Andalus), due south (Medina; southern Syria and Jordan; Shāfiʿīs at Samarqand), due west (Ḥanafīs at
  Samarqand). Checks: the app gives 117.2° for winter sunrise at Cairo in 641 (King 117°) and 155.4°/204.6° for Canopus at
  Cairo in 1000 CE (King 156°/204°).
- **Approximate formula.** tan q = sin Δλ / sin Δφ from the meridian (the form given for al-Battānī in Wikipedia's
  "al-Battani"; King 2019 says it is 8th-century and only wrongly associated with him). Confirmed against King's "113°"
  for Córdoba: 112.0° on modern coordinates. Applied to the modern coordinates of site and Kaaba, labelled so; a medieval
  astronomer's own coordinates could move it by degrees. The "Indian method" (a geometric construction) was left out:
  not implemented exactly from a source at hand.
- **Event conventions.** The Sun's centre at δ = ±ε (mean obliquity of date, as the archaeo solstice lines), not first
  gleam: the sources do not say which part of the disc, and the limb would move it by about 0.3–0.4°. Canopus from the
  catalogue with proper motion and precession (`MedicineWheels.StarDeclination`). Both rise or set on the measured
  skyline when the site has one, else a level horizon, with standard refraction (`Archaeo.RiseAzimuth`). "Winter" and
  "summer" are the December and June solstices (all the documented uses are northern).
- **Left out.** Summer sunrise and the setting of the Plough stars: King names them only as the directions of the
  Kaaba's axes, not as a region's qibla. Pole-star rules (al-Bīrūnī and others): they set the Pole Star at a shoulder or
  ear, a region-specific relative rule, not a single computable direction. Qiblas "parallel to a wall of the Kaaba"
  (e.g. the Grand Mosque of Córdoba, 150°, "parallel" to the Kaaba's main axis, which King puts down to the Roman street
  plan): a fixed Meccan azimuth, not a site computation, and the sector schemes are mutually inconsistent (King's own
  warning, repeated in the panel). Wind-based rules. The "qibla of the astronomers" at Cairo (127°) is a computation with
  medieval coordinates, not a convention: the great-circle value stands in for it.
- **Kaaba position** 21.4225° N, 39.8262° E (as in the task; the value most calculators use).

## 2026-12-18 Sweep-traced skyline (W35)
Feature-gaps 2026-12 "Trace the horizon by sweeping the phone or camera" (Observer Pro, AstraView). Camera live mode
gains "Trace skyline" beside Match horizon (not shown where there is no camera mode, i.e. Windows). Logic in
`AstroTool.Core/Sky/SkylineTrace.cs` (tests `SkylineTraceTests`), UI in `Components/Pages/Home.Trace.cs`.
- **What is sampled.** The view centre (crosshair): `Sensors.Azimuth` and `Sensors.Altitude`, the corrected heading and
  tilt exactly as a recorded sightline uses; apparent altitude, as horizon profiles hold. Refused while visiting another
  place (`PhoneReadingRefusal`), with an unanchored gyro, or with the gyro past its record limit (a trace in progress
  pauses when it drifts past it). The time does not enter the reading; the label carries the real UT of Finish.
- **Binning.** Every 0.5° of azimuth (720 bins), not timed samples: the density follows the skyline, not her speed.
  Readings within one pass through a bin are averaged (about a dozen at 50 Hz and a slow pan, which beats down hand and
  sensor jitter); a later pass through the same bin replaces the earlier one ("latest wins", not an average of passes):
  going back over a stretch is how she corrects it, and averaging would keep half of the bad pass. Reversing inside one
  bin stays one pass.
- **Undo** takes back the last 5° of passes (one button, "Undo 5°"), restoring what they replaced.
- **Gaps.** Stretches are split where neighbouring points are more than 3° apart and each is saved as its own source, so
  the profile below shows through a gap instead of a straight line across it; gaps up to 3° are interpolated (a quick
  pan skips a bin or two). A stretch of one point is dropped. All round when no gap is over 3°. Wraps at north.
- **±.** Altitude ±0.5° per point, the same as a phone sightline (`SightlineMethods.PhoneAltErrDeg`; the 0.3–0.5° tilt
  noise plus holding the crosshair on an edge and the tilt calibration's own error, which averaging does not remove),
  combined in quadrature with slope × azimuth ±, the slope taken over about 1° either side: on a sloping skyline a
  heading error is an altitude error at a given azimuth, and that is what the Sightline panel reads off the profile.
  Capped at 10° (as typed points) for cliffs. Azimuth ± = the largest `Sensors.HeadingSigmaDeg` (compass trust or gyro
  drift model, refreshed twice a second) in force during the stretch, stated in the source label (profiles carry altitude
  ± only).
- **Source.** Kind Measured, label "measured by phone sweep (camera crosshair; heading: compass, declination …,
  correction … | gyro anchored on …; azimuth ±…° from the heading trust estimate, altitude ±0.5° plus the slope ×
  azimuth ±), traced <UT>". Measured, so W10's rules keep it on top when the terrain skyline is recomputed and set the
  profile aside if it would be lost.
- **Merge** (W10's mixed-source rules): each stretch goes on top over the arc its points span, replacing what is below
  inside it with the usual 1° blend outside; everything else is kept. Earlier phone sweeps lying wholly inside a new
  stretch are dropped (they would be nowhere in force and repeated sweeps would pile up); any other source (a
  theodolite span, the terrain) is kept even when covered. With no profile at all, a level base ("level horizon
  (altitude 0°: nothing measured or computed there)", kind unknown) goes under a partial trace, so the untraced
  azimuths are not interpolated round the back; an all-round trace needs none.
- **Never silent.** Finish shows the review (graph of the trace over the profile now, the ranges, the ±, the sources it
  replaces and the largest altitude change, any sweep it drops); only Save writes. Cancel after more than 5° asks first.
  Closing the camera mid-trace opens the review; closing the live sky discards with a toast saying nothing was saved.

## 2026-12-18 Rise azimuth through the year (W36)

Tools › "Sunrise and sunset azimuth through the year" (`RiseAzimuthYear`, `RiseAzimuthYearCard`, next to the altitude
graph): the standard archaeoastronomy figure for the current site and a chosen year (default: the sky's year).
- **One point per local calendar day**, from local midnight on the observer's clock, on the clock's calendar (under the
  app's automatic calendar Julian before 15 October 1582; the 1582 year has 355 days). Day of year on the x axis, month
  initials at the 1st of each month in that calendar, so at 3000 BCE the June solstice falls in mid-July (Julian).
- **Declination at the level sunrise (sunset)** of that day (Astronomy Engine, the event list's convention), then
  `Archaeo.RiseAzimuth` for that declination over the saved skyline (else level). This reuses the sightline/archaeo-lines
  reduction (Bennett inverted, 1010 hPa, 10 °C) so the figure agrees with the sightline panel and the drawn lines. Over a
  raised skyline the real rise is minutes later, a declination change under 0.01°; checked against the altitude graph's
  "clears the skyline" azimuth (within 0.02° on a 3° skyline). With no level rise that day the declination at local
  noon is used and RiseAzimuth decides: a gap where the Sun never meets the horizon (polar day or night), but a value
  where a high skyline hides a midnight Sun. Sun's parallax (8.8″) and the yearly change of semi-diameter (±0.3′) are
  neglected; limb choice upper (default, first gleam), centre or lower, mean 16′.
- **Two panels** (sunrise, sunset), each scaled to that year's range rather than one 0–360° axis, which would leave the
  middle empty. Y increases upward (north at the bottom of the sunrise panel).
- **Markers**: the Sun's apparent longitude at multiples of 45°: cross-quarters by longitude, as `Archaeo.Targets` does;
  the halfway-in-time alternative (`Archaeo.TimeMidpoints`) is not marked, to keep the axis readable.
- **Moon**: only the four mean standstill limits δ = ±(ε ± i) as bands of ±0.15° (the wobble), Moon's centre with mean
  parallax, over the same skyline. The 18.6-year envelope of monthly extremes is a different figure and is not drawn.
- **Lines**: My lines (azimuth lines, bearings, qiblas at the year's middle, and declination circles at the azimuths where
  they rise and set; altitude circles and hidden lines left out) and saved sightlines whose recorded position is within
  `SavedSites.GpsNearSiteM` (150 m) of the current site (the field log has no site id; 15 m would drop sightlines taken a
  few steps apart). A sightline with az < 180° goes on the sunrise panel, else sunset. The y range widens to include lines
  within 10° of the Sun's range; lines further out are listed with "the Sun never rises there". The crossing dates are
  interpolated between days on the daily curve and listed under the graph and in the CSV header; they do not cross gaps.
- **CSV** (`sun-azimuth-year.csv`): header lines in the ephemeris CSV's style (site, calendar, ΔT, conventions, markers,
  Moon bands, each line with its dates), then one row per day: `day_of_year, local_date, calendar, sunrise_jd_ut,
  sunrise_local_time, rise_dec_deg, rise_dec_at, rise_az_deg, sunset_jd_ut, sunset_local_time, set_dec_deg, set_dec_at,
  set_az_deg` (blank azimuth: no rise or set; `*_dec_at` = sunrise/sunset or noon).
- Computes in about a second a year on Windows (730 rise/set searches); off the UI thread, cancelled on a new request.

## 2026-12-18 Orientation statistics (W37)

Standard reportable statistics for a survey set's included sightlines (`AstroTool.Core/Sky/OrientationStats.cs`; panel
under Field log › Survey sets › "Orientation statistics"). Excluded sightlines are not in them, as in the curvigram.
- **Azimuths, circular** (true azimuth as saved): mean direction atan2(ΣsinΘ, ΣcosΘ), mean resultant length R̄, circular
  standard deviation √(−2 ln R̄) (Mardia and Jupp 2000, Directional Statistics, §2.3). No mean direction when R̄ < 1e−9.
- **95 % interval of the mean**: Fisher (1993, Statistical Analysis of Circular Data, ch. 4) large-sample interval
  θ̄ ± arcsin(1.96 σ̂), σ̂ = √[(1 − ρ̂₂)/(2nR̄²)], ρ̂₂ = (1/n)Σcos 2(θᵢ − θ̄). Fisher advises it for n ≥ 25; below that it is
  shown and labelled "approximate" (a bootstrap interval, Fisher's small-sample advice, is not implemented: judgement call,
  to keep the result deterministic and the scope tight). Undefined (whole circle) when 1.96 σ̂ ≥ 1.
- **Rayleigh test**: z = nR̄²; p ≈ exp[√(1 + 4n + 4(n² − R²)) − (1 + 2n)], R = nR̄ (Zar 1999, Biostatistical Analysis 4th
  ed. p. 617, after Greenwood and Durand 1955), the small-sample corrected approximation. Chosen over the exp(−z) series
  with 1/n and 1/n² terms (as in R's circular::rayleigh.test) because that series goes negative for tightly clustered
  small samples (e.g. ten identical azimuths), where it would print p = 0. Needs n ≥ 3.
- **Rao's spacing test**: U = ½ Σ|Tᵢ − 360°/n| including the wrap-around spacing. p is bracketed from the critical values
  of Russell and Levitin (1995, Communications in Statistics – Simulation and Computation 24(4): 879–888, Table II), as
  carried in pycircstat; α = 0.001, 0.01, 0.05, 0.10, reported "p < α" or "p > 0.10". Between tabulated n the next
  smaller tabulated n is used (its critical values are larger: conservative; pycircstat uses the next larger), above
  1000 the n = 1000 row. Needs n ≥ 4 (the table's start).
- **Kuiper's V** (included; Watson's U² not): V = D⁺ + D⁻ against the uniform, p from Stephens's (1970, JRSS B 32:
  115–122) modified V* = V(√n + 0.155 + 0.24/√n) and the asymptotic tail Q(λ) = 2Σ(4j²λ² − 1)e^(−2j²λ²) (Kuiper 1960;
  Numerical Recipes 3rd ed. §14.3.4); the tail reproduces Stephens's percentage points 1.620/1.747/2.001 at 10/5/1 %.
  Shown from n ≥ 8, our conservative choice for an asymptotic p.
- **Axial option** (structures without a known front): angles doubled; R̄ and all three tests are of the doubled angles;
  the mean axis (0–180°, written "a°/a+180°"), circular SD, standard error and interval are halved back (Fisher 1993,
  Mardia and Jupp 2000 on axial data). Labelled "(axial)" in the summary, panel, CSV and GeoJSON. The declination
  statistics stay of the measured direction only (the opposite end's declination is not computed).
- **Declinations, linear**: mean, sample SD, Student's t 95 % interval (t from the regularized incomplete beta, Numerical
  Recipes), the 1/σ² weighted mean and its standard error and the MSWD (reduced χ² about it), median, range. σ is each
  sightline's ± carried through the reduction by `Curvigram.Reduce` (floored at 0.05° as the curvigram's).
- **Figures** (plain SVG in the curvigram's colours): rose diagram, north up, clockwise, 5/10/15° bins from 0°,
  equal-area by default (radius ∝ √count, Fisher 1993 §2.2; off: radius ∝ count, stated under the figure), mean spoke of
  length R̄ and the 95 % arc; axial draws each structure at both ends. Declination histogram (1/2/5° bins) with the
  epoch's solstices, equinox, mid-points and the four lunar standstill limits from `Curvigram.AtEpoch`/`Curvigram.Lines`
  (centre of the disc, Moon as seen with the mean parallax, at the set's median latitude and horizon altitude). The epoch
  is the panel's own year field (the set has no epoch), defaulting to this year like the curvigram's.
- **Selection guard**: the set has no explicit "all structures measured" flag; `OrientationStats.SelectionNote` states
  what it does record: rules written before or after the first sightline (or none written), amendments, the count line
  with exclusion reasons, open or closed; shown above the statistics with the caution that a test means little on a
  hand-picked set, and written into the CSV and GeoJSON.
- **Reporting and exports**: `SummaryLine` gives the results sentence. The survey-set CSV's columns are unchanged (its
  existing tests pin the column order, and one summary per row is awkward); instead the statistics go (a) as
  `astrotool.surveySet.orientationStatistics` in the GeoJSON (all exports and bundles), (b) as closing methods-and-results
  sentences of the set's methods paragraph (button and deposit bundle's methods.txt; `MethodsParagraph.Write` gains an
  optional argument, so other callers are unchanged), and (c) "Copy statistics (CSV)": statistic,value,note rows. Both
  follow the panel's axial choice.
- Tests: Zar's worked example (45, 55, 81, 96, 110, 117, 132, 154°: ā = 99°, r = 0.82522, z = 5.448, Rao U = 206° by
  hand) plus edge cases (n = 0/1/2, identical, evenly spaced, wrap at north, axial, t quantiles, Kuiper tail).

## 2026-12-18 Passage illumination (W38)

When light reaches a target inside a passage tomb or through a light-box (`AstroTool.Core/Sky/PassageLight.cs`; Tools ›
"Passage and light-box illumination", after the gnomon card).
- **Model**: from the target point the opening is an angular box (azimuth left→right clockwise, apparent altitude
  low→high), narrower than 180°. Light reaches the target while the chosen part of the disc (any part = first gleam,
  the default; centre; whole disc) is inside the box and above the site's skyline (its stored apparent altitudes; a level
  0° horizon without one). For a few degrees across, the box and a planar rectangle square to the axis differ by well
  under an arcminute (the off-axis altitude factor 1/cos Δaz), so one model serves both input styles.
- **Disc**: centre, 48 rim points and 200 sunflower-spiral points; each refracted (Bennett inverted, site pressure from
  height, 10 °C), refraction linearised across the disc (under 0.2′ at the horizon). Fraction = share of the 200 (±0.5 %).
  Semi-diameter of the moment (Sun 959.63″/r; Moon asin(1737.4 km/topocentric distance)).
- **Positions**: Astronomy Engine topocentric apparent of date, hourly; hour angle (from GAST) and declination interpolated
  quadratically (Moon under 0.005°). Hours where the body comes within 2° + semi-diameter of the box (checked every 5 min)
  are scanned every 10 s, and each change bisected to about 0.2 s. Local calendar days from local midnight; a stretch
  over midnight is split at it (only the Moon in practice).
- **Passage dimensions → edges** (shown under the inputs): D = horizontal length target → opening plane; z_b = sill −
  D·tan(floor slope) − target-centre height; z_t = z_b + opening height; alt_low = atan((z_b − h_t/2)/D), alt_high =
  atan((z_t + h_t/2)/D), az = axis ∓ atan((w + w_t)/(2D)). The target's size widens the window (a ray counts if it hits any
  part of the patch: the Minkowski difference of two parallel rectangles). Slope positive when the target end is higher
  (Newgrange's floor rises about 2 m towards the chamber). Each edge's ± is the linear worst case Σ|∂edge/∂input|·±input
  (numerical partials); the edges style takes a ± per edge directly.
- **Ranges, not one number**: every result is computed five times: nominal; every edge moved in by its ± ("narrow");
  out ("wide"); ΔT − σ and + σ (σ = `DeltaT.CautiousSigmaSeconds`, whole recomputation under `DeltaT.ShiftOnThisThread`).
  Rows give minutes as nominal (min–max of the three window runs) and the start/end shift in seconds for ΔT ± σ. At a
  fixed UT the Earth has turned the same amount whatever ΔT is, so ΔT only moves the Sun along its path: at Newgrange in
  3200 BCE σ ≈ 2.9 h shifts the times by only about ±30 s. Stated as such in the card and the CSV header.
- **Dates**: the solstice is found (Sun's apparent longitude 270° or 90° within the calendar year), and the span is its
  local date ± N days (default 20), both solstices, or the whole year. In deep time the December solstice falls in January
  of the Julian calendar (3200 BCE: 13 January), so the span is set from the solstice, not from calendar dates.
- **Moon**: the same machinery with Body.Moon (cheap: a whole year, five runs, takes about 5 s on the desktop). No
  standstill finder in the card: she gives the year (the note names 2006 and 2024–25 and the 18.6-year spacing) and
  "whole year". Daylight is not checked (a moonbeam at noon counts).
- **Not modelled** (stated in the card): the passage walls and any constriction between the opening and the target (give
  the tightest opening), light scattered or reflected down the passage, the penumbral fall-off of the beam's brightness.
- **Newgrange check (approximation)**: published edge values were not found in the time available (Patrick 1974, Nature
  249, 517–519, "Midwinter sunrise at Newgrange", and Ray 1989, Nature 337, 343–345, "The winter solstice phenomenon at
  Newgrange, Ireland: accident or design?", hold them but were not read). The test uses an approximate window: az
  136.1°–138.9° (± 0.2°), apparent alt 0.9°–3.2° (± 0.2°), over a flat 0.85° skyline to the south-east, built round the
  first-light azimuth 137°42′ that a secondary page (newgrange.com, "The winter solstice phenomenon at Newgrange",
  stonelight20.htm, summarising Ray 1989) gives for the lower limb, and sized so that the duration is about the present-day
  17 minutes (O'Kelly 1982, Newgrange: Archaeology, Art and Legend). These numbers are approximations, not survey values.
  Result at lat 53.6947 N, lon 6.4755 W, 3200 BCE (year −3199), mean local time: solstice 13 January 22:12 (Julian);
  lit every day from 3 to 23 January, about 8:48–9:05 local mean time, 16.2 min at the solstice (14.3–18.2 with the ±),
  whole disc inside at the best moment, ΔT ± σ moving the start by ±31 s. The test asserts only: lit on the solstice day
  and ± 3 days, 15–20 minutes in one stretch, entry 8:30–9:30, narrow ≤ nominal ≤ wide.

## 2026-12-21 Venus cycle card (W39)

Venus's synodic cycle at a site (`AstroTool.Core/Sky/VenusCycle.cs`; Tools › "Venus cycle", after "Planetary phenomena").
- **Reuse**: the four stations are `PlanetPhenomena.Find` for Venus (arcus visionis, Ptolemy's 5° by default, or the
  physical model), their ΔT day shifts `PlanetPhenomena.DeltaTDayShifts` (σ = `DeltaT.CautiousSigmaSeconds` at the middle
  of the span), Maya dates `MayaCalendar.FromJdn` with the card's correlation (GMT 584283, Lounsbury 584285,
  Martin–Skidmore 584286), azimuths `Archaeo.RiseAzimuth` with the saved skyline. No new visibility code.
- **Cycle convention**: the Dresden table's order, heliacal rising first: morning first (Γ), morning last (Σ), evening
  first (Ξ), evening last (Ω), next morning first. A cycle is anchored on the inferior conjunction that opens it (so a lost
  station leaves a gap, never merges two cycles); the first cycle is the first whose rising falls on or after 1 January
  of the start year (shown calendar, local mean time). Spans 8 / 16 / 40 / 48 / 104 years = round(years × 365.25 /
  583.92) = 5 / 10 / 25 / 30 / 65 cycles (104 years: the Dresden table's 65 × 584 = 2 Calendar Rounds).
- **Intervals** are differences of local civil days (JDN at local mean time), like a day count. Compared with the textbook
  mean intervals 263 / 50 / 263 / 8 days (as the task gave them; e.g. Aveni, Skywatchers, 2001) and the Dresden table's
  canonical 236 / 90 / 250 / 8 (Thompson 1972, A Commentary on the Dresden Codex; Aveni 2001) shown beside them as
  schematic. Synodic mean 583.92 d (Meeus, Astronomical Algorithms ch. 36) and the canonical 584. The synodic period is
  given both from rising to rising (day counts) and from inferior conjunction to conjunction (instants).
- **8-year return**: each station's day count 5, 10, … cycles on from the first cycle, against 8 × 365 = 2920 per period
  (vague year) and against the same calendar date 8, 16, … years on (2922 Julian days per 8 years, 2920/2921 Gregorian).
  Range over every pair in the span shown too.
- **Horizon extremes**: per apparition (morning Γ→Σ, evening Ξ→Ω), Venus's topocentric declination of date each day at the
  hour of the first sighting drifting linearly to that of the last; on the extreme day and its two neighbours the
  declination is re-taken at the true moment Venus is on a level horizon (`SearchRiseSet`) and carried to the skyline by
  `Archaeo.RiseAzimuth` (refraction, centre of a point source). Circles of declination do not cross, so the extreme of
  declination is the extreme of azimuth on any skyline. Amplitude = degrees north (+) / south (−) of due east (rising) or
  due west (setting). The figure plots the four extremes of each cycle against the date with the solstice Sun's setting
  amplitude (mean obliquity) dashed for scale. The concept line cites Šprajc 1993 ("The Venus-rain-maize complex in the
  Mesoamerican world view", parts I and II, JHA 24 and Archaeoastronomy supplement 18) and 1996 (Venus, lluvia y maíz,
  INAH) and claims nothing beyond the 8-year repeat.
- **Harness values** (arcus visionis 5°, level horizon). Copán (14.84 N, 89.14 W), 10 cycles from 750 CE (Julian):
  first rising 14 Jan 751 = 9.15.19.12.11 10 Chuwen 9 Kumk'u (GMT); means 266.3 / 43.0 / 266.0 / 8.6 d (textbook 263 /
  50 / 263 / 8); synodic rising-to-rising 583.90, by conjunctions 583.68 over these 10. Northernmost evening setting of
  each 8-year block in cycle 4 of 5: 27 Apr 757 az 298.41° (dec +27.22°, 28.4° north of west), 26 Apr 765 298.37°, 25 Apr
  773 298.30°; southernmost evening about 242°, morning extremes about 65° and 114.6°. Athens, 10 cycles from 501 BCE:
  each station after 8 years 2919–2920 days (−1 / 0 against 2920; −2 / −3 against the Julian calendar). ΔT ± σ at 750
  CE (σ about 27 s): no station moves.
- **Tests** (VenusCycleTests): gapless at Copán (every station, consecutive cycles share the closing rising), intervals in
  broad ranges round the textbook means, mean of 8 synodic periods 583.4–584.4, 5-cycle return within −4…+3 days of 2920 and
  inferior conjunctions 2918.5–2920.7 apart, northernmost evening setting in the same cycle of each 8-year block, under 1°
  and 2910–2930 days apart, CSV columns.

## 2026-12-21 Persistence audit (W40)

The audit table is docs/research/persistence-audit-2026-12-21.md. Judgement calls:

- **Already safe, left alone**: the field log, survey sets and kept-photo list, the sky options and the instrument session
  (`GuardedJson`, W18/W23: an unreadable value is copied to `set-aside/` before anything is saved over it, the previous
  good copy is used, saving is refused if the copy cannot be made); the deep-look and survey image caches (temp then move,
  full PNG IEND / JPEG EOI check, a bad file deleted and fetched again); restore (safety copy, SHA-256 checked photos,
  undo stack). Settings that are only settings fall back to defaults (string switches) and have no backups, as asked.
- **Windows `preferences.dat` is the real High risk.** Unpackaged MAUI keeps every Preference, the field log included,
  in one JSON file that it rewrites in place on each change, and (per MAUI's source; not re-verified against the 10.0.20
  binary, deferred check) starts empty when that file does not parse, so the next change writes the empty set over it.
  `GuardedJson` cannot see this: the value is simply absent. Fix: `PreferencesFileGuard.Check` at the very start of
  `CreateMauiApp` (Windows only, before any Preferences read): a file that reads is copied to `preferences.dat.good`
  (temp, flushed, moved); one that does not is moved aside as `preferences.dat.bad-<UTC time>` (copied if it cannot be
  moved; never deleted) and the `.good` copy put in its place; a missing file with a `.good` copy is put back too. The
  notice goes on the field-log card (`MeasurementStore.SettingsFileNotices`, first in `Notices`). The good copy lags by
  one session: whatever changed after the last start is only in the kept bad file, which the notice says. "Reads" means
  MAUI's layout (object of share names, each an object of string or null values), so a file that parses but is not that
  layout is treated as damaged too. Not changed: the file MAUI writes after that (still in place, not atomic); a cut-off
  write during a session is caught at the next start.
- **Android SharedPreferences not guarded the same way.** Android writes the XML crash-safely itself (the old file is
  kept as `.bak` until the new one is complete), so a crash or kill cannot cut it; only damage on the flash could, and
  then Android reads it as empty. Rare enough that a second guard (XML parse at start-up, before MAUI touches it) is
  left as a possible follow-up rather than done here.
- **SiteStore** kept its existing name for a set-aside file, `sites.v1.json.unreadable-<time>`, rather than the
  `.bad-<time>` asked for (Settings and earlier tests already use it; the new Windows guard uses `.bad-`). Three gaps
  closed: the backup is rotated only from a file known to read (before, a damaged file that could not be moved aside was
  copied over the good `.bak` on the next save, then replaced: both lost); an unreadable `.bak` used as the fallback is set
  aside too before the second save could rotate it away; a damaged file that can be neither moved nor copied aside is
  never written over (`SaveRefusal`, in `LoadProblems`; saves throw `IOException` as a full disk does). When neither the
  file nor the backup reads, the single site of older versions is taken over as before (unchanged behaviour).
- **Flush before relying on a write** (`DurableFile`, `FileStream.Flush(true)`): the site list's temp file, sightline
  photos, exports and backups (so the backup's read-back check reads what is on the disk, not only the OS cache) and
  set-aside copies. Not the caches (a lost cache file is fetched again) and not MAUI's own Preferences.
- **Terrain tile cache**: a cached tile must be a whole PNG (signature and IEND chunk, the deep-look check); before, any
  file starting with the 4-byte signature was used and a truncated one made `TerrariumTile.Decode` throw, failing the
  whole terrain horizon, every time when offline. A bad cached tile is not deleted: the fresh download is moved over it.
- **Static initializers**: `NightVision.Enabled` and `ScreenDimmer.Level` read Preferences in a static initializer, where a
  throw (a value of the wrong type) would make the class unusable for the whole run; both now fall back to off (and a NaN
  dimmer level, which `Math.Clamp` passes through, to 0). Other settings read on demand were not wrapped (listed as a
  deferred check).
- Not done (out of scope): the field log's scale and save cost (separate queue item); making MAUI's own Windows write
  atomic (would mean replacing `Preferences.Default` with an own implementation).

## 2026-12-21 Sun/Moon on a landmark (W41)

"When does the Sun (or Moon) sit on that hill, in my epoch?": `AstroTool.Core/Sky/LandmarkDates.cs`, Tools card
"Sun or Moon on a landmark" (after the rise-azimuth graph) and, in the Sightline panel, "When does the Sun/Moon sit
here? ›", which opens the same card fed from the panel's fields. Judgement calls:

- **Events are found by the engine, not from a declination.** For each candidate rising (setting) the moment is
  Astronomy Engine's `SearchAltitude` for the centre's true topocentric altitude: the landmark's apparent altitude less
  Bennett's refraction (its own pressure and temperature, as the Sightline panel), less (upper limb) or plus (lower limb)
  the semi-diameter; the azimuth is the centre's at that moment and the offset is that minus the landmark's. This makes
  the Moon's parallax the night's own (topocentric), not the mean 57′ that `Archaeo.Sightline` and `WhichDays` use, and the
  Moon's semi-diameter the night's own (14.7′–16.7′, a second search after the first). The Sun keeps the mean 16.0′.
  `WhichDays`' declination route is kept for the band of declinations to search (`NeededDeclination` equals
  `Archaeo.Sightline`'s limb declinations exactly, tested) and the tests check the two give the same dates.
- **Landmark distance is not asked for.** Lunar parallax depends on where the observer stands, not on how far off the
  hill is; the engine's topocentric Moon already has it. Distance is only used, with a width in metres, to derive the
  landmark's angular width (`Landmark.AngleOf`).
- **"Stands on" is the lower limb** at the landmark's top (the whole disc sitting on it), "first or last gleam" the upper
  limb, "centre on it" the centre; in all three the test is the disc's centre within ± half the landmark's width in
  azimuth. The landmark's altitude is taken as the same across its width (a notch's floor or a peak's top); a profile
  inside the width is not modelled. Rising or setting follows from the azimuth (east of the meridian a body only rises).
- **Three ranges per date window.** Nominal: centre within the width. ±: within the width widened, for each rising, by the
  azimuth ± plus the altitude ± turned into azimuth along the body's path at that moment (linear sum, as the Sightline
  panel's box). ΔT: the same risings re-found with ΔT − σ and + σ (`DeltaT.ShiftOnThisThread`, cautious σ, every time
  built inside the scope). At a fixed UT the Earth has turned the same, so ΔT does not move sunrise times or dates (tested:
  "adds none" even at ±6086 s in 2500 BCE); for the Moon it moves the moment by minutes (−241 s / +246 s at the 2500 BCE
  standstill) and the azimuth by under an arcminute there (at its limit the Moon's declination hardly changes), more
  elsewhere in the month. A point landmark (width 0) still gets the Sun's dates: the nearer of the two days either side
  is taken (marked * in the table); the Moon gets no such fallback (its daily step is many degrees).
- **Search only near the needed declination.** The body's geocentric declination of date is sampled (Sun every 12 h,
  Moon every 6 h, segments that meet the band counted) and risings are searched only in those spans. The band covers the
  width, the ±, 1° more of azimuth, the altitude ± + 0.2°, and 0.35° (Moon: parallax and size) or 0.05° (Sun), plus the
  ΔT motion. 19 years of the Moon take about half a second.
- **Standstill flag from the mean node** (Meeus 1998 eq. 47.7): years from the major standstill = −Ω/19.341 (Ω wrapped
  to ±180°), "near" within a year. The Moon defaults to 19 years centred on the year (the 18.6-year cycle), the Sun to 1;
  at most 40 years at once.
- **Saved sightlines** are reduced at the place they were measured (their own latitude, longitude and height, pressure and
  temperature); typed values at the site shown. Only sightlines within the usual near-site distance are offered. My
  lines are not offered as landmarks: an azimuth line has no altitude, and guessing one from the skyline would put a
  number in her results she did not measure.
- CSV: "# " header (summary, site, landmark with ±, event and method, declination band, ΔT model and σ, calendar,
  reliability) and one row per rising searched near the landmark with its window number, offsets, tolerance, the ΔT
  columns and (Moon) years from the standstills.

## 2026-12-21 Performance budget (W42)

`AstroTool.Core.Tests/PerformanceBudgetTests.cs` holds the hot paths to a budget at 9000 BCE, 3000 BCE, 2026, 3000 CE and
9000 CE; numbers in docs/research/perf-budget-2026-12-21.md. Judgement calls:

- **Run by the plain `dotnet test`.** There was no trait convention; the tests carry `Trait("Category", "Slow")` so they
  can be left out (`--filter Category!=Slow`), but the plain command runs them (about 18 s). They sit in
  `AloneCollection` (parallelisation off), so they run after the parallel tests and are not timed against them.
- **Generous limits, one retry.** Ceiling about 4× the slowest epoch's median on a quiet PC; deep-time epochs within a
  factor (about 2× the largest ratio measured, at least 3) of the 2026 median, the 2026 value floored at 1 ms. A path
  over a limit is timed once more before failing: medians moved up to 30 % between runs with another program loading
  the CPU. Medians of 3–21 calls after one warm-up call.
- **Smaller than the cards' defaults where those are slow** (Curvigram 300 runs, Venus 2 cycles, Passage ± 5 days), so
  the suite stays quick; the cost is linear in each and the ratios to the defaults are in the research note.
- **Moon on a landmark gets a factor of 30**, the others 3 or 5: in deep time ΔT σ of 16–23 h widens the search band
  and 13–15 times as many risings are timed (each again at ΔT ± σ). That is the answer asked for, not a slow path; a
  whole 19-year Moon run at 9000 BCE takes 3.6 s (Release) against 0.5 s today, so W41's "about half a second" holds near
  the present only.
- **Vondrák frame-cost check answered by an A/B run**: the builds before and after (cbb007a, 5963e45) extracted with
  `git archive` into a scratch folder and given the same benchmark. Per update the Vondrák build cost about 15–20 % more,
  equally at 3000 BCE and 2026. Fixed in `LongTermFit.Build` (Vendor/AstronomyEngine/AstronomyCorrections.cs): sine and
  cosine of each basis argument once instead of once per power of the segment time. Results bit-identical
  (`LongTermFitSpeedUpTests`, values printed by 86f4a14). Per-update cost now as before the precession change; a frame
  that rebuilds the paths stays about 20 % over (7–8 ms on the PC, after 20 sky minutes or a jump): accepted.
- **Not done**: caching Earth's correction per instant (the next candidate; a few per cent at most) and any change to
  the Moon landmark search's band (it would change results).
