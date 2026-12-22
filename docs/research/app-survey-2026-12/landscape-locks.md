# Landscape layout, orientation lock, sky-mode lock, full screen: how other apps do it

Research for AstroTool, 2026-12-17. Research only: no repository was changed.

**Limits on sources.** The shared web-search budget ran out partway through. Facts marked
[src] come from a page or source file I read. Facts marked [unverified] are general knowledge
I could not confirm before the budget ran out. Help pages for Sky Guide, SkyView, Night Sky,
Sun Surveyor and PhotoPills say little or nothing about layout, and some refused fetches (403),
so those entries are thin.

**Already in AstroTool (found while checking, branch feat/make-functional).** Another session
already added parts of this today:
- `AstroTool/Services/ScreenSettings.cs`: orientation Auto/Portrait/Landscape, using
  `Portrait` and `SensorLandscape`, plus full screen through `WindowInsetsControllerCompat`,
  `BehaviorShowTransientBarsBySwipe`.
- `Platforms/Android/MainActivity.cs`: applies those settings in OnCreate and OnResume, and
  re-hides the bars in OnWindowFocusChanged.
- `SensorService.LiveMode`: auto/window/table/overhead, with a picker in `Home.razor` and
  `SettingsPage.razor`. Auto uses hysteresis (overhead at alt > 72°, held while > 60°; table
  at alt < -65°).

So most of the point-by-point findings below confirm that design or refine it. The landscape
chrome is the part still open.

---

## 1. Per-app notes

### Sky Map (open source, github.com/sky-map-team/stardroid): the most useful reference
I read the source with `gh api`.
- **v1 orientation:** the manifest has `DynamicStarMapActivity`
  `android:screenOrientation="nosensor"`, `configChanges="keyboardHidden|orientation"` [src].
  v1 never rotates. The v2 sensor code explains why: "v1 never needed this — it pinned its
  activities" to the natural orientation, so the sensor matrix never had to be remapped [src].
- **v1 full screen:** `FLAG_KEEP_SCREEN_ON | FLAG_FULLSCREEN` on the window [src].
  `activities/util/FullscreenControlsManager.java` [src]:
  - A single tap on empty sky (`GestureInterpreter.onSingleTapUp`) toggles all controls,
    the action bar and the system bars. A tap on an object opens its info card first and
    does not toggle.
  - On launch the controls "flash" for 1000 ms, then hide, "to briefly hint to the user that
    UI controls are available".
  - Touching a control restarts a 1000 ms auto-hide (`AUTO_HIDE_DELAY_MILLIS = 1000`).
  - Hiding sets `View.GONE` on the button groups. 300 ms later it applies `IMMERSIVE_STICKY |
    HIDE_NAVIGATION | FULLSCREEN | LOW_PROFILE` (the legacy flags).
- **v1 layout** (`res/layout/skyrenderer.xml`) [src]: a full-screen GL view with overlays
  only.
  - A vertical **layer rail on the left edge**, centred: stars, constellations, DSOs,
    planets, meteors, grid, horizon, as icon toggles on a translucent sidebar background with
    a 500 ms fade.
  - A single **Manual/Auto toggle** at the bottom right.
  - The search bar and time-travel player appear only while in use, at the top.
  - Nothing sits along the bottom edge.
- **v1 auto/manual (sensor) mode** [src]:
  - The toggle is a preference button. Double-tap in manual mode toggles horizon
    auto-levelling.
  - **Every start resets to auto mode.** The code comment says "users seem to get stuck in
    manual mode and can't find their way out."
  - Devices without an accelerometer and magnetometer are forced to manual, and the toggle
    is hidden.
- **v1 "View direction" setting** [src, strings.xml]: "Rotate horizon by 90 degrees (for
  devices with forced landscape) or use pointer mode for the screen to show what the top of
  the phone is pointing at". Pointer mode is a third pose: you aim the phone's top edge, as
  along a telescope tube.
