# Famous deep looks: sources (2026-12-12)

Data for the optional "Famous deep looks" sky layer (`AstroTool.Core/Sky/FamousDeepLooks.cs`). Every value below was
read on 2026-12-12 from the page named; the tests (`AstroTool.Core.Tests/FamousDeepLooksTests.cs`) check the entries
against the cross-check positions listed here.

## Licences

| Publisher | Terms page | What it says (summary) |
|---|---|---|
| ESA/Hubble | https://esahubble.org/copyright/ | Images, videos and web texts released under **CC BY 4.0**; the full credit must be shown clearly with the wording unaltered and not separated from the image; no implied endorsement; changes other than resizing/cropping should be stated. |
| ESA/Webb | https://esawebb.org/copyright/ | Same terms: "Unless explicitly stated otherwise", all images are **CC BY 4.0**; each image's own credit line (under its caption) is required. |
| ESO | https://www.eso.org/public/outreach/copyright/ | "Unless specifically noted", images are **CC BY 4.0**; credit clear and visible, wording unaltered; no implied endorsement; say what was modified (and if AI was used). |

None of the 20 image pages used carries an exception note. The app shows each picture unmodified (scaled to fit),
with "Credit: <exact line> · Licence: CC BY 4.0 (link to the licence) · <publisher> (link to the image page) (terms)".
Pictures are never bundled: each is downloaded from the publisher's CDN only when the user taps "Show the picture".

## Coordinates, frames and the position-angle convention

The publishers' image pages carry Astronomy Visualization Metadata (AVM) under "Coordinates": the picture's centre
(RA, Dec, J2000/ICRS), its field of view (width × height in arcmin) and "Orientation: North is X° left/right of
vertical". The app draws exactly that frame, so the outline on the sky is the picture the user can open.

**Sign of the orientation.** "North is X° right of vertical" means the picture's top lies X° east of north (position
angle +X); "left" means PA −X (i.e. 360 − X). Checked on two pictures whose captions say where things are:

- Stephan's Quintet (weic2208a, "North is 62.0° right"): with the top at PA +62°, NGC 7320 (SIMBAD) comes out leftmost
  and NGC 7319 topmost, as the caption says ("the topmost galaxy in the group – NGC 7319", "NGC 7320, the leftmost").
  With PA −62° NGC 7320 would be at the bottom. Test: `Stephans_quintet_frame_has_NGC_7320_leftmost_and_NGC_7319_topmost_as_the_caption_says`.
- Andromeda PHAT (heic1502a, "North is 123.5° right", 57.98′ × 18.54′): with PA +123.5° the long side runs along PA
  33.5°/213.5°, along M31's major axis (PA ~38°), and M31's nucleus falls inside the panorama's south-west end (the
  panorama runs from the bulge out along the north-east disc). With PA −123.5° the nucleus would lie 28′ off the
  strip. Test: `Object_lies_inside_the_picture("phat", …)`.
- Mystic Mountain (heic1007a, "165.5° left"): HH 901 at the top of the picture and HH 902 near the centre, as the
  caption says (consistent with both signs; kept as a check).

## The entries

Size kinds: **frame** = the published picture's own frame (AVM width × height and PA); **circle** = a diameter, said
which in the entry's SizeNote.

