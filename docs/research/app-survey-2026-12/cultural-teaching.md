# Cultural astronomy, sky cultures and teaching: survey for AstroTool

Survey date: 2026-12-17. Scope: software and data for sky cultures (historical and indigenous constellations, star names, lunar mansions, calendars), teaching tools for archaeoastronomy and the history of astronomy, and what cultural astronomers say is missing.

How this was gathered: Stellarium's sky-culture data was read directly from its GitHub repository (all 64 folders: classification, counts, references, licence). Stellarium's issue tracker, release notes, user-guide source and plugin source were read too. Other facts come from web pages fetched on the day. The shared web-search budget ran out partway through. Items marked **(unconfirmed)** come from background knowledge and were not checked against a live source this time.

---

## 1. Tools and resources table

| Tool or resource | Platform | What it does for cultural astronomy | Licence / reuse | Source |
|---|---|---|---|---|
| Stellarium 26.3 (desktop) | Win/Mac/Linux | About 60 sky cultures in the 25.x format: constellation lines and art, star, planet and DSO names with native script, pronunciation, transliteration and IPA, zodiacs, lunar mansions, territory maps with time slider (26.1+), per-name references | GPL v2+ code; each sky culture has its own licence (see section 6) | github.com/Stellarium/stellarium/tree/master/skycultures |
| Stellarium Calendars plugin | desktop | About 45 calendars (Reingold and Dershowitz algorithms): Maya Long Count, Haab, Tzolkin, Aztec Xihuitl and Tonalpohualli, Old and New Hindu solar and lunisolar, Astro-Hindu, Chinese, Tibetan, Egyptian, Coptic, Ethiopic, Roman, Olympic, Byzantine (26.2), Persian, Hebrew, Islamic, Balinese Pawukon, Zoroastrian and more | GPL v2+ | plugins/Calendars/src in the Stellarium repo |
| Stellarium ArchaeoLines plugin | desktop | Declination lines for solstices, lunar standstills, cross-quarter days, and lines to chosen azimuths and declinations | GPL | Stellarium guide; Zotti et al. 2021 |
| Stellarium Object Visibility plugin (new in 26.3) | desktop | For each bright star: latitude limits of visibility, "good visibility" limit, zenith passage, circumpolar limits; "Twilight map" and "Twilight limits" tabs. Stars only, no planets or Moon | GPL | v26.3 release notes; plugin header |
| Stellarium Time Navigator plugin (new 2026) | desktop | Jumping between planetary events (exact scope **unconfirmed**) | GPL | plugins/TimeNavigator |
| Stellarium Sky Culture Maker plugin | desktop | Draw constellations, add common names (26.2), load and convert existing sky cultures (26.3), export in the new format | GPL | v26.2 and v26.3 release notes |
| Stellarium Mobile / Stellarium Web | phone/web | Offer a subset of sky cultures; the web engine uses a derived format in Stellarium/stellarium-skycultures (39 folders). Feature parity with desktop **unconfirmed** | Web engine AGPL; mobile app paid | github.com/Stellarium/stellarium-skycultures |
| IAU Catalogue of Star Names (IAU-CSN) | data | Official names: HIP, HD, coordinates, approval date. 59 names added Feb 2026 (\Xam, Sumerian, Sanskrit, Chinese, Dayak, Marshallese, Sami and others). Older text file has no etymology column | Older file says IAU products are CC BY | exopla.net/star-names/modern-iau-star-names/ ; iau.org/IAU/News/Ann2026/New-Star-Names-2026.aspx |
| WGSN etymology table | web | Per-name cultural root, language, earliest recorded use. Said to be complete except 3 names by end of 2024 | Same site, CC BY (per WGSN) | Hoffmann, Vickers et al. 2025, JAHH 28, 280 |
| All Skies Encyclopaedia (ASE) | web (MediaWiki) | IAU WGSN encyclopaedia of star and constellation names across about 25 traditions (Mesopotamian, Egyptian, Chinese, Indian, Inka, Maya, Kamilaroi and Euahlayi, Lokono, Northern Dene, Pacific and others). Only vetted scholars edit. Entries carry etymology, concordances with historical sources, and references | CC BY 4.0 unless stated; no API or bulk export | ase.exopla.net |
| Oracc MUL.APIN edition (GKAB, Q002715) | web | Lemmatised cuneiform text and translation | CC BY-SA 3.0 (already used by AstroTool) | oracc.museum.upenn.edu |
| Ancient Egyptian Astronomy (AEA) database | web | Diagonal star tables, decan lists, astronomical ceilings, sundials and water clocks; an updated companion to Neugebauer and Parker's *Egyptian Astronomical Texts*. Run by Sarah Symons's group at McMaster (**unconfirmed**) | Licence not stated | aea.physics.mcmaster.ca |
| UNESCO Portal to the Heritage of Astronomy | web | Case studies, more than 110 IAU "Outstanding Astronomical Heritage" sites, thematic essays, Astronomical Heritage Finder (search by place and time), "Places Connected to the Sky" project | Licence not stated; registration for full data | web.astronomicalheritage.net |
| Native Skywatchers (Annette S. Lee) | web, print | Ojibwe and D(L)akota star maps, planispheres, lesson plans, summer workshops for educators since 2010, the travelling exhibit *One Sky, Many Worlds* | © Native Skywatchers; no open licence | nativeskywatchers.com |
| Hawaiian star lines and Star Compass landscape | Stellarium | Hawaiian constellations and star lines made by Kamehameha Schools students (Papa Kilo Hōkū, 2017) with navigators; a separate Star Compass landscape | Sky culture CC BY-SA 4.0. Reproducing Nainoa Thompson's compass needs his express permission | kaiwakiloumoku.ksbe.edu ; hokulea.com/the-star-compass-by-nainoa-thompson/ |
| Accurate Times (Mohammad Odeh) | Windows | Prayer times, qibla, crescent visibility (Odeh criterion), visibility maps | Freeware, closed source | icoproject.org/accut.html (cited in Odeh 2006) |
| crescent-moon-visibility | C++ CLI | World crescent visibility maps, Yallop and Odeh, evening and morning bands | MIT | github.com/crescent-moon-visibility/crescent-moon-visibility |
| HilalPy | Python | Compares crescent criteria against an integrated sighting database | MIT | github.com/msyazwanfaid/hilalpy ; ascl 2307.031 |
| Elixir `astro` library | code | Yallop 1997, Odeh 2006 and Schaefer crescent criteria | Open source (licence **unconfirmed**) | hexdocs.pm/astro |
| PrayTimes.org | web, JS library | Prayer times with selectable calculation conventions | Code linked from the site; licence not on the page (LGPL **unconfirmed**) | praytimes.org |
| sanskrit-coders/jyotisha | Python | Panchanga (tithi, nakshatra, yoga, karana), festivals, ayanamsa choices | MIT | github.com/sanskrit-coders/jyotisha |
| PyJHora | Python | Port of Jagannatha Hora; full panchanga and Vedic charts | AGPL-3.0 (from forks; the original repo has moved) | GitHub forks |
| Jagannatha Hora; Drik Panchang | Windows; web/app | Reference panchanga and Vedic astrology tools | Freeware / proprietary | **unconfirmed** |
| Antikythera emulator (D. Spinellis) | Squeak Etoys | Full emulation (2008 *Nature* model): Sun, Moon and phase, Metonic, Callippic, Olympiad, Saros and Exeligmos dials, gear trains | MIT | spinellis.gr/sw/ameso |
| Antikythera, Wolfram Demonstration | Wolfram CDF | Sun and Moon gearing only | CC BY-NC-SA | demonstrations.wolfram.com/AntikytheraMechanism |
| Heidelberg Antikythera VR replica | web 3D | 3D model of the fragments and a replica, built on open frameworks | Open licence (which one **unconfirmed**) | books.ub.uni-heidelberg.de/arthistoricum/catalog/view/1568 |
| WorldWide Telescope "Chinese Heaven" (China-VO) | web/desktop | Chinese star officials over the WWT sky | **unconfirmed** | wwt.china-vo.org/why/chineseheaven.htm (cited by Stellarium) |
| KStars, Starry Night, SkySafari | desktop/phone | A few non-Western constellation sets (KStars: Inuit, Chinese; others few or none). **unconfirmed** | — | — |
| Ruggles, *Handbook of Archaeoastronomy and Ethnoastronomy* (Springer 2015) | book | Standard reference; methods chapters used in teaching | Copyright | **unconfirmed** details |
| UWTSD MA Cultural Astronomy and Astrology (Sophia Centre) | online course | See section 4 | — | uwtsd.ac.uk programme page |