- **v2 (2026 Compose rewrite)** [src]:
  - Rotates, and remaps the rotation-vector matrix by `Surface.ROTATION_*` on every sample, so
    "screen-up stays up in landscape".
  - Uses `WindowCompat.setDecorFitsSystemWindows(window,false)`, a fullscreen theme,
    `isNavigationBarContrastEnforced = false` and `FLAG_KEEP_SCREEN_ON`.
  - `MapChrome.kt` is a **three-zone chrome**:
    - Zone A is a layer rail on the left edge.
    - Zone B is the primary actions in a column centred on the right edge.
    - Zone C is the HUD and AR panel at the top right. The top centre is reserved for the
      time-travel chip.
  - Each zone hides by **sliding toward its own edge**. The doc says a plain cross-fade
    "leaves a bare starfield and teaches nothing", while the slide shows where the controls
    went.
  - Tap-to-show and auto-hide carry over from v1. The chrome is hidden entirely during a
    search.
  - The rail sits in a translucent pill (~60% scrim, hairline outline). Touch targets are
    48 dp, with a ~36 dp visual pill.
  - The rail budget (docs/design/ux-polish.md): "Landscape is the binding constraint: on a
    ~393 dp-tall landscape phone only about seven 48 dp slots fit". Each rail item is therefore
    `always`, `ifroom` or `never` (sheet-only), the Android action-bar overflow idea. New
    layers default to `never`.
  - Landscape is detected as `containerSize.width > height`.
  - Cutout bug fixed in v2: under a fullscreen theme `statusBarsPadding()` resolves to ~0, so
    the time-travel player slid under the notch. The fix was `displayCutoutPadding()`, or
    `WindowInsets.safeDrawing` for top bars.

### SkySafari 7 (Simulation Curriculum)
- **Toolbar** [src, user guide]: a bottom toolbar, configurable in Settings › Appearance &
  Behavior › Configure Toolbar. On iOS, "5 buttons visible on your phone in portrait mode, or
  10 buttons visible in landscape". So landscape keeps the bottom bar and fills it with more
  buttons. On Android the toolbar scrolls sideways.
- **Removed full-screen option** [src, community]:
  - SkySafari 5 had **"Toolbar in Landscape"**: when off, the toolbar disappears in
    landscape and the chart goes full screen.
  - SS6 had a small "^" button above the toolbar to hide it. Users report "It was removed in
    SS7" and ask for it back in the SS7 feature-request thread.
  - One Android user reported that long-pressing Back hid the toolbar (unofficial).
- **Allow Auto Rotation** [src]: an in-app setting. When off, "all views stay in portrait";
  on iPad it overrides the hardware rotation lock.
- **Compass/AR** [src]:
  - A compass button at the top right (iOS) or in the toolbar (Android), with a setting to
    hide it.
  - **Tilt to Use Compass**: tilting the device up enters compass mode, touching the screen
    leaves it. It also turns off when a telescope connects or locks on.
- **Complaints** [src, support community]:
  - On a Galaxy S22 Ultra "the slightest movement will activate 'Tilt to use Compass'".
  - Zooming in turns the compass off, so it must be re-enabled for each object.
  - One user got a refund because compass mode was too jittery.
  - The vendor's advice is to switch Tilt to Use Compass off and use the button. This is the
    clearest evidence that **automatic switching needs an off switch**.
- Overlays such as coordinates/FOV, zoom buttons and the info button each have show/hide
  settings [src].

### Stellarium Mobile / Plus (Stellarium Labs)
- **Sensor Mode** [src, FAQ text via search; v1.8.0 notes]: needs a magnetometer. A **mini
  compass at the bottom centre** shows the cardinal points and doubles as the button that sets
  Sensor mode to "Auto". There is also Menu › Settings › Sensors.
- The 1.8.0 release redesigned the Menu and Search button for "less distractions during
  observations" [src].
- RASC's 2022 product comparison lists a **"full-screen override"** in Plus › Advanced
  settings [src, search snippet]. Its behaviour isn't documented.
- No landscape-specific layout is documented. A review mentions toggling sensor control on
  and off [src].

### Stellarium Web (open source, stellarium-web-engine `apps/web-frontend`)
- Bottom bar of toggle buttons (constellations, art, atmosphere, landscape, grids, DSOs,
  night mode) plus a **Fullscreen** button (Fullscreen API) [src].
