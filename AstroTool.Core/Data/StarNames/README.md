# Names in other cultures: data and sources

Two tables of star names by culture, read by `AstroTool.Core/Sky/StarNames.cs` (object details › "Names in other
cultures" and Tools › "Star names across cultures"). Both are written by `scripts/skycultures/build_star_names.py`;
do not edit them by hand.

| File | Licence | Rows from |
| --- | --- | --- |
| `star-names-cc-by.csv` | CC BY 4.0, and CC BY for the IAU rows (per row) | IAU WGSN name origins; Stellarium `indian_nakshatras` and `norse_edda` (asterisms); AstroTool's Egyptian decans |
| `star-names-cc-by-sa.csv` | CC BY-SA 4.0; MUL.APIN rows CC BY-SA 3.0 (see `LICENSE-CC-BY-SA.md`) | Stellarium sky cultures under CC BY-SA 4.0; AstroTool's MUL.APIN list |

The share-alike rows are kept in their own file so that the licence of the other data and of the app is not touched.

Columns: `culture_id, culture, region, period, evidence, name, native, meaning, hips, refers_to, certainty, note,
source, licence`. `hips` lists the Hipparcos numbers the name refers to (one star, or an asterism's stars as the
source draws it). `evidence` is the source's own class for the culture (Stellarium's classification: traditional,
ethnographic, historical, single). `certainty` is the source's own label where it has one (firm / probable /
uncertain for MUL.APIN and the decans; the Norse Edda culture's own "not always certain" warning), otherwise "as given
by <source>". Neither Stellarium nor the IAU gives a certainty per name.

The list is partial on purpose: names of stars brighter than about magnitude 3.5 (2.0 for traditional Chinese, 2.5 for
Song-dynasty Chinese and the IAU origins), and asterisms of at most 8 stars. Some communities restrict their knowledge;
only what the sources chose to publish is here.

## Sources (as fetched on 2026-12-18)

**Stellarium sky cultures.** github.com/Stellarium/stellarium, commit `c13f4e136ecb612c7ba4ecf06a7f57fa1c6d50bf`
(master, 2026-12-18T09:07:14Z). Files `skycultures/<id>/index.json` and `skycultures/<id>/description.md`, from
`https://raw.githubusercontent.com/Stellarium/stellarium/c13f4e136ecb612c7ba4ecf06a7f57fa1c6d50bf/skycultures/<id>/`.
The licence of each was read in its `description.md` ("License" section) at that commit; the script refuses to run if
it is not the one expected.

| Culture (id) | Licence read | Class | SHA-256 index.json | SHA-256 description.md |
| --- | --- | --- | --- | --- |
| chinese | CC BY-SA 4.0 | traditional | f81e5d65a5b1c2e48d93fe30e2c4d0d1507352a0cd50ca6cbd209b65008b2674 | f0dec3d4fb115bb8d5667e96fb9af0450f33489ec02747c8229903c15b3a2cac |
| chinese_song_dynasty | CC BY-SA 4.0 | historical | 4ae4995203985f2f67f454cc96cf9e33a3fd8892387562c6dc2691fd050e966d | 6183766d9f453a3fe456b8b9b0a897a4714a23b3e04fafeb124fdf3796f41e19 |
| indian | CC BY-SA 4.0 | traditional | 315064d1c41bb5cb20db27e0101bf86e64e6c20277101d102777ee8d2b4d3878 | 4b8b9461edf78f2359b15e01b2c7490ac5e986d4356f6854207a513a43e814ce |
| hawaiian_starlines | CC BY-SA 4.0 | traditional | a8eca92b95045238fc3cdf2a74f2defec963385e986e9d6da38a6da443c5086c | 8f8db5a56ae08f853ede4d1916194617d0293a1a895eaf0ea397e6682e05c601 |
| maori | CC BY-SA 4.0 | traditional | 4ca531674f856b22697d85231c8a6cc71fcfa885f6e0e15b184eb541a0f40374 | e8983e1920fb35ff7ebb1b7039e58efb3f5e9feec41905bc2bdf701636eb7839 |
| samoan | CC BY-SA 4.0 | traditional | 38a1fa5ea2ca375df5a1f05a08675ca4515cef0182cd7334b2ef686a1b19b83f | 48807e6083d15cdeae8ddce3cf5807514c45d8291c80c314a537616a9351b4fa |
| tongan | CC BY-SA 4.0 | ethnographic | 7c0dd33afaaa262b564f70c34d6b0ff941231980e7c06579cb0e13e5b2f7dafb | e96f3db8f108ca7ff3b6951e3bad8162f3bc85c64f04f5117034d954406984e6 |
| ruanui_sky_tahiti_and_society_islands | CC BY-SA 4.0 | traditional | 4fb43c3ba2646d61c13a5c0787cf41cd9a32fa2fd6c6bf9663ea2bca4023bd3a | fadeab54d736586108da382e2bffd910b3b8dd4c3d9512876b42c9d0f74d33e1 |
| anutan | CC BY-SA 4.0 | ethnographic | d31f7d810893281447c67a03cff11e06c7bd813a0c0ea1dcda5b5f176fb7e19d | 85efb64ce7e6beb890edf41d946795195686db8d713d07736cdfdb6691259409 |
| vanuatu_netwar | CC BY-SA 4.0 | ethnographic | 8b8e0c4f6210bc5f146e1889cdcba22bdb9cc703810e2bcb7c551e2350a0ecec | 6b2200f128f0b9945fa780325c2c94ca80a4dc8145274d528b4c77e24f250efc |
| boorong | CC BY-SA 4.0 | ethnographic | e06f1a159c4c2344c946c285002bb8c9987669b21da31987ea9fadcad53def34 | 6dfcc6ecff631cdab49d76babe515a216ec77c92e6a70d16fc81da6911653c61 |
| mongolian | CC BY-SA 4.0 | ethnographic | f6397a6ca2422f468fc14aa5b88477c47a5ef66917e30fe25991dbb9c33e7fbe | f2afc2e1219117d679a8879a45bb12d0afcdb3ed36d1e0dffb072c5b31aae37d |
| seri | CC BY-SA 4.0 | traditional | ea0bd109195e2c8430a76cbb07edec8976de927227866b6c962407dd6e14c037 | 458257fd208d8d8b8a13e17e2fa472081ad320aa80933143f51d3553a3d0d76e |
| russian_siberian | CC BY-SA 4.0 | ethnographic | 19273213f753283ed499ef3b7512144c2edf6fadea714e8ac2e49edded3065e9 | 18043fe8558191c5af3a7e339b24f0c62e2661c5735c541a3b7cb30ef2519aa0 |
| indian_nakshatras | CC BY 4.0 | single | 382b4d0d82d50cbe407994e45575aae892b82b795da8e8e8049ac5788cf67628 | bdd940a0c40d892213a17dbeef04c6f38cacf869f80a476099104633b6ee55a1 |
| norse_edda | CC BY 4.0 | historical | f243afd16065ec762e9c631e315a6b3f25e763d296709fd834032067ebe1cc86 | a6074ca7a1c85fc331b15eeb94b208dd4b53edf0e1b2fd67e867c24e5eb37b21 |

