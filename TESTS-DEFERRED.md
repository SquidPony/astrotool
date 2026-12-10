# Tests to write and run after the Friday 2026-12-11 reset

Owner's rule until then: build, don't test. Each change logs the tests it needs here, one line each. Work through the
list after the reset and delete lines as they are done.

## Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)
- Sheet for M31, M42, M57, Sirius, a faint HIP star: button reads "Survey photo (download, ~100 KB)"; no download until tapped.
- Planets, Sun, Moon, Galilean moons: no survey photo button.
- Tap: "Downloading…" then the image, "N′ across · north up, east left · DSS2 colour", and the credit line under it.
- Orientation: M31's photo shows M110 upper right and M32 below the core (north up, east left); M42 shows the Trapezium.
- Field size: M57 is 10′ across, M31 3° across, a star 12′ across; the object is centred.
- Second tap on the same object (after reopening the sheet): button says "saved on this device" and the image shows with no network traffic.
- Airplane mode, cached object: image shows with "saved copy, shown offline"; uncached object: short "Needs internet" message, no crash.
- Pick another object while downloading: the old image never appears on the new object's sheet.
- Credit "Terms" link opens the STScI notice in the system browser (Windows and Android), not inside the app's web view.
- Night-vision mode: the photo is tinted like the rest of the UI (no bright white flash).
- Cache dir `<CacheDirectory>/survey` stays under 50 MB after browsing many objects; terrain cache (`terrarium`) untouched.
- Phone at dpr 3.5: image sharp at sheet width, sheet still scrolls smoothly; memory steady after 20 photos.

## Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)
- Rerun the whole Core suite (248 tests at 1.6.0): the star catalogue grew from 9,827 to 41,057 rows.
- Catalogue file: brightest first, no duplicate HIP, every V < 8.0, 8,870 stars at V <= 6.5 as before, names only on the old rows.
- `SkyScene.ExtinctionByAltitude`: 91 values, 0 at the zenith, rising steadily to the horizon, about 0.2-0.4 mag at 30 deg.
- `SkyQuality.BortleClass` and `Describe` at the class edges (8.0, 7.5, 6.0, 4.0, 2.5).
- Sky view, match on: number of stars above the horizon at limit 3, 5, 6.5 and 8 against the catalogue's own count.
- Sky view, match on: a star at 5 deg altitude disappears before the same star overhead as the limit slider falls.
- Sky view, match on, reach 2: stars between the eye limit and limit + 2 are rings, can be tapped, and open their info.
- Sky view, match on: Uranus hidden at limit 5, a ring with reach 1, and kept when it is the selected object.
- Sky view, match on: deep-sky markers hide and dim by the same limit (M31 stays at 5, M33 goes).
- Sky view, match off: the same stars as 1.6.0 at fields of 110 and 30 degrees with the chart limit at 6.5.
- Names-and-lines slider at 0, 50 and 100 %: labels, constellation lines, grid, ecliptic, paths, deep-sky markers and the
  azimuth scale fade; stars, planets, Sun, Moon and the selection mark do not.
- Skyline slider: only the skyline (and the camera-mode outline) fades; the ground still hides what is below it.
- Sliders: moving redraws without saving; letting go saves; options saved by 1.6.0 load with both opacities at 100 %.
- Phone: time to draw one frame with match on at limit 8 in the whole-sky view (41,057 stars).
- Phone: start-up time and the 5-year catalogue resend now that the catalogue is four times larger.
- Match-my-sky strip on the phone: does not cover the live-sky buttons or the object sheet's close button.

## Record performance switch (1.7.1, 2026-12-09)
- Switch off: no AstroToolPerf lines in logcat and no extra JS-to-.NET calls every 10 s.
- Switch on: one summary every 10 s while the sky view is open; first summary has the device and start lines.
- Summary numbers are sane: draws, p50 <= p95 <= max, fps only from draws under 250 ms apart, phases add up to about p50.
- Start lines after a restart with the switch on: mauiBuilt < skyPageRendered < skyInit < catalogBuild/Send < firstFrame.
- Measuring build (`build-apk.ps1 -Measure`): switch shown on with "always on in this test build", even if saved off;
  a normal build keeps the saved value and the device line has no "measuring-build".
