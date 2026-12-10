# Decisions

Newest first. Why a decision was made and when, so later sessions don't re-litigate it.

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
  | 5 Mar 1223 BCE, Ugarit 35.60°N 35.78°E | 29,506 ± 700 s | partial 0.928, sundial 13:40, Sun 38° | 30,857–31,702 s | +1.9σ (3 %); total at +2σ, sundial 13:07 |
  | 28 May 585 BCE, 40.0°N 34.5°E on the Halys (battle site unknown) | 18,213 ± 158 s | partial 0.949, sundial 18:27, Sun 8°, sets eclipsed | 19,520–21,396 s | +8σ |
  | same, Miletus 37.53°N 27.28°E | same | partial 0.981, Sun 12° | 16,090–17,711 s | −3.2σ; the path runs south-east across Anatolia at sunset |
  | 15 Apr 136 BCE, Babylon 32.54°N 44.42°E | 11,968 ± 103 s | total 2 min 48 s, sundial 08:26, Sun 35° | **11,258–12,181 s** | 98 %. Stephenson 1997: 11,210–12,140 s (from memory, not re-read) |
  | 17 Jul 709 BCE, Qufu 35.60°N 116.99°E | 20,169 ± 174 s | partial 0.993, Sun 41° | 20,282–21,217 s | +0.65σ (26 %). Stephenson: 20,230–21,170 s (from memory) |
  | 4 Mar 181 BCE, Chang'an 34.35°N 108.88°E | 12,519 ± 108 s | total 2 min 46 s, Sun 34° | 11,828–12,751 s | 98 % |
  | 2 Aug 1133, Salzburg 47.80°N 13.04°E | 1,108 ± 15 s | total 4 min 13 s | 262–1,440 s | |
  | 21 Aug 2017, Carbondale 37.727°N 89.217°W | 68.8 ± 0.05 s | total 2 min 42 s, magnitude 1.0315 | −217–480 s | NASA: 2 min 40 s and 1.0306 at greatest eclipse |

  The two limits remembered from Stephenson are 40–50 s below ours at both ends, the size of the ephemeris difference
  described next; the Royal Society page refused the fetch (403), so those two rows are not a checked comparison.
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
  of both 9 s; 3100–3000 BCE at 58°N, where ± 2σ is ± 4.6 h, 3.7 s. Runs in `Task.Run` with progress and Cancel; one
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
  standard error of ΔT extrapolated N years beyond the data: σ = 365.25 · N · √(N·Q/3 · (1 + N/N₀)) ms, with
  Q = 0.058 ms²/yr and N₀ = 1750 yr. Shown to the user: the larger of the model's figure and Huber's, with N counted
  from the ends of the observations (720 BCE, 2019): `DeltaT.CautiousSigmaSeconds`. Values: 12 min at 1000 BCE
  (SMH's), 22 min at 1500 BCE, 51 min at 2000 BCE, 2.3 h at 3000 BCE, 7.3 h at 5000 BCE, over a day before about
  8800 BCE; 32 min at 3000 CE. `DeltaT.SigmaSeconds` itself is unchanged (tests pin it).
- **How the formula was checked.** The paper is behind a paywall; I could read only its abstract (Springer page,
  2026-12-10), which says the model "predicts a standard error of 1 h" in ΔT "for extrapolation by 1,500 years from
  500 to 2000 BC". The formula and constants above are as I know them from secondary use (not re-read in the paper);
  with N = 1500 they give 4,020 s = 1.1 h, which matches. If someone has the paper, check Q and N₀ against it.
  Huber anchors at 500 BCE; we anchor at 720 BCE, the start of the SMH spline (12% less at 2000 BCE).
- **What ΔT moves (wording in the app).** The user picks a clock time (UT side). An error in ΔT shifts the instant of
  uniform time, so the Moon's place at that clock time moves by σ × 0.549°/h and the Sun's by σ × 0.041°/h; and an
  event fixed by orbital motion (eclipse, phase, conjunction) falls at a clock time uncertain by σ, when the Earth is
  turned by σ × 15.04°/h. Not moved: sunrise, sunset and star risings on the local clock, rising and setting
  directions of Sun and stars, declinations (solstices, lunar extremes, standstill limits), star positions.
- **Why 15 minutes for the caution.** The Moon moves a quarter of its width (0.14°) and the Earth turns 3.8°: about
  where an occultation, a close conjunction or an eclipse at the horizon starts to change. It puts the caution from
  about 1300 BCE back and from about 2600 CE on. Earlier dates with a smaller error show nothing, to keep the notice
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
- **Not done:** moonlight does not dim it (the stars' limit ignores the Moon too; do both together if wanted);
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
