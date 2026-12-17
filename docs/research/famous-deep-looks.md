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

## Roman Space Telescope first images (added 2026-12-16)

NASA released the first images from the Nancy Grace Roman Space Telescope on 7 December 2026 (15:30 EST): seven
products, six of them pictures from the Wide Field Instrument (WFI) and one a video sequence from the Coronagraph
Instrument. Read on 2026-12-16 from https://science.nasa.gov/mission/roman-space-telescope/first-images/ ,
https://www.stsci.edu/roman/news-and-events/roman-first-images and the six STScI image pages below.

**What they are.** Finished colour mosaics made by STScI and Caltech/IPAC from WFI exposures taken 8 October to
10 November 2026, during the commissioning period after the 30 August 2026 launch (Orion: "during an opening in the
commissioning schedule"; the LMC was "targeted for calibration purposes"). NASA calls them "first images" that
"preview Roman's planned surveys"; the STScI caption for Abell 3128 says "Roman's first science images". Wikipedia's
lead calls them "first raw images", which they are not (they are filter composites with assigned colours); it also
says full science operations begin 1 January 2027 (NASA's Beta Carinae page: "once the telescope begins full science
operations by January 1, 2027"). The entries say: one of Roman's first images, taken during commissioning, before
science operations.

### Licence

| Publisher | Terms page | What it says (read 2026-12-16; "Last reviewed: October 30, 2026") |
|---|---|---|
| STScI (the image pages' "Permissions: Content Use Policy") | https://www.stsci.edu/copyright | "Unless otherwise specifically stated, no claim to copyright is being asserted by STScI and material on this site may be freely used as in the public domain in accordance with NASA's contract. However, it is requested that in any subsequent use of this work, NASA and STScI be given appropriate acknowledgement." Material by other individuals or institutions may be copyrighted (and then carries a notice). No implied endorsement by STScI. |
| NASA | https://www.nasa.gov/nasa-brand-center/images-and-media/ | NASA content is generally not subject to copyright in the United States; may be used for educational or informational purposes including web pages; NASA should be acknowledged as the source; no implied endorsement; the NASA insignia is protected. |

Outcome: **usable**. All six pictures are credited only to NASA, STScI and Caltech/IPAC (the Roman Science Support
Center at IPAC, NASA-funded) and their staff; none of the six pages carries a copyright notice or a third-party
credit, and each JPEG's own metadata says `UsageTerms: http://stsci.edu/copyright/`. Redistribution in a free app is
allowed; a credit is requested, and the app shows the full credit line, "Public domain (credit requested)" linked to
the STScI policy, the image page and the terms. As before nothing is bundled: the picture is fetched from STScI's
image host on tap. No NASA or STScI logo is used.

### Frames: from each JPEG's own WCS

The STScI pages' "Fast Facts" give an object position and approximate dimensions but no orientation, so they are
not used for the frame. Each downloadable "full" JPEG carries AVM metadata (XMP) with a full TAN world coordinate
system: `Spatial.ReferenceValue` (RA, Dec of the reference pixel, ICRS), `Spatial.ReferencePixel`,
`Spatial.ReferenceDimension` (the full-resolution size in pixels), `Spatial.Scale` (degrees per pixel; 3.0556e-5 =
0.11 arcsec, the WFI pixel) and `Spatial.Rotation`, with `Spatial.Quality: Full`. Read from the 2000-pixel JPEGs with
a script on 2026-12-16.

- **The reference pixel is not the centre** (Orion's is 47 arcmin from it, the Milky Way core's 1.8 degrees), so the
  centre was computed: pixel ((W+1)/2, (H+1)/2) through the WCS (CD matrix = scale and rotation in the FITS CROTA2
  sense, which reproduces the `Spatial.CDMatrix` the files give), then the TAN deprojection.
- **Size** = ReferenceDimension x |Scale| (width x height of the whole published frame, which includes the black
  corners the mosaic does not cover).
- **Position angle of the picture's top** = direction of the +y axis at the centre, east of north, computed
  numerically through the WCS. It equals -Rotation at the reference pixel and differs from that by up to 1 degree at
  the centre of the largest mosaic (meridian convergence).
- **Checked against the sky**: each JPEG was resampled north-up with this WCS and compared by eye with a survey
  cutout of the same centre and field (CDS hips2fits, DSS2 colour; 2MASS colour for the Milky Way core). All six
  match in place, scale and turn: Fornax A (NGC 1317 north of NGC 1316, the bright star to the south-west), Orion
  (M43 north of the Trapezium), Abell 3128 (the bright star east of centre), Carina (Gum 31 at the centre, the
  Carina Nebula's edge to the east), the LMC bar's two emission arcs, and the dark clouds across the Milky Way core.
- **Abell 3128's cropped JPEG says Rotation -104.52**, 180 degrees from the full JPEG's 75.48. The sky comparison
  agrees with the full file (75.48) and not with the other; the cropped files have no reference pixel or dimension
  anyway (`Spatial.Quality: Position`), which is why the full frames are used.
- The Milky Way core's Fast Facts say "3.42 x 3.35 degrees"; the WCS gives 2.98 x 3.29 degrees for the published
  frame (97,501 x 107,819 pixels at 0.11 arcsec) and the 2MASS comparison confirms that scale.

| Key | Name | STScI image page (www.stsci.edu/contents/media/images/…); file used (stsci-opo.org/…), bytes | Centre (J2000) and frame | AVM: reference value, reference pixel, dimension, rotation | Cross-check (in the tests) |
|---|---|---|---|---|---|
| roman-carina | Carina Nebula Complex, Gum 31 | 01M8PNH1R695ME1QFH6XFKF164; STScI-01M8XXBV6589HK6PDE6W0Q163B.jpg (2000 x 1244), 3,561,588 | 10 38 13.23 -58 34 35.1; 83.75′ x 52.08′, PA 79.7° | 159.372494353 -58.2054963096; 35343, 13271; 45680 x 28406; -79.873535 | SIMBAD NGC 3324 (Gum 31's cluster) 10 37 21.8 -58 36 54: about 7′ from the centre ("near the center of the image"); Webb's Cosmic Cliffs frame centre inside |
| roman-abell3128 | Abell 3128 | 01M8PR7VW15VN734N59F9GHHET; STScI-01M8YEMK659BN4196TCBV7WECY.jpg (2000 x 1355), 2,747,812 | 03 30 35.91 -52 35 29.6; 56.19′ x 38.06′, PA 284.5° | 52.649679092104 -52.591604721498; 15501.92, 10499.36; 31000 x 21000; 75.48144741; scale -3.02114e-5, 3.02056e-5 | SIMBAD ACO 3128 03 29 50.6 -52 34 48: 6.9′, inside |
| roman-fornax-a | Fornax A (NGC 1316) | 01M8PPJS9E6ZSF1JZAN96VHMBM; STScI-01M8Y2ZAZZD6E7TYB794ZE8H14.jpg (2000 x 1321), 2,679,642 | 03 22 43.61 -37 14 49.9; 55.43′ x 36.62′, PA 303.0° | 50.6476631048 -37.1624376742; 13275, 12243; 30237 x 19976; 57.005550 | SIMBAD NGC 1316 03 22 41.789 -37 12 29.52: 2.4′; NGC 1317 (03 22 44.282 -37 06 13.18) above and left of it ("NGC 1317 appears at upper left", STScI) |
| roman-lmc | Large Magellanic Cloud bar | 01M8PM9JKER78TDVV13JWZ9ATC; STScI-01M8XVRSQTP6S92R908DYATP5C.jpg (2000 x 1194), 3,627,264 | 05 21 21.09 -69 30 23.9; 95.71′ x 57.15′, PA 82.1° | 80.1214985384 -69.4588501401; 27988, 13338; 52205 x 31171; -82.345232 | SIMBAD NAME LMC 05 23 34.6 -69 45 22 inside |
| roman-galactic-centre | Milky Way core | 01M8PYYY8JHFNCGTSHXPYW0YYF; STScI-01M8YHP1KXHR8VGPNA6DAGXQP4.jpg (1809 x 2000), 6,009,604 | 17 47 59.78 -28 56 52.0; 178.75′ x 197.67′, PA 120.5° | 269.012781144 -28.4497401326; 91817, 95802; 97501 x 107819; -119.563515 | SIMBAD Sgr A* 17 45 40.036 -29 00 28.17 inside (31′ from the centre) |
| roman-orion | Orion Nebula | 01M8PTXZE1G93VD0VKC93WE705; STScI-01M8YFK0EKRK36T3ECFDYEQGRN.jpg (1913 x 2000), 3,550,437 | 05 35 25.14 -05 24 59.5; 101.42′ x 106.05′, PA 29.9° | 83.1479857731 -5.75880723219; 42026, 7729; 55320 x 57844; -29.957295 | SIMBAD tet01 Ori C 05 35 16.466 -05 23 22.92: 2.7′; NU Ori (M43) 05 35 31.365 -05 16 02.58 inside, above |

Scale -3.055555555556e-05, 3.055555555556e-05 degrees per pixel except where given. SIMBAD through Sesame
(vizier.cfa.harvard.edu) on 2026-12-16.

**Credits** are the image pages' "Credits" block, its two parts joined the way NASA's own pages print it
("NASA, STScI, Caltech/IPAC; Image Processing: …"), names and affiliations as the STScI page spells them (the JPEG
metadata abbreviates some: "Robert Hurt", "NASA Goddard"; Abell 3128's page puts Caltech/IPAC before STScI).

**Facts** restate the STScI captions (which are the NASA release captions, writer Ashley Balzer, NASA-GSFC), the
pages' Fast Facts (exposure dates, filters, proposal) and the NASA first-images page.

**Image size.** The smallest JPEG of each full frame is the 2000-pixel one: 2.7 to 3.6 MB for five, 6.0 MB for the
Milky Way core (1809 x 2000). The page previews (1280 x 720 PNG) are 16:9 crops, not the frame, so they cannot stand
in. The per-picture cap was raised from 4 MB to 8 MB and the cache from 64 MB to 96 MB (the 26 pictures total about
49 MB).

**Host.** The files are on `stsci-opo.org` (STScI's Office of Public Outreach image host; the image pages on
www.stsci.edu link there and the JPEGs name it as their `ResourceURL`). Fetched 2026-12-16: 200, `image/jpeg`, no
redirect. Added to the allowed hosts as that exact name.

**Left out**
- **Beta Carinae (Coronagraph Instrument)**: a video sequence and an animation of the "dark hole" being dug around
  the star (a technology demonstration; no planet or disc seen), not a still picture; the NASA page states no field,
  scale or orientation and STScI has no image page for it. Nothing to draw or show in this layer's form.
- **The cropped versions** of the six: no frame in their metadata (position only), and Abell 3128's rotation there is
  wrong by 180 degrees.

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