| Key | Name | Year | Picture (page; file used, bytes) | Centre (J2000) and frame | Source of centre/frame | Cross-check (separation in the test) |
|---|---|---|---|---|---|---|
| hdf | Hubble Deep Field | 1995 (released Jan 1996) | esahubble.org/images/opo9601c; screen JPEG, 561,768 | 12 36 49.5 +62 12 58; circle 2.7′ | SIMBAD "NAME Hubble Deep Field"; Williams et al. 1996, AJ 112, 1335 (12 36 49.4 +62 12 58). The page has no AVM. 2.7′ = the release's "width of a dime seen 75 feet away" (17.9 mm at 22.86 m = 2.69′); the WFPC2 field is L-shaped, ~160″ on a side. | Williams 1996 within 0.1′ |
| hdf-s | Hubble Deep Field South | 1998 | opo9841b; large JPEG, 2,510,449 | 22 32 51.99 −60 33 08.96; 1.18′ × 1.21′, PA 6.5° | ESA/Hubble AVM | Williams et al. 2000 WFPC2 centre 22 32 56.22 −60 33 02.7 (SIMBAD NAME HDF-S 22 32 56 −60 33.0): 0.5′ (the published picture is part of the WFPC2 field) |
| hudf | Hubble Ultra Deep Field | 2004 | heic0406a; screen, 313,355 | 03 32 38.91 −27 47 29.01; 3.10′ × 3.10′, PA 313.5° | ESA/Hubble AVM | Beckwith et al. 2006, AJ 132, 1729 / SIMBAD NAME HUDF 03 32 39.0 −27 47 29: < 0.1′ |
| xdf | Hubble eXtreme Deep Field | 2012 | heic1214a; large, 2,811,377 | 03 32 38.84 −27 47 30.11; 2.38′ × 2.08′, PA 308.8° | ESA/Hubble AVM | within the HUDF (< 0.2′ of its centre); Illingworth et al. 2013, ApJS 209, 6 |
| hlf | Hubble Legacy Field (GOODS-South) | 2019 | heic1909a; publicationjpg, 2,806,044 | 03 32 26.42 −27 47 27.56; 20.78′ × 19.19′, PA 0.1° | ESA/Hubble AVM | SIMBAD NAME GOODS Southern Field 03 32 28.0 −27 48 30: 1.1′; contains the HUDF and JADES centres |
| smacs0723 | Webb's First Deep Field (SMACS 0723) | 2022 | esawebb.org/images/weic2209a; publicationjpg, 3,153,825 | 07 23 08.56 −73 26 59.18; 2.27′ × 2.31′, PA 325° | ESA/Webb AVM | SIMBAD SMACS J0723.3−7327 07 23 13.3 −73 27 25: 0.55′, inside the frame |
| jades | JADES deep field (GOODS-South) | 2024 | esawebb.org/images/jades5; publicationjpg, 3,156,092 | 03 32 21.57 −27 51 52.42; 6.19′ × 6.04′, PA 38° | ESA/Webb AVM | JADES-GS-z14-0 (SIMBAD 03 32 19.905 −27 51 20.28, the galaxy the caption names) inside the frame |
| uncover | Pandora's Cluster, Abell 2744 (Webb UNCOVER) | 2023 | weic2305a; publicationjpg, 1,680,595 | 00 14 18.28 −30 22 44.51; 5.88′ × 4.47′, PA 42.4° | ESA/Webb AVM | SIMBAD ACO 2744 00 14 20.03 −30 23 17.8: 0.7′, inside |
| abell2218 | Abell 2218 | 2008 | esahubble heic0814a; screen, 265,490 | 16 35 51.89 +66 12 38.71; 3.16′ × 3.00′, PA 8.8° | ESA/Hubble AVM | SIMBAD ACO 2218 16 35 54.0 +66 13 00: 0.4′ |
| abell370 | Abell 370 (Frontier Fields) | 2017 | heic1711a; screen, 428,749 | 02 39 52.87 −01 34 36.59; 2.08′ × 2.32′, PA 27.9° | ESA/Hubble AVM | SIMBAD ACO 370 02 39 50.5 −01 35 08: 0.8′ |
| cosmic-cliffs | Cosmic Cliffs (NGC 3324, Carina) | 2022 | weic2205a; publicationjpg, 2,433,041 | 10 36 51.03 −58 37 12.06; 7.29′ × 4.22′, PA 103° | ESA/Webb AVM | SIMBAD NGC 3324 10 37 21.8 −58 36 54: 4.0′ (the cluster; the "cliffs" are the edge of its cavity, which is what the picture shows) |
| stephans-quintet | Stephan's Quintet (Webb) | 2022 | weic2208a; publicationjpg, 2,841,574 | 22 35 59.57 +33 57 30.24; 6.34′ × 6.08′, PA 62° | ESA/Webb AVM | SIMBAD HCG 92 22 35 57.5 +33 57 36: 0.4′; all five galaxies inside; orientation check above |
| southern-ring | Southern Ring Nebula (NGC 3132, Webb) | 2022 | weic2207b (NIRCam); publicationjpg, 2,253,092 | 10 07 01.69 −40 26 11.16; 2.42′ × 2.25′, PA 112° | ESA/Webb AVM | SIMBAD NGC 3132 10 07 01.766 −40 26 11.13: < 0.1′ |
| pillars-hubble | Pillars of Creation (Hubble 1995) | 1995 | esahubble opo9544a; large, 936,651 | 18 18 50.63 −13 49 51.76; 2.51′ × 2.47′, PA 317.7° | ESA/Hubble AVM | its centre lies inside Webb's 2022 frame |
| pillars-webb | Pillars of Creation (Webb 2022) | 2022 | weic2216b (full view); screen, 1,088,429 | 18 18 55.18 −13 51 06.26; 4.21′ × 7.30′, PA 2.6° | ESA/Webb AVM | contains the Hubble frame's centre |
| mystic-mountain | Mystic Mountain (Carina, Hubble) | 2010 | heic1007a; large, 1,646,802 | 10 44 02.38 −59 30 29.55; 1.39′ × 1.28′, PA 194.5° | ESA/Hubble AVM | SIMBAD HH 902 10 44 01.7 −59 30 32 near the centre (caption), HH 901 10 44 03.5 −59 31 02 at the top |
| westerlund2 | Westerlund 2 (Hubble 25th anniversary) | 2015 | heic1509a; screen, 327,770 | 10 24 06.50 −57 45 48.42; 7.44′ × 5.57′, PA 351.2° | ESA/Hubble AVM | SIMBAD WR 20a (in the cluster core) 10 23 58.013 −57 45 48.94: 1.1′, inside |
| phat | Andromeda Galaxy, PHAT panorama | 2015 | heic1502a; screen, 142,195 (the publication JPEG is 5.6 MB, over the cap) | 00 44 36.99 +41 35 33.81; 57.98′ × 18.54′, PA 123.5° | ESA/Hubble AVM | M31 nucleus (SIMBAD 00 42 44.330 +41 16 07.50) inside; orientation check above |
| m87-eht | M87*, first image of a black hole | 2019 | eso.org/public/images/eso1907a; publicationjpg, 413,166 | 12 30 49.423 +12 23 28.04; circle 42 µas (ring diameter) | SIMBAD M 87 (VLBI); ring 42 ± 3 µas, EHT Collaboration 2019, ApJL 875, L1 | ESO AVM 12 30 49.42 +12 23 28.04 |
| sgra-eht | Sgr A*, the Milky Way's black hole | 2022 | eso2208-eht-mwa; large, 571,188 | 17 45 40.036 −29 00 28.17; circle 51.8 µas (ring diameter) | SIMBAD NAME Sgr A* (VLBI); ring 51.8 ± 2.3 µas, EHT Collaboration 2022, ApJL 930, L12 | ESO AVM 17 45 40.04 −29 00 28.24 |

