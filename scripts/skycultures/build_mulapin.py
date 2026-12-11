"""Build AstroTool/wwwroot/data/mulapin.json: the star list of MUL.APIN (tablet 1, I i 1 - ii 20) as a sky layer.

Each entry is one name of the list with the identification Hunger & Pingree (1989, "MA", pp. 137-146) or Hunger &
Steele (2018) give, as cited (with page) in the IAU All Skies Encyclopaedia, "Planetarium Babylonicum 2.0"
(https://ase.exopla.net, CC BY 4.0; it carries G. Kurtik's dictionary of identifications). Facts only: name, line of
the text, the stars, the source and how sure the source is. Names and glosses follow the Oracc GKAB edition of
Mul-Apin 1 (Q002715, CC BY-SA 3.0). Figures: where the identification is a whole modern constellation the IAU stick
figure of AstroTool's constellations.json is reused (d3-celestial, BSD-3); otherwise the identified stars are joined
in a simple chain or only marked. The chains are our drawing, not part of the sources.

cert: "firm" (agreed in the sources read), "probable" (given without a query but disputed by others),
"uncertain" (the source itself marks it "?", or gives only a region).

Run: python -I scripts/skycultures/build_mulapin.py  (from the repository root)
"""
import json, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STARS = os.path.join(ROOT, 'AstroTool.Core', 'Data', 'stars.csv')
CONS = os.path.join(ROOT, 'AstroTool', 'wwwroot', 'data', 'constellations.json')
OUT = os.path.join(ROOT, 'AstroTool', 'wwwroot', 'data', 'mulapin.json')

MA = 'Hunger & Pingree 1989'
HS = 'Hunger & Steele 2018'
ASM = 'Hunger & Pingree 1999'

