# Heliacal visibility: arcus visionis vs Schaefer's physical model

AstroTool offers two ways to date heliacal phenomena (Tools page, "Heliacal rising and setting"):

1. **Arcus visionis** (default, `Heliacal.Find`): the star is seen when, at the moment it is on the level horizon
   (true altitude 0°, the classical definition), the Sun is at least AV degrees below the horizon. AV defaults to
   11.5 + 1.1·m (clamped 9.5–17°). Until the 2026-12-09 audit the star was taken 1° up, which made the same AV about
   1° stricter (Sirius a day later); see `docs/ARCHAEO-AUDIT.md`, finding 3.
2. **Physical (Schaefer)** (`HeliacalPhysical.Find`, physics in `SchaeferVisibility`): every 2 minutes from
   astronomical dawn to sunrise (sunset to dusk) the model computes the object's altitude above the local skyline,
   the extinction toward it, the sky brightness in its direction (night sky, twilight or daylight, moonlight) and the
   eye's limiting magnitude against that sky. A twilight in which the object beats the limit at some moment is a
   sighting. Works for stars and the planets Mercury to Saturn.

## The physical model

| Part | Formula / source |
|---|---|
| Extinction | k = k_Rayleigh + k_aerosol + k_ozone + k_water from height, latitude, season (Sun's RA), temperature and relative humidity: Schaefer 1998 (S&T 95(5):57, VISLIMIT) and Schaefer 2000 (Archaeoastronomy XV:128–129). Or the user sets total k; the parts are then scaled to it. |
| Air mass | 1/(cos z + c·e^(−d cos z)), c and d from each component's scale height; thin-layer form for ozone (20 km). |
| Night sky | 10⁻¹³ (Schaefer units) × (0.4 + 0.6/√(1 − 0.96 sin² z)), dimmed by extinction; solar-cycle mean (the phase is unknown for ancient dates). |
| Twilight sky | 10^(−0.4(M☉ − M₀ + 32.5 − h☉ − Z/(360k))) × (100/ρ☉) × (1 − 10^(−0.4Δm)): one magnitude per degree of solar depression, brighter toward the Sun (Schaefer 1993, 1998). |
| Daylight / moonlight | Krisciunas & Schaefer 1991 (PASP 103:1033) scattering function f(ρ) and lunar magnitude vs phase angle. Sun between −3° and +4°: the smaller of twilight and daylight (as in swehel.c). |
| Eye threshold | I = C1(1 + √(C2·B))², two branches (rods: C1 = 10^−9.8, C2 = 10^−1.9; cones: 10^−8.35, 10^−5.9; B in nL, I in ft-cd) from Schaefer 1990 (PASP 102:212); the more sensitive branch wins. m = −16.57 − 2.5 log I. |
| Observer | Schaefer 1993 (Vistas 36:311) corrections: pupil vs age (D₂₃/D_age)², acuity 1/SN², monocular ×1.41, scotopic colour 10^(−0.4(1 − (B−V)/2)) for object and sky (sky B−V 0.7), scotopic extinction 1.2 × V. |
| Horizon | The object must clear the site's measured skyline (apparent altitude); extinction uses the true path above the mathematical horizon. |

Constants were cross-checked against the open C implementation in the Swiss Ephemeris (`swehel.c`, D. Koch and
V. Reijs), which follows the same papers. AstroTool's code is an independent implementation in V band.

Output per twilight (Tools page table): local time of the best moment, object apparent altitude, Sun geometric
altitude, sky brightness toward the object (mag/arcsec²), extinction, the object's magnitude at the eye, the
limiting magnitude and the margin. Each event also reports the **implied classical arcus visionis** (Sun depression
when the object is at true altitude 0 on that date), so the two methods can be compared directly.

Known simplifications: V band only; point sources only (the Pleiades are treated as one star of the given
magnitude); no "search" penalty for an observer who does not know where to look (Schaefer's model assumes one who
does); the twilight term uses the Sun's geometric altitude even when a mountain hides it; acronychal/cosmical
phenomena are not reported because they are fixed by the darkness boundary, not by the sky (Schaefer 1987); for the
same reason a star so faint (fainter than about magnitude 5) that it is only seen at the very end of astronomical
twilight gets no event.

## Validation cases

All in `AstroTool.Core.Tests/HeliacalVisibilityTests.cs` (and the arcus visionis check in
`StandstillHeliacalTests.cs`). Dates Julian, from the test output.

| Case | Source | Model | Agreement |
|---|---|---|---|
| Sirius, Memphis, 2000 BCE: arcus visionis | Gautschy 2011 (ZÄS 138): mean ≈10°, 9–11° with transparency, from Egyptian Sothic dates; Schaefer 2000 (JHA 31:149) ≈11° (as summarised by de Jong 2006) | k 0.20: 16 Jul, AV 8.9° · k 0.25: 17 Jul, 9.7° · k 0.30: 18 Jul, 10.5° · k 0.35: 19 Jul, 11.2° | Inside the published band for k = 0.22–0.35; the classical method fed the same AV gives the same morning ±1 day |
| Sirius, Elephantine vs Memphis | "observed at Cairo about 8 days after it is seen at Aswan" (Wikipedia, *Sothic cycle*; secondary) | Elephantine 11 Jul vs Memphis 17 Jul (k 0.25): 6 days | 2 days short of the quoted 8; same as the classical method (6–7 days) |
| Censorinus, Sirius 139 CE | De die natali 21.10; computed date 20 July 139 (Julian) (Wikipedia, *Sothic cycle*) | Alexandria k 0.20: 20 Jul (AV 9.2°) · 0.25: 21 Jul · 0.30: 22 Jul (AV 10.9°) | 0–2 days |
| Jupiter first morning | Ptolemy, Almagest XIII.7: AV 10°; Schoch 1924: 7.4–9.3° (tabulated by Belokrylov et al. 2011, Bulg. Astron. J. 16:50, Table 1) | Alexandria k 0.20, 11 Jul 2025: AV 10.1° | Matches Ptolemy; 1° above Schoch |
| Saturn first morning | Ptolemy 11°; Schoch 10.5–13° | 25 Apr 2026: AV 13.4° | 0.4° above Schoch's range, 2.4° above Ptolemy |
| Mars first morning | Ptolemy 11.5°; Schoch 14.2–15.5° | 8 May 2026: AV 14.4° | Inside Schoch's range |
| Venus near inferior conjunction | Ptolemy 5°; Schoch 5.2–5.8° | last evening 9 Oct 2026 6.7°, first morning 30 Oct 2026 8.3°; 2025: 8.1° / 7.9° | **Model 1.5–3° high** |
| Mercury | Ptolemy 10°; Schoch 9.5–13.2° | 12.6–15.7° at mag +1.3 to +0.1 (2026 apparitions) | **Model up to ~3° high** for faint apparitions |
| Dark-sky limit (plausibility only) | Schaefer 1993: naked-eye limits of about 6–7 | zenith, k 0.20, age 36: 21.55 mag/arcsec², limit 7.0 | Plausible |

Sanity checks also pin: Rayleigh k = 0.1066 at sea level; extinction falls with height and rises with humidity; an
older observer (75, acuity 0.7) sees Sirius 3 days later; a 7° ridge where Sirius rises delays it 2 days.

Not reproduced, for want of an accessible text: the individual dates in Schaefer 2000 (JHA) and Schaefer 1987
(Archaeoastronomy suppl. 11, Table 1, modern observations). Belokrylov et al. 2011 quote that the 1987 model–observation
differences scatter by several days (systematic offset ≈5–6 days, maximum 22 days); this is the scale of agreement to
expect from any heliacal model.

## Decision: arcus visionis stays the default

The physical model reproduces Sirius in Egypt and Censorinus' date within 0–2 days for ordinary Egyptian
extinction, and Jupiter and Mars against the ancient tables; but it runs 1.5–3° high for Venus and faint Mercury,
and its date moves about one day per 0.05 in k, an input nobody knows for an ancient sky. The arcus visionis method is
what the comparison literature (Schoch, Neugebauer, Krauss, Gautschy) uses, so it remains the default. The physical
model is offered beside it to explain a date (sky, extinction and threshold day by day) and to explore observer,
skyline and weather effects. Revisit if a planetary case with a known observed date and measured k becomes available.

## References

- Schaefer, B. E. 1985, "Predicting heliacal risings and settings", Sky & Telescope 70, 261.
- Schaefer, B. E. 1987, "Heliacal rise phenomena", Archaeoastronomy (suppl. to JHA) 11, S19.
- Schaefer, B. E. 1990, "Telescopic limiting magnitudes", PASP 102, 212.
- Krisciunas, K. and Schaefer, B. E. 1991, "A model of the brightness of moonlight", PASP 103, 1033.
- Schaefer, B. E. 1993, "Astronomy and the limits of vision", Vistas in Astronomy 36, 311.
- Schaefer, B. E. 1998, "To the visual limits", Sky & Telescope 95(5), 57.
- Schaefer, B. E. 2000, Archaeoastronomy XV, pp. 128–129 (extinction and sky-brightness formulae, as cited in swehel.c).
- Schaefer, B. E. 2000, "The heliacal rise of Sirius and ancient Egyptian chronology", JHA 31, 149.
- Schoch, C. 1924, MNRAS 84, 731 (arcus visionis tables).
- Toomer, G. J. 1984, *Ptolemy's Almagest* (XIII.7).
- de Jong, T. 2006, "The heliacal rising of Sirius", in Hornung, Krauss and Warburton (eds.), *Ancient Egyptian Chronology*, Brill.
- Gautschy, R. 2011, "Der Stern Sirius im Alten Ägypten", ZÄS 138.
- Belokrylov, R. O., Belokrylov, S. V. and Nickiforov, M. G. 2011, "Model of the stellar visibility during twilight", Bulgarian Astronomical Journal 16, 50.
- Koch, D. and Reijs, V., Swiss Ephemeris `swehel.c` (heliacal module), used only as a cross-check of constants.
