# Licence of star-names-cc-by-sa.csv

`star-names-cc-by-sa.csv` (in this folder) is an adapted work. It is shared under the **Creative Commons
Attribution-ShareAlike 4.0 International** licence (CC BY-SA 4.0, https://creativecommons.org/licenses/by-sa/4.0/,
legal code https://creativecommons.org/licenses/by-sa/4.0/legalcode), except its MUL.APIN rows (`culture_id`
`mulapin`), which stay under **CC BY-SA 3.0** (https://creativecommons.org/licenses/by-sa/3.0/) like the file they come
from, AstroTool's `data/mulapin.json`.

This licence covers that data file only. It does not cover AstroTool's code or its other data files, and
`star-names-cc-by.csv` in this folder has its own licences (CC BY 4.0 and CC BY, per row).

## Attribution

Each row names its source in the `source` column and its licence in the `licence` column. In short:

- Star names from the **Stellarium** sky cultures (github.com/Stellarium/stellarium, folder `skycultures/`, commit
  c13f4e136ecb612c7ba4ecf06a7f57fa1c6d50bf), each under CC BY-SA 4.0 as its `description.md` states:
  - chinese: K. Berglund; Sun Shuwei after Yi Shitong 1981
  - chinese_song_dynasty: Stellarium contributors after the Xinyixiangfayao star map
  - indian: T. Saha and the sanskrit-coders community
  - hawaiian_starlines: Kamehameha Schools Kapālama celestial navigation class (2017), after Nainoa Thompson
  - maori, tongan: D. Smale
  - samoan: J. Fitisemanu, with Samoan cultural custodians
  - ruanui_sky_tahiti_and_society_islands: C. Briant, L. Prokop, R. Plichart and T. Guillaud-Saumur, with the
    associations Fa'afaite i te Ao Ma'ohi and Te Fare Hiroà no Vavau
  - anutan: D. Smale after R. Feinberg 1998
  - vanuatu_netwar: D. M. Ramík, with elders of Tanna
  - boorong: J. Morieson and A. Cherney
  - mongolian: A. Lagain and B. Rousseau
  - seri: R. Pérez-Enríquez
  - russian_siberian: A. Wolf
- MUL.APIN names and glosses after **Oracc GKAB**, Mul-Apin 1 (Q002715), oracc.museum.upenn.edu/cams/gkab,
  CC BY-SA 3.0, with identifications as cited in each row.

## Changes

Only names of stars brighter than a set magnitude were kept (see `README.md`). Fields were mapped to this file's
columns (name, native script, meaning), English-only translations that the source gives as a separate entry were joined
to their name, codes of a modern alphanumeric nomenclature in the Ruanui culture ("A2a") were left out, a star that the Song-dynasty culture names only "determinative star" was given the name of its asterism,
and source, licence, evidence class and certainty columns were added. No name or meaning was reworded.

## Disclaimer

The data is offered as-is, without warranties. Some communities restrict parts of their sky knowledge; what is here
is what the sources above chose to publish, and it is partial.