# (Oracc line of Mul-Apin 1 (Q002715), path, name, gloss, identification, cert, source, figure, alt)
# figure: {'iau': 'Per'} | {'lines': [['α Tri', 'β Tri', 'γ1 And']]} | {'points': [...]} | {'region': 'β Boo'}
# (a region is drawn as a label only, at the given star). 'label' may name the star the label sits by.
E = [
    # ---- stars of Enlil (I i 1-39) ----
    (1, 'Enlil', 'APIN', 'Plough', 'α, β Tri and γ And', 'probable', f'{HS}, 137; {ASM}, 275',
     {'lines': [['α Tri', 'β Tri', 'γ1 And']]}, 'Cassiopeia (Hoffmann & Krebernik 2023)'),
    (2, 'Enlil', 'UR.BAR.RA', 'Wolf', 'α Tri', 'probable', f'{MA}, 137; {HS}, 137',
     {'points': ['α Tri']}, 'α, δ, ε, π And (Koch 1989)'),
    (3, 'Enlil', 'ŠU.GI', 'Old Man', 'Perseus', 'firm', f'{MA}, 137; {ASM}, 274', {'iau': 'Per'}, None),
    (3, 'Enlil', 'GAM₃', 'Crook', 'Auriga', 'firm', f'{MA}, 137; {ASM}, 272', {'iau': 'Aur'}, None),
    (4, 'Enlil', 'MAŠ.TAB.BA.GAL.GAL', 'Great Twins', 'α and β Gem, and stars north and south of them', 'firm',
     f'{MA}, 137', {'lines': [['α Gem', 'β Gem']]}, None),
    (5, 'Enlil', 'MAŠ.TAB.BA.TUR.TUR', 'Small Twins', 'ζ and λ Gem, and stars around them', 'probable',
     f'{MA}, 137; {ASM}, 276', {'lines': [['ζ Gem', 'λ Gem']]}, 'δ + ζ Gem (Koch 1989); Procyon and β CMi (Koch 1993)'),
    (6, 'Enlil', 'AL.LUL', 'Crab', 'Cancer', 'firm', f'{HS}, 137; {ASM}, 272', {'iau': 'Cnc'}, None),
    (7, 'Enlil', 'UR.GU.LA', 'Lion', 'Leo', 'firm', f'{MA}, 137; {ASM}, 273', {'iau': 'Leo'}, None),
    (8, 'Enlil', 'LUGAL', 'King', 'Regulus (α Leo)', 'firm', f'{MA}, 137; {ASM}, 273', {'points': ['α Leo']}, None),
    (9, 'Enlil', 'E₄.RU₆', 'Frond (of Erua), Zarpanitu', 'γ Com (the twinkling stars in the Lion\'s tail)', 'probable',
     f'{HS}, 142', {'points': ['γ Com']}, 'Coma Berenices + Canes Venatici (Weidner)'),
    (11, 'Enlil', 'ŠU.PA', 'ŠU.PA, Enlil', 'Boötes', 'firm', f'{MA}, 137; {ASM}, 276', {'iau': 'Boo'},
     'Arcturus alone (Koch 1989; Koch-Westenholz 1995)'),
    (12, 'Enlil', 'ḪE₂.GAL₂.A.A.U₂', 'Abundant', 'β Com (?)', 'uncertain', f'{MA}, 137, 142; {ASM}, 271',
     {'points': ['β Com']}, 'α Boo or α CVn (Hoffmann)'),
    (13, 'Enlil', 'BAL.TEŠ₂.A', 'Dignity', 'Corona Borealis', 'firm', f'{HS}, 137; {ASM}', {'iau': 'CrB'}, None),
    (14, 'Enlil', 'MAR.GID₂.DA', 'Wagon', 'Ursa Major (the seven stars α–η UMa)', 'firm', f'{MA}, 137; {ASM}, 276',
     {'lines': [['η UMa', 'ζ UMa', 'ε UMa', 'δ UMa', 'α UMa', 'β UMa', 'γ UMa', 'δ UMa']]}, None),
    (15, 'Enlil', 'KA₅.A', 'Fox, Erra', '80–86 UMa (?)', 'uncertain', f'{MA}, 137; {ASM}, 272',
     {'points': ['80 UMa', '86 UMa'], 'label': '80 UMa'}, 'g UMa (Gössmann); part of Ursa Major (Koch-Westenholz)'),
    (17, 'Enlil', 'U₈', 'Ewe, Aya', 'north-eastern Boötes (?)', 'uncertain', f'{MA}, 137; {ASM}, 272',
     {'region': 'β Boo'}, 'η UMa (Gössmann; Weidner); west of α UMa (Hoffmann)'),
    (18, 'Enlil', 'MU.BU.KEŠ₂.DA', 'Hitched Yoke, Anu', 'α Dra (?)', 'uncertain', f'{MA}, 137; {ASM}, 273',
     {'points': ['α Dra']}, 'Draco (Gössmann)'),
    (19, 'Enlil', 'MAR.GID₂.DA.AN.NA', 'Wagon of Heaven, Damkiana', 'Ursa Minor', 'probable', f'{MA}, 137; {ASM}, 276',
     {'iau': 'UMi'}, None),
    (20, 'Enlil', 'IBILA.E₂.MAḪ', 'Heir of the Emah temple', 'α UMi (?)', 'uncertain', f'{MA}, 137; {ASM}, 273',
     {'points': ['α UMi']}, 'β UMi (Gössmann; Weidner)'),
    (22, 'Enlil', 'DINGIR.GUB.BA.MEŠ', 'Standing Gods of Ekur', 'ζ and η Her (?)', 'uncertain', f'{MA}, 138; {ASM}, 278',
     {'lines': [['ζ Her', 'η Her']]}, 'α Her and α, β Oph (Weidner)'),
    (22, 'Enlil', 'DINGIR.TUŠ.A.MEŠ', 'Sitting Gods of Ekur', 'ε, π, ρ, θ Her (?)', 'uncertain', f'{MA}, 138',
     {'lines': [['ε Her', 'π Her', 'ρ Her', 'θ Her']]}, 'μ Vir (Hunger & Pingree 1999, 275)'),
    (23, 'Enlil', 'UZ₃', 'Goat, Gula', 'Lyra with some neighbouring stars', 'firm', f'{MA}, 138; {ASM}, 275',
     {'iau': 'Lyr'}, None),
    (24, 'Enlil', 'UR.GI₇', 'Dog', 'southern part of Hercules', 'probable', f'{MA}, 138; {ASM}, 272',
     {'region': 'β Her'}, 'Hercules (Gössmann; Weidner)'),
    (25, 'Enlil', 'LAMMA', 'Lamassu, Baba\'s minister (bright star of the Goat)', 'Vega (α Lyr)', 'firm',
     f'{MA}, 138; {ASM}, 273', {'points': ['α Lyr']}, None),
    (26, 'Enlil', 'NIN.SAR u ER₃.RA.GAL', 'Ninsar and Erragal', 'ε and ζ Lyr', 'probable', f'{MA}, 138; {ASM}, 272, 274',
     {'points': ['ε1 Lyr', 'ζ1 Lyr'], 'label': 'ζ1 Lyr'}, 'η, θ Lyr (Hoffmann)'),
    (27, 'Enlil', 'UD.KA.DU₈.A', 'Leopard (Panther), Nergal', 'Cygnus, Lacerta and parts of Cassiopeia and Cepheus',
     'probable', f'{MA}, 138; {ASM}, 274', {'iau': 'Cyg'}, 'Cygnus and part of Cepheus (Reiner & Pingree 1981)'),
    (28, 'Enlil', 'ŠAḪ', 'Pig, Damu', 'head and first coil of Draco (?)', 'uncertain', f'{MA}, 138; {ASM}, 273',
     {'lines': [['β Dra', 'γ Dra', 'ξ Dra', 'ν2 Dra', 'β Dra']]}, 'Delphinus (Weidner; Beaulieu et al. 2018)'),
    (29, 'Enlil', 'ANŠE.KUR.RA', 'Horse', 'α, β, γ, δ Cas (?)', 'uncertain', f'{HS}, 138; {ASM}, 273',
     {'lines': [['β Cas', 'α Cas', 'γ Cas', 'δ Cas']]}, 'Equuleus (Gössmann); β, η … Peg (Koch 1995)'),
    (30, 'Enlil', 'LU.LIM', 'Stag', 'eastern Andromeda', 'probable', f'{MA}, 138; {ASM}, 276',
     {'region': '51 And'}, 'α, γ, δ, ε Cas (van der Waerden; Weidner)'),
    (31, 'Enlil', 'ḫarriru, TIR.AN.NA', 'Vole, Rainbow (in the Stag\'s chest)', '18, 31, 32 And (?)', 'uncertain',
     f'{MA}, 138; {ASM}, 273, 275', {'points': ['18 And', 'δ And', '32 And'], 'label': '32 And'}, 'β Cas (Koch 1995)'),
    (33, 'Enlil', 'KA.MUŠ.I₃.GU₇.E', 'Obliterator (red star in the Stag\'s kidney)', 'β And', 'probable',
     f'{MA}, 138; {ASM}, 272', {'points': ['β And']}, 'α Cas (Weidner; Koch 1995)'),
    # I i 34-36: Marduk's star, the Ferry (Neberu), and Jupiter: no fixed-star identification; not drawn.
    # ---- stars of Anu (I i 38 - ii 20) ----
    (38, 'Anu', '1(IKU) GAN₂', 'Field, Ea\'s dwelling', 'α, β, γ Peg and α And (the Square)', 'firm', f'{MA}, 138; {ASM}, 272',
     {'lines': [['α Peg', 'β Peg', 'α And', 'γ Peg', 'α Peg']]}, 'α, 72, 78, ψ Peg (Koch 1989)'),
    (39, 'Anu', 'ŠINUNUTU (SIM.MAḪ)', 'Swallow', 'ε, ζ, θ Peg, α Equ and the western fish of Pisces', 'probable',
     f'{MA}, 138; {ASM}, 276', {'lines': [['γ Psc', 'κ Psc', 'λ Psc', 'ι Psc', 'θ Psc', 'γ Psc']],
                                 'points': ['ε Peg', 'ζ Peg', 'θ Peg', 'α Equ'], 'label': 'ζ Peg'}, None),
    (40, 'Anu', 'A.NU.NI.TU₄', 'Anunitu', 'eastern fish of Pisces and part of the band', 'probable',
     f'{HS}, 138; {ASM}, 270', {'points': ['τ Psc', 'υ Psc', 'φ Psc', 'χ Psc', 'ψ1 Psc'], 'label': 'υ Psc'},
     'τ, υ, φ, χ, ψ Psc and γ Peg (Koch 1989)'),
    (41, 'Anu', 'LU₂.ḪUN.GA₂', 'Hireling, Dumuzi', 'Aries', 'firm', f'{MA}, 138; {ASM}, 273', {'iau': 'Ari'}, None),
    (42, 'Anu', 'MUL.MUL', 'Bristle (Stars)', 'Pleiades', 'firm', f'{MA}, 138; {ASM}, 276',
     {'points': ['η Tau', '17 Tau', '16 Tau', '19 Tau', '20 Tau', '23 Tau', '27 Tau', '28 Tau'], 'label': 'η Tau'}, None),
    (43, 'Anu', 'GU₄.AN.NA', 'Bull of Heaven', 'Taurus', 'firm', f'{MA}, 138; {ASM}, 271', {'iau': 'Tau'}, None),
    (43, 'Anu', 'is lê', 'Bull\'s Jaw, Anu\'s crown', 'Hyades and Aldebaran', 'firm', f'{MA}, 138; {ASM}, 271',
     {'lines': [['ε Tau', 'δ Tau', 'γ Tau', 'θ2 Tau', 'α Tau']], 'label': 'γ Tau'}, None),
    (44, 'Anu', 'SIPA.ZI.AN.NA', 'True Shepherd of Anu, Papsukkal', 'Orion', 'firm', f'{MA}, 138; {ASM}, 276',
     {'iau': 'Ori'}, None),
    (45, 'Anu', 'MAŠ.TAB.BA', 'Twins before the True Shepherd: Lulal and Latarak', 'π3 and π4 Ori (?)', 'uncertain',
     f'{MA}, 138; {ASM}, 273–274', {'points': ['π3 Ori', 'π4 Ori'], 'label': 'π4 Ori'},
     'γ Gem (Hunger & Pingree 1999, 276); γ + ε Gem (Koch 1989)'),
    (47, 'Anu', 'DAR.LUGAL', 'Rooster', 'Lepus', 'probable', f'{MA}, 138; {ASM}, 275', {'iau': 'Lep'},
     'Canis Minor (?) (Reiner & Pingree 1981)'),
    (48, 'Anu', 'KAK.SI.SA₂', 'Arrow, Ninurta', 'Sirius (MA: Canis Major, Canis Minor (?) and parts of Puppis and Pyxis)',
     'firm', f'{MA}, 138; {ASM}, 271', {'points': ['α CMa']}, 'Sirius + α Ori (Koch 1989)'),
    (49, 'Anu', 'PAN', 'Bow, Ištar of Elam', 'δ, ε, σ, ω CMa and κ Pup', 'probable', f'{MA}, 138; {ASM}, 271',
     {'lines': [['ε CMa', 'σ CMa', 'δ CMa', 'ω CMa']], 'points': ['κ1 Pup'], 'label': 'δ CMa'}, None),
    (50, 'Anu', 'MUŠ', 'Snake, Ningišzida', 'Hydra', 'firm', f'{MA}, 138; {ASM}, 276', {'iau': 'Hya'}, None),
    (51, 'Anu', 'UGA', 'Raven, Adad\'s star', 'Corvus and Crater', 'firm', f'{MA}, 138; {ASM}, 275',
     {'iau': 'Crv', 'iau2': 'Crt'}, None),
    (52, 'Anu', 'AB.SIN₂', 'Furrow, Šala', 'α Vir and other stars of Virgo', 'firm', f'{ASM}, 272', {'points': ['α Vir']},
     '74, 82, α Vir (Koch 1989)'),
    (53, 'Anu', 'ZI.BA.AN.NA', 'Scales (the Scorpion\'s horn)', 'Libra and part of Virgo', 'firm', f'{MA}, 138; {ASM}, 275',
     {'iau': 'Lib'}, None),
    (54, 'Anu', 'ZA.BA₄.BA₄', 'Zababa', 'parts of Ophiuchus, Serpens and Aquila', 'uncertain', f'{MA}, 138; {ASM}, 277',
     {'region': 'β Oph'}, 'southern Ophiuchus (Gössmann)'),
    (54, 'Anu', 'TI₈ mušen', 'Eagle', 'most of Aquila', 'firm', f'{MA}, 138; {ASM}, 272', {'iau': 'Aql'}, None),
    (54, 'Anu', 'AD₆', 'Corpse', 'Delphinus (?)', 'uncertain', f'{HS}, 138; {ASM}, 272', {'iau': 'Del'},
     'Antinous (Gössmann); Sagitta / Vulpecula region (Hoffmann)'),
    # I i 55-58: Venus, Mars, Saturn, Mercury: not drawn.
    # ---- stars of Ea (I ii 1-20) ----
    (61, 'Ea', 'KU₆', 'Fish, Ea', 'Piscis Austrinus', 'firm', f'{MA}, 138; {ASM}, 272', {'iau': 'PsA'}, None),
    (62, 'Ea', 'GU.LA', 'Great One, Ea', 'Aquarius', 'firm', f'{MA}, 138; {ASM}, 273', {'iau': 'Aqr'}, None),
    (62, 'Ea', 'NUN.KI', 'Eridu, Ea', 'parts of Puppis and Vela', 'uncertain', f'{ASM}, 272; ζ+ Pup in Reiner & Pingree 1981',
     {'region': 'ζ Pup'}, 'Canopus (Gössmann; Koch 1989; Hoffmann)'),
    (63, 'Ea', 'NIN.MAḪ', 'Ninmah', 'most of Vela', 'probable', f'{MA}, 138; {ASM}, 274', {'iau': 'Vel'}, None),
    (64, 'Ea', 'EN.TE.NA.BAR.ḪUM', 'Mouse, Ningirsu', 'most of Centaurus and probably Crux', 'probable',
     f'{MA}, 138; {ASM}, 272–273', {'iau': 'Cen'}, None),
    (65, 'Ea', 'GAN₂.UR₃', 'Harrow, Mar-biti\'s weapon', 'eastern part of Vela', 'uncertain', f'{MA}, 138; {ASM}, 273',
     {'region': 'μ Vel'}, 'Crux (Gössmann); Ara (?) (Weidner)'),
    (67, 'Ea', 'ŠULLAT u ḪANIŠ', 'Šullat and Ḫaniš', 'μ and ν Cen (?)', 'uncertain', f'{MA}, 138',
     {'points': ['μ Cen', 'ν Cen'], 'label': 'ν Cen'}, 'α and β Cen (Weidner; Koch 1992)'),
    (68, 'Ea', 'NU.MUŠ.DA', 'Numušda, Adad', 'η Cen (?)', 'uncertain', f'{MA}, 138; η or κ Cen: {ASM}, 274',
     {'points': ['η Cen']}, 'Grus (?) (Weidner)'),
    (70, 'Ea', 'UR.IDIM', 'Wild Dog, Kusu', 'Lupus and ζ+ Sco', 'probable', f'{MA}, 138; {ASM}, 274', {'iau': 'Lup'},
     'Serpens (Weidner)'),
    (71, 'Ea', 'GIR₂.TAB', 'Scorpion, Išḫara', 'Scorpius', 'firm', f'{MA}, 138; {ASM}, 275', {'iau': 'Sco'}, None),
    (72, 'Ea', 'GABA.GIR₂.TAB', 'Scorpion\'s Chest, Lisi', 'Antares (α Sco)', 'firm', 'Hoffmann (Stellarium MUL.APIN); H&P page not seen',
     {'points': ['α Sco']}, None),
    (73, 'Ea', 'ŠAR₂.UR₄ u ŠAR₂.GAZ', 'Šarur and Šargaz (the Scorpion\'s sting)', 'λ and υ Sco', 'probable',
     f'{MA}, 138 (λ or υ); {ASM}, 275 (Šarur λ, Šargaz υ)', {'points': ['λ Sco', 'υ Sco'], 'label': 'λ Sco'},
     'λ and ν Sco (Hoffmann)'),
    (75, 'Ea', 'PA.BIL.SAG', 'Pabilsag', 'Sagittarius and probably θ+ Oph', 'probable', f'{MA}, 138; {ASM}, 274',
     {'iau': 'Sgr'}, None),
    (76, 'Ea', 'MA₂.GUR₈', 'Barge', 'ε Sgr', 'probable', f'{MA}, 138; {ASM}, 271', {'points': ['ε Sgr']},
     'α, β Cap (Gössmann); θ Ara (Koch 1992)'),
    (76, 'Ea', 'SUḪUR.MAŠ₂', 'Goatfish', 'Capricornus', 'firm', f'{MA}, 138; {ASM}, 272', {'iau': 'Cap'}, None),
]