---

## 2. Stellarium sky cultures in detail

### 2.1 The 2024–2026 overhaul
- **25.1 (Mar 2025)**: new data format (index.json plus description.md plus po/ translations plus illustrations/), and a converter for the old format. Adds native names, pronunciation, multiple names per object, and per-name reference numbers.
- **25.2–25.4 (2025)**: Greek, Korean and Modern revised; Indian (Nakshatras) sky culture by Susanne M. Hoffmann with B. S. Shylaja; IAU names updated.
- **26.1 (Apr 2026)**: sky cultures gain "spatial and temporal extent" (territory.geojson polygons with begin and end years, map with time slider). MUL.APIN and Norse (Edda) updated. Chinese Xianglin and Manchu added.
- **26.2 (Jun 2026)**: territory data for all sky cultures; Chinese Yuan Dynasty added; new IAU names, including stars that have only Gaia numbers; Sky Culture Maker "Common names" tab.
- **26.3 (Sep 2026)**: Potawatomi added; Object Visibility plugin; Tibetan spelling, transliteration and IPA added.
- Scholarly background: Zotti, Hoffmann, Wolf, Chéreau and Chéreau 2021, "The Simulated Sky: Stellarium for Cultural Astronomy Research", *JSA* 6(2) 221–258 (arXiv:2104.01019). Follow-up: Zotti and Wolf, *JSA* 8(2) 332–334.