- That button is `hidden-xs-only`, so phones don't get it, and on phones location and time
  collapse to icons (`hidden-sm-and-up`) [src].
- No device-orientation sensor mode in the web front end [src, by grep].

### Star Walk 2 (Vito)
- **Star Spotter** [src, manual PDF]: "tilt your device up and the Star Spotter function will
  be activated… To turn off this function, simply tap the display." The FAQ says the same.
- **AR camera**: tilt toward the sky, then tap the camera icon (top right). Tap again, or X,
  to return.
- A tutorial puts the compass icon at the top left [src, search snippet].
- **Orientation**: "you can seamlessly switch your device from portrait to landscape", but
  finger-drag panning "will only work in portrait mode" (AppAdvice review) [src].
- **Complaints**:
  - A tapped constellation's artwork "appears and obstructs my view" [src].
  - A 2014 Mac Observer piece is titled "Star Walk 2 for iOS Suffers a Myriad of User
    Interface Flaws" [src, title only].

### Sky Guide (Fifth Star Labs)
- [src, store text] Starts on the view of the sky overhead. **Swiping, or tapping the
  compass icon, turns it into a viewfinder** that follows the device. The camera icon in
  compass mode turns on AR.
- A Space.com review says it works in **both portrait and landscape** [src, search snippet;
  the page returned 403].
- No documented flat/table mode or hide-UI toggle.

### SkyView (Terminal Eleven)
- Purely AR, with the phone as a "window". It keeps the horizon level whatever the phone's
  roll [src, MacRumors forum].
- Reviews **ask for what AstroTool's table mode provides** [src, App Store review text via
  search]:
  - "hold the phone flat like I'm texting and see a real time view".
  - A way to "pan across the sky without needing to move your phone".

### Night Sky, Sky Tonight, Star Chart, PhotoPills (thin sources)
- Night Sky: Sky View moves by finger or device; buttons at the upper right switch views, including a "Compass mode" [src, manual snippet]. No landscape details.
- Sky Tonight: Space.com lists "won't rotate into landscape" as a drawback; Star Walk 2 and Star Chart (praised for rotating into landscape) do [src, snippets]. Users expect landscape.
- PhotoPills: Night AR guide page returned 403; the guide has Night AR, Settings and "Visual calibration" sections [src, index]. No layout details.

### PeakFinder (mountains, AR)
- [src, peakfinder.com/support] "PeakFinder works in the portrait mode only."
- Compass/AR needs a gyroscope plus a compass, and the camera button is hidden without them.
  The compass calibrates from a "flat '8' icon below the compass".
- [src, search snippet of the same support page] "**Holding the device upright automatically
  aligns the panorama with the compass direction. Holding the device flat lets you adjust the
  panorama manually with touch gestures.**" This is the closest non-astronomy analogue to an
  automatic window/table switch, done by pose and without a button.

### Sun Seeker (closest to Sun Surveyor; Sun Surveyor's own help wasn't reachable)
- **Flat view**: the main screen is a flat compass, with the phone lying flat.
- **3D/camera view**: always starts in compass mode.
- A **compass/gyroscope icon on the bottom toolbar** switches to "gyroscope-only" mode, where
  you set the heading by dragging and the gyro holds it. That avoids magnetometer jumps
  [src, FAQ].
- Gyro mode is **not remembered** between visits because of drift, and switching back to
  compass can "jump" the heading [src].
- Sun Surveyor is marketed with a "3D Compass" and a "Live View" (camera) [src, store text],
  but how you switch between them is undocumented.


### Google Maps (Lens in Maps / Live View)
- [src, support.google.com/maps/answer/9332056] "When you tilt your device, you can switch
  between Lens in Maps and the 2D map view… Tilt your device to a vertical position" to go
  back to Lens. Live View can be turned off in Settings › Navigation › Walking options.
- This is the mainstream version of **switching modes automatically by pose, with a setting
  to switch it off**.

### Camera apps [unverified, general knowledge]
- Pixel Camera, Samsung Camera and iOS Camera keep the activity in portrait. The shutter row
  stays on the same physical edge, and when the phone turns only the icons and labels rotate
  in place.