SIMBAD values were read through the CDS Sesame name resolver (vizier.cfa.harvard.edu mirror) on 2026-12-12.
The EHT pages give no usable field (AVM 0.00′); the size stored is the ring's published diameter, far below a pixel
of the sky view, so the layer shows only the diamond and name there.

## Facts (one or two sentences each)

Each entry's `Facts` restates only what its `FactsSource` says: the ESA/Hubble, ESA/Webb or ESO release text for that
picture (heic0406, heic1214, heic1909, heic0814, heic1711, heic1007, heic1509, heic1502, opo9601c, opo9841b, opo9544a,
weic2209, weic2205, weic2207, weic2208, weic2216, weic2305, the jades5 caption, eso1907, eso2208-eht-mw), plus the
Hubble Deep Field's observing dates and orbit count from Williams et al. 1996 (abstract: "ten consecutive days,
approximately 150 orbits", "from 18 to 30 December 1995") and JADES-GS-z14-0's redshift from the jades5 caption
(z = 14.32; Carniani et al. 2024, Nature 633, 318).

## Image sizes

Size used: the largest of the publisher's "large", "publicationjpg" and "screen" JPEGs that is at most about 3.2 MB
(fetched 2026-12-12 with no redirect, Content-Type image/jpeg). The cache refuses anything over 4 MB.

## Considered and left out

- **Bullet Cluster (1E 0657−56)**: the well-known composite on ESA/Hubble (opo0639a) is credited to Chandra (NASA/CXC),
  Magellan/U. Arizona and ESO WFI with no ESA/Hubble or ESA/Webb part; whether the site's CC BY 4.0 covers those
  third-party parts is not stated, so it is left out as unclear (conservative).
- **Pillars of Creation, Hubble 2014 (heic1501a)**: same field as the 1995 and 2022 pictures; a third frame at the same
  place adds clutter, not information. Could be added later.
- **CEERS, COSMOS, GOODS-N, CANDELS**: no single famous picture with published coordinates on these sites (CEERS
  weic2402a has no AVM; COSMOS heic0701f is a comparison graphic). GOODS-S is covered by the Hubble Legacy Field.
- **Hubble Frontier Fields Abell 2744 (heic1401a)**: the Webb UNCOVER picture of the same cluster is used instead.
- **JADES 2023 crop (weic2317c)**: a crop made for a dust result; the 2024 field (jades5) is the larger, record-galaxy picture.