### 2.2 The classification scheme (user guide, ch. 9.2.2)
Every sky culture carries one tag:
- `personal`: made by one person, not based on research; may be shipped "if pretty enough" with no endorsement.
- `traditional`: common knowledge held and developed by a living community (Modern is classed here).
- `ethnographic`: recorded by researchers from interviews with indigenous people.
- `historical`: based on written sources from a usually short period.
- `single`: one source, such as one atlas or one author.
- `comparative`: special-purpose composites, such as one culture's art with another's stick figures; the description must explain all sources.
- `incomplete` and `fictional` are also used.

**Worth copying.** This is the closest thing in any software to an "evidence type" label for a sky culture.

### 2.3 Data model features worth knowing
- **Names**: `native` (never translated), `english` (a real translation, not a Latinised form), `pronounce`, `transliteration` (scholarly, may use diacritics), `IPA`, `byname`, `references` (numbers into the bibliography). Planets can have morning and evening names via `visible` (for example, Venus).
- **Zodiacs and lunar systems**: tropical or sidereal, linked to a reference star (for example, Indian sidereal tied to Spica at 180°). Partitions can be nested (for example, 27 nakshatras × 4 padas). Extents can be irregular, as for the Arabic manazil. Chinese xiu are defined by their 28 determinative stars, with great circles to the poles in equatorial or ecliptic coordinates.
- **Display options**: native, pronounce, translit, translated, IPA, modern. Optional fallback to IAU names.
- **Not in the format**: a certainty or confidence field for an identification. References only. Inferred from guide ch. 9; ASE has no such field either.

### 2.4 Inventory (64 folders on master, Dec 2026)
Format: classification · constellations / named objects · number of references · extras · licence.