- This avoids a relayout (and a jumping preview) during a held-up, moving pose. Shutter and
  mode controls sit on the short edge (bottom in portrait, which is the right side when held
  landscape).

---

## 2. Patterns ranked for an expert holding the phone up at night

1. **Tap empty sky to hide or show all chrome, with system bars hidden too** (Sky Map
   v1/v2). Zero chrome is the real answer to "less sky taken up".
   - Make a tap on an object win over the toggle.
   - Hide by sliding each group toward its own edge (Sky Map v2's reasoning).
   - Show a 1 s flash on first entry, as a hint.
   - For an expert, make auto-hide optional or slow (Sky Map's 1 s is aggressive): for
     example "hide after 4 s / never".
2. **In landscape, controls go to the two short edges, never a bottom bar.**
   - Use a slim translucent vertical rail on one side (layers) and a column of primary
     actions on the other, centred vertically where the thumbs rest. Readouts go as small
     text in a top corner.
   - Give each item a priority: always / if room / overflow (Sky Map v2's budget is about 7
     × 48 dp slots on a ~393 dp-tall landscape phone).
   - This matches Android's own guidance: "Medium sizes can use the nav rail", and height
     < 480 dp covers 99.78% of landscape phones.
   - Note that Google's `NavigationSuiteScaffold` default still picks a *bottom bar* when
     height is compact. Override that for a sky view.
   - SkySafari's approach (keep the bottom bar, put 10 buttons on it) is the counter-example
     users complained about. SS5's "Toolbar in Landscape: off" was asked for again in SS7.
3. **An explicit sensor-mode lock, with Auto as an option and the mode always visible.**
   - SkySafari's tilt-to-compass misfires (S22 Ultra) and Sky Map's "stuck in manual" show
     two failure modes. Auto with no off switch misfires. A hidden lock strands people.
   - So keep a small always-visible mode chip (for example "Auto: table" / "Locked:
     window"), even when the rest of the chrome is hidden, or flash it whenever the mode
     changes. Opening its picker should take one tap.
   - Use hysteresis in Auto (AstroTool already does). Haptics or a brief label when Auto
     switches would also help.
   - Don't let pan or zoom silently drop the lock. In SkySafari zoom kills the compass, and
     users dislike it.
4. **An in-app orientation lock: Auto / Portrait / Landscape, with Landscape on either side**
   (SkySafari "Allow Auto Rotation"; Sky Map v1 always portrait; PeakFinder portrait only;
   Sky Tonight criticised for no landscape).
   - Add a **"lock as it is now"** quick action (`ScreenOrientation.Locked`) next to the
     mode chip, so the user can freeze rotation mid-session without opening Settings.
5. **Camera-app style for Live View** [unverified pattern]: hold the layout still and rotate
   only the glyphs when the phone turns. It suits AR, where a relayout mid-pan is jarring.
   It costs more to build than 1–4, so it's optional.
6. **Pose-based Auto that keeps the user's last choice** (PeakFinder upright vs flat; Google
   Maps tilt; Star Walk "tilt up, tap to stop").
   - Keep the choice between sessions (an expert sets it deliberately).
   - Make the escape from any mode one visible control. Sky Map resorted to resetting every
     launch because its escape was hard to find.
7. **True full screen with transient bars.** Hide both bars, and let an edge swipe show them
   briefly over the content (`BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE`). Keep the screen on.
   Draw the sky under the cutout but keep controls out of it.

Lower value for this user: SkySafari-style customisable toolbar contents (useful later,
expensive), and Stellarium Web's fullscreen button (a web/desktop concern).

---

## 3. Android platform guidance

### Immersive mode [src: developer.android.com/develop/ui/views/layout/immersive]
```kotlin
val c = WindowCompat.getInsetsController(window, window.decorView)
c.systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
c.hide(WindowInsetsCompat.Type.systemBars())   // or statusBars() / navigationBars()
c.show(WindowInsetsCompat.Type.systemBars())
```
- Transient bars "overlay your app's content, might have some degree of transparency, and
  are automatically hidden after a short timeout". This is the right behaviour for a sky
  view because nothing relayouts.
- `BEHAVIOR_SHOW_BARS_BY_TOUCH` reveals the bars on any touch. Wrong for a sky app.
- Google's caution: use immersive "only when the benefit to the user experience goes beyond
  simply using extra screen space". A dark-adapted sky view qualifies; settings pages don't.
- In desktop windowing the caption bar is always visible. Use `systemBars()`, which includes
  it, for insets.

### Display cutouts [src: …/views/layout/display-cutout]
- If the app targets SDK 35+ on Android 15+, every non-floating window is treated as
  `LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS`. The DEFAULT, SHORT_EDGES and NEVER values are
  reinterpreted as ALWAYS, so content always draws into the cutout.
- Read the cutout from `WindowInsetsCompat.getDisplayCutout()` / `Type.displayCutout()`.
- Advice from the page:
  - Don't put fine-touch controls in the cutout area.
  - Apps that move in and out of immersive mode should use always/shortEdges/never.
    DEFAULT makes content "move up and down during transitions".
- In landscape the cutout is on the left or right **short edge**. That is exactly where an
  edge rail goes, so pad the rail by the cutout inset on that side only.

### Edge-to-edge in Android 15/16 [src: behavior-changes-16]
- Targeting API 35 enforces edge-to-edge. Targeting 36,
  `windowOptOutEdgeToEdgeEnforcement` "is deprecated and disabled".

### Orientation in Android 16 [src: behavior-changes-16 and the `<activity>` reference]
- For apps targeting API 36, `screenOrientation` and `setRequestedOrientation()` are
  **ignored on displays with smallest width ≥ 600 dp** (tablets, foldable inner screens):
  portrait, landscape, sensorLandscape, userLandscape and the rest.
- Exempt: games (`appCategory`), screens < sw600dp (i.e. phones), and users who opt in through
  the device's aspect-ratio settings.
- A temporary opt-out exists:
  `<property android:name="android.window.PROPERTY_COMPAT_ALLOW_RESTRICTED_RESIZABILITY" android:value="true"/>`.
  It stops working at target 37.
- **Consequence:** the orientation lock works on phones only. On a tablet or unfolded
  foldable, show "Not available on this screen" rather than a lock that silently does
  nothing.

### Orientation values that matter [src: `<activity>` reference]
- `sensorLandscape`: "either normal or reverse landscape based on the device sensor. **The
  sensor is used even if the user has locked sensor-based rotation.**"
- `userLandscape` (API 18): the same, but respects the user's rotation preference.
- `portrait`: upright only. `sensorPortrait` allows upside-down, where the device permits it.
- `locked` (API 18): "Locks the orientation to its current rotation, whatever that is." This
  is the "freeze now" action.
- `fullUser`: follows the system auto-rotate lock; otherwise all 4 orientations.
- `nosensor`: ignores the sensor (Sky Map v1's choice).
- `unspecified`: the system decides (the right "Auto").

### Navigation in compact height [src]
- Window size classes: compact height is < 480 dp, which is 99.78% of phones in landscape.
  There, "two pane layouts are not practical".
- Android design guide: "Medium sizes can use the nav rail or horizontal navigation items."
- `NavigationSuiteScaffold` default: "Navigation bar if the width or height is compact". So
  Google's stock component still puts a bottom bar on landscape phones, and a sky view should
  override it with `layoutType`.

---

## 4. .NET MAUI 10 how-to (Android)

### Locking orientation at runtime
`Platform.CurrentActivity.RequestedOrientation` with `Android.Content.PM.ScreenOrientation`
is the community-standard approach (Microsoft Q&A) [src]. AstroTool already does this:
```csharp
#if ANDROID
var want = mode switch {
    "portrait"  => Android.Content.PM.ScreenOrientation.Portrait,
    "landscape" => Android.Content.PM.ScreenOrientation.SensorLandscape, // either side, ignores system lock
    "locked"    => Android.Content.PM.ScreenOrientation.Locked,          // freeze current rotation (API 18+)
    _           => Android.Content.PM.ScreenOrientation.Unspecified };
if (Platform.CurrentActivity is { } a && a.RequestedOrientation != want)
    a.RequestedOrientation = want;
#endif
```
Notes:
- `MainActivity` already declares `ConfigurationChanges = ScreenSize | Orientation | …`, so a
  rotation (or a lock flipping the screen) does **not recreate the activity**. The
  BlazorWebView and its state survive, and the page only gets a resize. Keep it that way.
- **Auto vs the system lock.** `Unspecified` follows the system auto-rotate switch.
  `SensorLandscape` overrides it. Decide whether "Auto" should mean "follow the phone even
  if system rotation is locked" (`FullSensor`) or "follow the system setting"
  (`Unspecified`/`FullUser`). Experts usually expect the app setting to win.
- **Sensor maths must follow display rotation.** With SensorLandscape the display can be at
  90° or 270°. Sky Map v2 remaps the rotation matrix by `Surface.ROTATION_*` on every sample.
  - Check that AstroTool's attitude code reads the current display rotation, natively from
    `Display.Rotation` or in JS from `screen.orientation.angle`, and doesn't assume 90°.
  - Test both landscape sides, and portrait while the lock is Portrait and the phone is
    physically sideways.
- **Android 16 / API 36 on sw ≥ 600 dp:** the lock is ignored (see §3). .NET 10 for Android
  targets API 36 by default [unverified]; check `TargetSdkVersion` in the csproj or manifest.
- For iOS (later): Plugin.Maui.DeviceOrientation offers `LockOrientation`/`UnlockOrientation`
  [src, NuGet listing]. It needs an AppDelegate change.

### Hiding the system bars
- The pattern in `ScreenSettings.ApplyBars` matches the Android docs (§3): `WindowCompat.
  GetInsetsController(window, window.DecorView)`, `BehaviorShowTransientBarsBySwipe`,
  `Hide(WindowInsetsCompat.Type.SystemBars())`.
- The Microsoft Q&A answer for MAUI also calls `WindowCompat.SetDecorFitsSystemWindows(Window,
  false)` first [src, snippet]. On API 35+ that is already the case.
- **Re-hide triggers** (bars come back after dialogs, permission prompts, the soft keyboard,
  and returning from other apps):
  - `OnWindowFocusChanged(true)` and `OnResume` are already covered.
  - The keyboard is the usual leftover. After search closes, call `ApplyBars` again from the
    page, e.g. a JS interop "keyboard closed / search closed" callback, or a
    `ViewCompat.SetOnApplyWindowInsetsListener` that re-hides when `Type.Ime()` goes from
    visible to hidden [pattern from the Android docs listener; not tested in MAUI].
- Don't use the deprecated `SystemUiVisibility` flags (Sky Map v1 still does).
- Keep the screen on in the sky view only: `DeviceDisplay.Current.KeepScreenOn = true` on
  entry, `false` on leave. Sky Map sets `FLAG_KEEP_SCREEN_ON` for the whole map activity.

### SafeAreaEdges in MAUI 10 [src: learn.microsoft.com …/safe-area?view=net-maui-10.0]
- New in .NET 10, on ContentPage, Layout, ScrollView, ContentView and Border.
- Values:
  - `None`: edge-to-edge.
  - `SoftInput`: keyboard only.
  - `Container`: system bars **and notches**, but not the keyboard.
  - `All`.
  - `Default`.
- **Breaking change:** in .NET 10 a `ContentPage` on Android defaults to `None` (it was
  effectively Container in .NET 9). Layouts default to `Container`. With
  `WindowSoftInputModeAdjust.Resize` you may need `SafeAreaEdges="All"`.
- **Gotcha for AstroTool:** `MainPage` sets `SafeAreaEdges = new
  SafeAreaEdges(SafeAreaRegions.Container)` for the whole BlazorWebView.
  - Container includes the display cutout. In landscape that likely pads one whole side of
    the sky by the cutout width, a black strip, even when the bars are hidden. In portrait it
    pads the top [inferred from the docs; verify on the phone].
  - For a true full-screen sky, set the page (and any wrapping Grid) to
    `SafeAreaEdges.None` while full screen is on. Then hand the insets to the web layer so
    only the *controls* avoid the cutout, nav bar and status bar.
  - Read them in an insets listener (`insets.GetInsets(Type.SystemBars() |
    Type.DisplayCutout())`). Convert px to CSS px by dividing by `Resources.DisplayMetrics.
    Density`. Push them as CSS variables, e.g.
    `document.documentElement.style.setProperty('--inset-left', …)`. Re-push on each change
    (rotation, bars shown or hidden).
  - Rely on this rather than `env(safe-area-inset-*)`. Chrome documents those for Chrome on
    Android from version 135 with `viewport-fit=cover` [src], but I found no confirmation
    that Android **WebView** fills them in.
  - Keep `Container` (or `All`) for the non-sky pages (settings, lists), where bars showing
    is fine.

---

## 5. Concrete suggestions for AstroTool's landscape sky view (from the above)

1. **Use a compact-height layout trigger** in CSS:
   `@media (orientation: landscape) and (max-height: 480px)`, matching Android's compact
   height. In it:
   - Move the bottom tab bar into a **narrow vertical rail on one short edge** (icons only,
     ~48 dp wide).
   - Move the sky-view actions (mode chip, camera, search, time) into a **column on the other
     edge**.
   - Collapse multi-line readouts into one small line in a top corner.
   - Use translucent pills with no solid bars.
2. **Make tap-empty-sky toggle all chrome** (rails, readouts, tabs) together with the system
   bars. Slide each group toward its edge. Show a 1 s flash when the view opens. Add an
   optional auto-hide (off / 4 s / 8 s) in Settings › Screen.
3. **Keep a tiny always-visible mode chip** (e.g. "Auto · table", "Window 🔒") that survives
   hide-chrome. Make it flash on every Auto switch and open the four-way picker that's
   already there. Add **"Freeze rotation here"** (`ScreenOrientation.Locked`) to the same
   popover.
4. **Draw the sky edge to edge** (`SafeAreaEdges.None` on the sky page in full screen). Inset
   only the controls, using native insets passed as CSS variables. Pad the rail on the
   cutout side.
5. **On sw ≥ 600 dp, hide or disable the orientation options** with a one-line reason
   (Android 16 ignores them).
6. **Test matrix:**
   - Portrait lock while held sideways; landscape on both sides.
   - Auto with the system rotation lock both on and off.
   - Search (keyboard) followed by the bars re-hiding.
   - Permission dialog followed by re-hiding.
   - Cutout on the left and on the right.

---

## Sources
- Sky Map source (github.com/sky-map-team/stardroid, read 2026-12-17): v1 `FullscreenControlsManager.java`, `DynamicStarMapActivity.java`, `GestureInterpreter.kt`, `skyrenderer.xml`, manifest, `strings.xml`; v2 `ui/MainActivity.kt`, `map/MapChrome.kt`, `sensors/SensorOrientationSource.kt`, `docs/design/ux-polish.md`, `screens-and-startup.md`.
- Stellarium Web: stellarium-web-engine `apps/web-frontend/src/components/bottom-bar.vue`, `toolbar.vue`.
- SkySafari: userguide.skysafariastronomy.com (appearance-and-behavior-help, sky-chart-help-ios); support.simulationcurriculum.com (SS5 Appearance, SS7 feature requests, tilt-to-compass threads).
- Stellarium Mobile: stellarium.com/blog/update-1-8-0; Labs FAQ and RASC comparison PDF (snippets). Star Walk 2: starwalk.space/assets/starwalk2_manual_en.pdf; AppAdvice review (snippet).
- PeakFinder: peakfinder.com/support. Sun Seeker: ozpda.com/sunseeker/faqs.html. Google Maps: support.google.com/maps/answer/9332056.
- Space.com reviews (Sky Tonight, Sky Guide, Star Chart) and SkyView App Store reviews: search snippets only (pages 403).
- developer.android.com: views/layout/immersive; views/layout/display-cutout; about/versions/16/behavior-changes-16; manifest activity-element (screenOrientation); adaptive/use-window-size-classes; adaptive-apps/guides/build-adaptive-navigation; design/.../layout-and-nav-patterns.
- learn.microsoft.com/dotnet/maui/user-interface/safe-area?view=net-maui-10.0; Microsoft Q&A threads on MAUI orientation lock and fullscreen (snippets); developer.chrome.com/docs/css-ui/edge-to-edge.