**IAU Working Group on Star Names (WGSN).** "Modern IAU star names", https://exopla.net/star-names/modern-iau-star-names/,
retrieved 2026-12-18, HTML page SHA-256 `fd03ee75a04eb3bc789de8cfa2be6f3fd6970b6e4793db67ccec87278c0658b5`. The
page's "Usage (Credits)" says the names themselves are free to use (not subject to copyright), and that the WGSN's
texts documenting their etymology and history are under "CC BY normally, with a few exceptions that are CC0"; the
version is not stated (the WGSN's All Skies Encyclopaedia uses CC BY 4.0). Used: the "Language" column and the first
sentence of the "Origin" column (shortened, marked as such) for IAU-named stars to magnitude 2.5, credited per row with
the reference the table gives (often Kunitzsch & Smart 2006).

**AstroTool's own tables.** `AstroTool/wwwroot/data/mulapin.json` (scripts/skycultures/build_mulapin.py; names after
Oracc GKAB Mul-Apin 1, CC BY-SA 3.0; identifications after Hunger & Pingree 1989, Hunger & Steele 2018 and others, with
firm / probable / uncertain) and `AstroTool/wwwroot/data/decans.json` (scripts/skycultures/build_decans.py; shared
under CC BY 4.0; identifications after Lull 2018, Leitz 1995, Belmonte & Lull 2023, with firm / probable / uncertain).
Only names identified with at most 8 catalogue stars are taken; regions are left out.

## Not included, and why

- **Licence does not allow adaptation (CC BY-ND):** Stellarium `babylonian_mulapin`, `babylonian_seleucid`,
  `egyptian_dendera`, `greek_almagest`, `greek_leidenAratea`, `greek_farnese`, `greek_dante`, `arabic_al-sufi`,
  `balinese`, `khoi-san`, `xhosa`, `zulu`. (MUL.APIN and the decans come from the app's own primary-source work
  instead.)
- **Non-commercial or no-derivatives (CC BY-NC-ND, CC BY-NC-SA):** `arabic_arabian_peninsula`, `arabic_indigenous`,
  `kamilaroi`, `lokono`, `maya`, `potawatomi` (art), `modern_journey_to_the_west`.
- **GPL (not among the licences this data may use):** `korean`, `navajo`, `inuit`, `aztec`, `egyptian`, `tupi`,
  `sardinian`, `macedonian`, `northern_andes`.
- **Withdrawn by their author (2022):** Ojibwe and Lakota (Native Skywatchers). Not in Stellarium; not here.
- **Needs permission:** the Hawaiian Star Compass (Nainoa Thompson's); only the Hawaiian star names of the star-lines
  culture are here, not the compass.
- **Allowed but left out to keep the set small or for quality:** `japanese` (CC BY-SA; mostly the Chinese names in
  Japanese reading), `tibetan`, `sami`, `tikuna`, `tukano` (CC BY-SA; constellations only, no star names), `norse`
  (CC BY-SA; classed "incomplete", one web source; `norse_edda` covers the Eddic material), the other Chinese cultures
  (Yuan, Chen Zhuo, Xianglin, Manchu, modern).
- **Not names:** the Ruanui culture's codes of a modern alphanumeric nomenclature (L. Prokop; "A2a", "A7/9").
- **No bulk licence-clear source read:** the IAU All Skies Encyclopaedia (CC BY 4.0) has no export; its pages reach this
  table only through the app's MUL.APIN and decan identifications that cite them. The Ancient Egyptian Astronomy
  database states no licence; only the decan names (facts) are used, as in the decan card.

The licences in the first three lists are those recorded by the survey `docs/research/app-survey-2026-12/cultural-teaching.md`
(read from each culture's `description.md` on 2026-12-17); those cultures were not fetched for this table.