**Historical and scholarly cultures (most relevant to the owner)**
- `babylonian_mulapin`: historical · 58 / 24 · 7 refs (Hunger and Steele 2018; Hoffmann 2017–2024) · **CC BY-ND 4.0**
- `babylonian_seleucid`: historical · 60 / 92 · 9 refs · zodiac, boundaries · CC BY-ND 4.0
- `egyptian`: historical · 28 / 9 · web-page sources · GPL v2. **Left out of the standard package** (see section 7).
- `egyptian_dendera`: historical · 34 / 14 · 7 refs (Biot 1846, Aubourg 1995, Hoffmann 2022) · CC BY-ND 4.0
- `greek_almagest`: single · 49 / 1039 named · zodiac · CC BY-ND 4.0
- `greek_leidenAratea`, `greek_farnese`: comparative (art from a manuscript or globe) · CC BY-ND
- `greek_dante`: single · CC BY-ND
- `arabic_al-sufi`: single · 51 / 1024 · zodiac, lunar mansions · CC BY-ND
- `arabic_arabian_peninsula`, `arabic_indigenous`: traditional · manazil · CC BY-NC-ND
- `chinese`: traditional · 312 / 3072 · 28 xiu · CC BY-SA 4.0
- Also Chinese: `chinese_song_dynasty` (historical, 339 asterisms, sources Shiji, Suishu, Songshi, Su Song), `chinese_yuan_dynasty`, `chinese_chenzhuo`, `chinese_xianglin`, `chinese_manchu`, `modern_chinese`: all CC BY-SA 4.0
- `japanese`: historical, 373 · CC BY-SA. `korean`: traditional, 312 · GPL v2.
- `indian`: traditional · zodiac, nakshatras · CC BY-SA 4.0 (sanskrit-coders contributors)
- `indian_nakshatras`: single · 28 · Vedic nakshatras of the 1st millennium BCE (Hoffmann, Shylaja) · **CC BY 4.0**
- `maya`: historical · 14 · CC BY-NC-SA. **Left out of the standard package.**
- `aztec`: historical · 5 · GPL v2
- `norse_edda`: historical · 19 · CC BY 4.0. `norse`: incomplete · CC BY-SA.
- `tibetan`: ethnographic · zodiac and lunar mansions · CC BY-SA

**Ethnographic and traditional (indigenous)**
- Australia: `boorong` (CC BY-SA), `kamilaroi` (CC BY-NC-ND)
- Pacific: `hawaiian_starlines`, `maori`, `samoan`, `tongan`, `ruanui_sky_tahiti_and_society_islands`, `anutan`, `vanuatu_netwar` (all CC BY-SA 4.0)
- Americas: `lokono` (23 refs incl. 1598 sources; CC BY-NC-ND), `tukano`, `tikuna`, `tupi`, `seri`, `northern_andes`, `navajo` (GPL), `inuit` (GPL), `potawatomi` (art CC BY-NC-SA)
- Africa: `khoi-san`, `xhosa`, `zulu` (CC BY-ND, no references listed)
- Europe and Asia: `sami`, `romanian`, `macedonian`, `sardinian`, `belarusian`, `balinese`, `mongolian`, `russian_siberian`

**Modern variants**: `modern`, `modern_iau`, `modern_rey`, `modern_hlad`, `modern_st`, `modern_sternenkarten` (personal), `modern_journey_to_the_west`.

**Gone or missing**: Ojibwe and Lakota (withdrawn by their author in 2022, see section 7). Egyptian decans: no Stellarium sky culture models them. AstroTool's decan card is a real differentiator.

**Quality signal**: the number of references varies widely. Several ethnographic sets list none (boorong, khoi-san, xhosa, zulu, greek_farnese). Modern has 60.

---

## 3. Per-topic notes