def load_stars():
    by = {}
    with open(STARS, encoding='utf-8') as f:
        for ln in f:
            if ln.startswith('#') or ln.startswith('hip'):
                continue
            c = ln.rstrip('\n').split(',')
            if len(c) < 14 or not c[0].isdigit():
                continue
            hip, v, bayer, flam, con = int(c[0]), float(c[6]), c[11], c[12], c[13]
            for d in ([bayer] if bayer else []) + ([flam] if flam else []):
                key = f'{d} {con}'
                if key not in by or v < by[key][1]:
                    by[key] = (hip, v)
    return by


def main():
    stars = load_stars()
    cons = {c['id']: c for c in json.load(open(CONS, encoding='utf-8'))['constellations']}
    missing = []

    def hip(d):
        if d in stars:
            return stars[d][0]
        missing.append(d)
        return None

    out = []
    for i, (line, path, name, gloss, ident, cert, src, fig, alt) in enumerate(E):
        lines, points = [], []
        for k in ('iau', 'iau2'):
            if k in fig:
                for l in cons[fig[k]]['lines']:
                    chain = [p[2] for p in l if len(p) > 2]
                    if len(chain) > 1:
                        lines.append(chain)
        for l in fig.get('lines', []):
            lines.append([h for h in (hip(d) for d in l) if h])
        points = [h for h in (hip(d) for d in fig.get('points', [])) if h]
        label = hip(fig['label']) if 'label' in fig else hip(fig['region']) if 'region' in fig else None
        e = {'n': i + 1, 'line': line, 'path': path, 'name': name, 'gloss': gloss, 'ident': ident, 'cert': cert,
             'src': src}
        if alt:
            e['alt'] = alt
        if lines:
            e['lines'] = lines
        if points:
            e['points'] = points
        if label:
            e['label'] = label
        if 'region' in fig:
            e['region'] = True
        out.append(e)
    if missing:
        sys.exit('not found in stars.csv: ' + ', '.join(missing))
    doc = {
        'source': 'MUL.APIN tablet 1 star list (I i 1 - ii 20). Identifications: Hunger & Pingree 1989 (MUL.APIN, AfO Beiheft 24), '
                  'Hunger & Steele 2018 (The Babylonian Astronomical Compendium MUL.APIN), Hunger & Pingree 1999 (Astral Sciences '
                  'in Mesopotamia), as cited in the IAU All Skies Encyclopaedia, Planetarium Babylonicum 2.0 (CC BY 4.0). Names after '
                  'Oracc GKAB Mul-Apin 1 (Q002715, CC BY-SA 3.0). Figures: IAU lines of d3-celestial (BSD-3) or simple chains '
                  '(ours). Built by scripts/skycultures/build_mulapin.py.',
        'entries': out,
    }
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(doc, f, ensure_ascii=False, separators=(',', ':'))
        f.write('\n')
    print(len(out), 'entries,', os.path.getsize(OUT), 'bytes')


if __name__ == '__main__':
    main()