- perf.log (file safety, run now-ish): append-only, never truncated, stops growing past 5 MB, one "==== launch" header
  per launch, survives a closed app; adb can `cat` it on a release build.
- Going to the background writes a summary within 2 s (Window.Stopped); a paused web view gives "view {}" not a hang.
- Windows: the same lines land in %TEMP%\AstroTool.log with the PERF prefix.

## Sky updates send only what changed; live sky eased (1.7.3, 2026-12-09)
- First update after opening the sky page carries everything (no `same`); later ones list unchanged parts in `same`.
- Skyline, Sun/Moon paths, track, solstice lines and extinction still draw after many updates (kept from before).
- Changing site, skyline profile, selected planet (track), archaeo switch, or crossing midnight sends the new part.
- A failed setFrame call (page reloading) makes the next update send everything.
- Real time: one update every 5 s, no visible jump of the Moon or planets, sky colour follows the Sun at dusk.
- Fast time (x60 and more), reverse time and paused: update rates as before (1 s / 0.1 s / on change, 30 s).
- Phone: frameSend p50 well below the 30-40 ms seen before; live sky fps near 60.
- Live sky: no lag that feels sluggish (60 ms easing), no spin through 360 deg when azimuth wraps at north,
  steady at the zenith; flat (table) mode turns smoothly; matching the horizon still freezes the view.
- Live sky off: the view stops following at once (no leftover easing).

## Catalogue start-up (subagent, 2026-12-09)
- Core: `SkyCatalog.BrightStars` is exactly the first rows of `SkyCatalog.Stars` (same records), all V < 6.6, next star V >= 6.6;
  `Stars` still has 41,057 rows, brightest first, field for field what the old parser gave (incl. rows with a quoted cell).
- Core: `BuildCatalogHead` + `BuildCatalogRest` unpacked (float32 RA, Dec, V, B-V columns, then int32 HIP) equal `BuildCatalog`'s
  arrays element for element at 2026, 1 CE and 3000 BCE; names carry whole-list indices; `BuildCatalogDeep` has no stars
  and the same deep-sky list as `BuildCatalog`.
- Core: `Stars` and `BrightStars` first touched from two threads at once load once each and agree.
- `SkySceneTests` catalogue test still asserts 9,000-10,000 stars: bring it up to 41,057 (it predates this change).
- Cold start, default settings: first frame shows the same stars as before; start line reads `catalogBuild(9827 stars)`
  and `catalogSend` before `firstFrame`, then `catalogRestBuild(31230 stars)` and `catalogRestSend`; `catalogStars` reaches 41057.
- Cold start with Match my sky at a binocular limit (or Settings limit above 6.6): faint stars and deep-sky markers appear
  a moment after the first frame, bright stars do not jump; tap and search of a V > 6.6 star (by HIP number) select and centre it.
- `/sky?select=M31` and `/sky?select=hip:<a V 7 star>` from a cold start centre the object (rest is sent before selecting).
- Leave the sky page and come back: nothing re-sent when complete; if left before the fainter part arrived, it arrives then.
- Time travel 2026 -> 3000 BCE and animating at 100 yr/s with faint stars shown: bright stars and figures follow the epoch
  as before, faint stars follow within one update and never vanish; paused, faint positions equal a fresh start at that date
  (Barnard's Star, 61 Cyg, Groombridge 1830 and a V 7.5 fast mover).
- A star exactly at the display limit (V 6.50, limit 6.5) is drawn as before; star colours match a screenshot of the last build.
- Deep-sky layer, figures and star names unchanged once the fainter part is in; a window minimised at start still gets
  the whole catalogue (500 ms fallback in `afterNextPaint`).
- Phone (S24 Ultra, measuring build, three cold starts): `catalogBuild` + `catalogSend` against 180 ms + 240 ms before;
  time to first full draw; no long frame when the fainter part lands.

## Earlier, still not seen on screen
- Tools › "Time here, several ways" card: layout on the phone and that it ticks each second.