### 3.1 IAU star names and cultural attribution
- The WGSN 2025 review (Hoffmann, Vickers et al., *JAHH* 28, 280) reports on a re-analysis of 491 names: Arabic 42.7%, Latin 11.4%, Ancient Greek 6.1%, Chinese 3.7%.
- The WGSN plans names for about 8,000 unnamed naked-eye stars, from a pool of about 1,450 candidates. These include 283 Chinese asterism names, 180 Northern Dene names, and Babylonian, Egyptian, Inka, Sanskrit, Coptic, Oceanic and Lokono names.
- A naked-eye HIP catalogue of 8,547 stars (V < 6.5) is in preparation.
- Subgroups exist for the Arabic, Babylonian, Greco-Latin and Chinese traditions.
- 2024 adoptions include Uridim (a Babylonian term) and \Xam names (Xami, Hoerikwaggo). In 2026, 59 more names were adopted.
- The WGSN looked at building on Stellarium's sky-culture repository and ancient-skies.org, judged both "inadequate" (Jena meeting, 2023), and built the ASE on MediaWiki with scholar-only editing instead.
- Known issue: Stellarium keys names to HIP numbers, so IAU names for objects with no HIP or Gaia number cannot be placed (GH #4986).

### 3.2 Aboriginal and Torres Strait Islander astronomy
- Norris 2016, "Dawes Review 5: Australian Aboriginal Astronomy and Navigation", *PASA* 33 e039. It covers Sun, Moon, tides, eclipses, stars, planets, stone arrangements, calendars, songlines and rock art. It begins with a warning about names of deceased people. It says sacred knowledge is withheld, that many contributors cannot be named, and that there may be a male bias in the sources.
- Hamacher with Elders, *The First Astronomers* (2022). The IAU recognised 4 Aboriginal star names (3 Wardaman, 1 Boorong) among 86 names in 2017.
- University of Melbourne Kulin Nation project (Hamacher as chief investigator) aims at a "rigorous database" for community use. No public release was found.
- Nakata et al. proposed software and archives that let communities share knowledge on their own terms (cited in Norris 2016).
- In Stellarium: Boorong (CC BY-SA) and Kamilaroi (CC BY-NC-ND).
- **Design lesson**: protocols (content warnings, withheld knowledge, community-controlled release) matter as much as the data.

### 3.3 Polynesian navigation
- Hawaiian star compass (Nainoa Thompson, after Mau Piailug): 32 houses of 11.25°, based on rising and setting points.
- Stellarium has Hawaiian star lines and a separate Star Compass landscape.
- Reproducing Thompson's compass needs his express permission (hokulea.com). A generic "rising and setting azimuth houses" overlay is fine; the Hawaiian names and graphic are not free to reuse.
- No dedicated wayfinding app with star-path latitude sailing (zenith stars, star pairs) was found. **Unconfirmed**, because the search budget ran out.

### 3.4 Maya and Aztec
- Stellarium's Calendars plugin hard-codes the GMT correlation, 584283 (`MayaLongCountCalendar.cpp`). There is no switch for 584285 or for minority correlations such as Böhm and Böhm's 622261.
- The correlation is a "family" of values from 584280 to 584285, and its proof from the Dresden Venus Table is disputed (Aldana).
- No tool was found that checks the Dresden Codex Venus Table or eclipse table against computed heliacal events under several correlations. Likely a gap; **unconfirmed** beyond the searches made.

### 3.5 Chinese astronomy
- Stellarium has the richest set: Song, Yuan, Chen Zhuo, Xianglin, Manchu, traditional, and modern with 3,000+ names. The 28 xiu are defined by their determinative stars.
- An open issue asks for grouping asterisms by school (Gan De, Shi Shen, Wuxian, traditionally drawn in three colours) and for showing the 28 mansions alone. Developers declined (GH #4690).
- The Dunhuang star chart (British Library Or.8210/S.3326) is digitised by the International Dunhuang Project (Bonnet-Bidaud et al. 2009, *JAHH*). Licence of the images: **unconfirmed**.

### 3.6 Islamic astronomy
- **Crescent visibility**:
  - Yallop 1997 q-test, classes A–F (HMNAO NAO TN 69)
  - Odeh 2004/2006 (Accurate Times)
  - Schaefer's physical model
  - Open tools: crescent-moon-visibility (MIT), HilalPy (MIT), Elixir astro
  - AstroTool already implements Yallop and Odeh. Babylonian first-crescent use of these criteria (Fatoohi, Stephenson and Al-Dargazelli) is a natural link to its Babylonian features.
- **Manazil**: Stellarium has them in the al-Sufi and Arabian Peninsula sets. Open bug: al-Sufi mansion names shifted relative to their sections (GH #4493).
- **Qibla**: modern apps all use the great-circle direction to Mecca. Historians (David A. King and others) show that early mosques often used astronomical qiblas: solstice sunrise or sunset, Canopus rising, and so on. No consumer tool shows these alternatives for mosque-orientation studies. **Unconfirmed** gap; the literature is well known.

### 3.7 Hindu nakshatras and panchanga
- Open code: sanskrit-coders/jyotisha (MIT), PyJHora (AGPL). Proprietary: Drik Panchang, Jagannatha Hora.
- These target present-day religious use with many ayanamsa options. None show how the nakshatras and their junction stars (yogatara) moved against the equinoxes over the Vedic period. That topic is the Krittika (Pleiades) equinox debate.
- Stellarium's `indian_nakshatras` (Hoffmann and Shylaja, 1st millennium BCE, CC BY 4.0) is the scholarly starting point.
- Request: transliteration option for the Indian sky culture (GH #4365).

### 3.8 Greek parapegmata and star phases
- Parapegmata (Geminus, Ptolemy's *Phaseis*, Miletus fragments) list heliacal and acronychal risings and settings with weather signs. Ptolemy gives them for several klimata (latitudes).
- Standard study: Lehoux 2007, *Astronomy, Weather, and Calendars in the Ancient World* (CUP).
- No software was found that builds a parapegma for a chosen latitude and epoch and compares it with the ancient lists (**unconfirmed** absence). AstroTool already has heliacal and Schaefer visibility code, so this is close.

### 3.9 Norse and Celtic
- Stellarium: `norse_edda` (historical, from Eddic sources, CC BY 4.0, updated 26.1), `norse` (incomplete), Irish (personal, CC BY-NC-SA, community download).
- Popular sites and apps spread unsourced "Celtic zodiac" or "Druid tree astrology" claims (a modern invention). Any feature here needs strong evidence labels.

### 3.10 Antikythera mechanism
- Simulators: Spinellis (MIT, Squeak, follows Freeth 2008), Wolfram demo (Sun and Moon only, BY-NC-SA), Heidelberg 3D/VR replica, and a browser version on GitHub Pages (licence **unconfirmed**).
- None we saw tie the dials to the real sky of a chosen date. Showing "what the mechanism says" next to "what the sky did" would be new (**unconfirmed**).

---

## 4. Teaching archaeoastronomy and the history of astronomy

- **UWTSD MA Cultural Astronomy and Astrology** (Sophia Centre, director Nicholas Campion). Fully online, 4 years part-time.
  - Compulsory modules: Foundations in Cultural Astronomy and Astrology; Researching Contemporary Cosmologies; a 15,000-word dissertation.
  - Optional modules: Sacred Geography, Sacred Skies, Cosmology Magic and Divination, Astrology History Spirit and Soul, Directed Study.
  - Assessment is by essays (7,500 words per module). No software is named.
  - Skills listed: **keeping a sky-observation journal**, **measuring and interpreting alignments at archaeological sites**.
  - Related: Sophia Project; *Culture and Cosmos* journal (**unconfirmed** link to the centre).
- **Common exercises**, from the course skill lists, Ruggles' *Handbook* and the Stellarium literature (partly **unconfirmed**):
  1. Turn a measured azimuth and horizon altitude into declination, with refraction, and the error from ±0.5° in either.
  2. Compare declinations with solstice, equinox, cross-quarter and lunar-standstill limits for the epoch.
  3. Build a heliacal-rising table for a star at a site and epoch.
  4. Keep a naked-eye sky journal of Moon phases and horizon positions for a month.
  5. Test an alignment claim statistically against random azimuths.
  6. Reconstruct a calendar from a text (MUL.APIN intercalation, Egyptian decan clocks).
- **Software used in practice**: Stellarium with ArchaeoLines, Scenery3d (3D site models) and custom horizon panoramas (Zotti et al. 2021); spreadsheets; HEYWHATSTHAT for horizon profiles (**unconfirmed**). No mobile app is known to be used in courses (**unconfirmed**).
- **OER and outreach**:
  - Native Skywatchers lesson plans and star maps (copyright, ask first)
  - UNESCO heritage portal case studies
  - The Zotti et al. arXiv paper
  - Stellarium user guide ch. 9 on making sky cultures (a ready-made exercise: "document a sky culture with sources")
- **Planetarium and museum shows** (**unconfirmed** details): Chabot's fulldome *Tales of the Maya Skies*; Morehead's *Skywatchers of Africa*; Native Skywatchers' live Ojibwe and Dakota programmes and travelling exhibit *One Sky, Many Worlds* (confirmed on their site).

---

## 5. Missing or wished for (with sources)

| # | Gap | Evidence |
|---|---|---|
| 1 | **Reliable, peer-reviewed content.** Stellarium dropped its Egyptian and Maya sky cultures from the standard install because experts called them wrong ("better no one than further distributing wrong information"). Hoffmann plans to redo them with Egyptologists (Leitz, Belmonte, Symons). | GH #4197; skycultures/CMakeLists.txt |
| 2 | **Data sovereignty and withdrawal.** Annette Lee withdrew the Ojibwe and Lakota sky cultures from Stellarium in 2022, and users still ask for them back. Software needs a way for communities to control, update or withdraw their knowledge. | GH #4833; Norris 2016 (withheld sacred knowledge; Nakata et al. proposal) |
| 3 | **Certainty per identification.** Neither Stellarium's format nor the ASE has a confidence field. Only references exist. (AstroTool's MUL.APIN firm/probable/uncertain tag is ahead here.) | Stellarium guide ch. 9.2.7; ASE main page |
| 4 | **Existing platforms not good enough for scholars.** The WGSN rejected both Stellarium's repo and ancient-skies.org and built its own encyclopaedia with editorial control. | Hoffmann, Vickers et al. 2025 |
| 5 | **Western-centric defaults and naming.** Debate over whether "modern" or "modern IAU" should be the default. Arabic names make up 42.7% of IAU names. The IAU strategy names Indigenous traditions as "notably underrepresented". | GH #5200; WGSN 2025 |
| 6 | **Grouping inside a culture** (Gan De, Shi Shen, Wuxian; showing the 28 mansions only; Greek, Hevelius and Lacaille strata). Requested; Stellarium declined. | GH #4690 |
| 7 | **Time and space extent of a culture.** Added in 26.1–26.2, but modern political borders caused disputes (China and India). Contributors want soft or historical cultural areas, or names only. | GH #4983 |
| 8 | **Calendar correlation as a choice.** Maya Long Count is fixed at GMT 584283; no uncertainty shown. | Stellarium Calendars source; Aldana; Böhm and Böhm |
| 9 | **Script and transliteration options** (Indian, Tibetan). Partly fixed in 26.3 for Tibetan. | GH #4365; v26.3 notes |
| 10 | **Correctness bugs in mansion systems** (al-Sufi names shifted). | GH #4493 |
| 11 | **Licences that block reuse.** Many scholarly sets are ND or NC (MUL.APIN, Seleucid, Almagest, al-Sufi are BY-ND; Arabic indigenous, Kamilaroi and Lokono are BY-NC-ND), so others cannot adapt them. | sky culture description.md files |
| 12 | **Objects without HIP numbers** cannot carry names. | GH #4986 |
| 13 | **Comparative view of cultures.** Stellarium's "comparative" class means a composite set, not a side-by-side or "who named this star what" view across cultures. ASE has per-star pages but no sky view. Inferred from guide and ASE pages; no explicit request found (**unconfirmed** demand). | — |
| 14 | **Uncertainty and site-based features on mobile.** Desktop Stellarium has ArchaeoLines, Scenery3d and Calendars. No phone app found combines sky cultures with field-measurement tools. **Unconfirmed**. | — |

---

## 6. Reusable open data (licences)

**Free to adapt, including in an app**
- Stellarium sky cultures under **CC BY-SA 4.0**:
  - Chinese family (chinese, song_dynasty, yuan_dynasty, chenzhuo, xianglin, manchu), Japanese, Indian
  - Hawaiian star lines, Māori, Samoan, Tongan, Tahiti (ruanui), Anutan, Vanuatu
  - Boorong, Seri, Sami, Mongolian, Russian Siberian, Tibetan, Tukano, Tikuna
  - Modern IAU; Modern (text and data; art is Free Art License)
  - Romanian (CC BY-SA 3.0)
  - Share-alike: data you derive from them must stay BY-SA.
- **CC BY 4.0**: `indian_nakshatras` (Vedic, Hoffmann and Shylaja), `norse_edda`; **All Skies Encyclopaedia** text (attribution; no bulk export, so per-page use).
- **GPL v2**: Aztec, Egyptian (excluded for accuracy), Korean, Navajo, Inuit (data), Tupi, Sardinian, Macedonian, Northern Andes; Stellarium Calendars plugin code (Reingold–Dershowitz algorithms). The GPL may not suit an app's own licence.
- **IAU-CSN** star names and WGSN etymology table: IAU products are CC BY per the file header. Cite the IAU.
- **Oracc** GKAB MUL.APIN: CC BY-SA 3.0 (already used).
- **Code under MIT**: crescent-moon-visibility, HilalPy, sanskrit-coders/jyotisha, Spinellis Antikythera emulator.

**Usable without changes only (ND), or only non-commercially (NC)**
- **CC BY-ND 4.0**: Babylonian MUL.APIN and Seleucid, Egyptian Dendera, Greek Almagest, Dante, Leiden Aratea, Arabic al-Sufi, Balinese, Khoi-San, Xhosa, Zulu. Cannot be redrawn or adapted. Use the primary sources (Hunger and Steele; Oracc; ASE) instead.
- **CC BY-NC-ND / BY-NC-SA**: Arabic Arabian Peninsula and Arabic indigenous, Kamilaroi, Lokono, Maya, Potawatomi art, Modern Journey to the West.

**Ask first**
- Native Skywatchers materials (©).
- Hawaiian Star Compass (permission from Nainoa Thompson).
- AEA Egyptian database and UNESCO portal (no licence stated).
- Wolfram Antikythera demo (NC).
- Territory polygons follow each sky culture's licence. The Chinese and Indian ones are flagged as preliminary.

---

## 7. Implications for AstroTool (short)

- **Already ahead**:
  - Egyptian decans (no Stellarium equivalent)
  - MUL.APIN with firm/probable/uncertain identifications (neither Stellarium nor ASE has certainty)
  - Yallop and Odeh crescent criteria
  - Heliacal and Schaefer visibility
  - Medicine wheels
  - Keep these sourced and visible.
- **Copy from Stellarium**: an evidence class per culture (historical, ethnographic, single, comparative…); per-name references; native, transliteration and pronunciation fields; morning and evening planet names; territory with dates.
- **New ideas no one does well**:
  1. Star name cross-cultural view: tap a star to see its names across cultures, each with source and certainty.
  2. Maya Long Count with a correlation selector, checked against Venus heliacal events.
  3. A parapegma generator for latitude and epoch, compared with Geminus and Ptolemy.
  4. Historical qibla alternatives (solstitial, Canopus) beside the great-circle qibla.
  5. A nakshatra and xiu drift view: junction and determinative stars against the equinox over the millennia.
  6. A star-compass style horizon house overlay (generic, not the Hawaiian graphic without permission).
  7. Community-content controls: content warnings, "withdrawn by holders", source class.
  8. Field teaching mode: a sky journal and an azimuth-to-declination exercise with error bars.
