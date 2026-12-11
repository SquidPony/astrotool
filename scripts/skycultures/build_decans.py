"""Build AstroTool/wwwroot/data/decans.json: the Egyptian decans with the star identifications published for them.

Facts only, each with its source and page; no prose copied. What was read (2026-12-11):

- Decan names, order and their numbers in the T and K families of diagonal-star-table lists: the "Decans" table of the
  Ancient Egyptian Astronomy database (S. Symons et al., aea.mcmaster.ca; translations there follow Neugebauer & Parker,
  Egyptian Astronomical Texts). Only rows with a T or a K number are kept. No licence stated: names and numbers are
  used as facts with citation. The database's yod (dotless i + U+0357) is written ỉ.
- L18: J. Lull 2018, "Ancient Egyptian constellation of WjA (Boat) and its link to Sagittarius in the Ptolemaic and
  Roman era", Aula Orientalis 36/2, 257-277: Table 4 (p. 264, "likely equivalence") and pp. 260-262; Leitz 1995 as
  he cites it (pp. 90, 96); Table 3 (p. 264): the Book of Nut's dates for decans 10-18 and Sirius ("birth" IV prt 16).
  Journal copyright; used as facts with citation.
- ASE: IAU All Skies Encyclopaedia (ase.exopla.net), Egyptian pages Wia, Kenemu, Qed, Qedty, Bawy, Aret, Sah and
  "Egyptian (All Terms)" (oldid 50882), CC BY 4.0, authors S. M. Hoffmann, J. A. Belmonte, E. Mamajek, Y. Azkarrula,
  A. Maravelia. They quote C. Leitz 1995 (Altägyptische Sternuhren, OLA 62) with pages and report J. A. Belmonte &
  J. Lull 2023 (Astronomy of Ancient Egypt, Springer; Table 4.7) and Belmonte 2003. Neither book was seen here.
- STEL: Stellarium sky culture "egyptian" (github.com/Stellarium/stellarium-skycultures, egyptian/index.json),
  GPL-2.0; contributed by K. Berglund after J. A. Belmonte, "A Map of the Ancient Egyptian Firmament", reworked by
  S. M. Hoffmann. Its figures for Waty Bekety, Chematy, Sheep, Kenemet and Khanuwy Fish: the HIP numbers only.

cert: "firm" (agreed across the sources read), "probable" (stated without a query by its author, but disputed by
another), "uncertain" (hedged by its author, known to us only from a figure without wording, or only a region).
Figures: the identified stars as points, or a simple chain (ours, not the sources'). Other views ("alts") carry their
own stars and are drawn dashed as "other views".

A region-only identification (qdty) is drawn but not computed: the Tools card computes only star identifications.
The same tables are written to AstroTool.Core/Sky/Decans.Data.cs for the Tools card.

Run: python -I scripts/skycultures/build_decans.py  (from the repository root)
"""
import json, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STARS = os.path.join(ROOT, 'AstroTool.Core', 'Data', 'stars.csv')
OUT = os.path.join(ROOT, 'AstroTool', 'wwwroot', 'data', 'decans.json')
OUT_CS = os.path.join(ROOT, 'AstroTool.Core', 'Sky', 'Decans.Data.cs')

L18 = 'Lull 2018 (Aula Orientalis 36/2)'
LZ = 'Leitz 1995'
BL = 'Belmonte & Lull 2023'
ASE = 'IAU All Skies Encyclopaedia'
STEL = 'Stellarium "egyptian" (after Belmonte)'

# The decan list: (name, T number, K number, gloss, gloss source). From the AEA "Decans" table, rows with T or K.
DECANS = [
    ('ṯmꜣt ḥrt', '35', '6', 'upper wings', 'ASE "Tjamat": wings'),
    ('ṯmꜣt ẖrt', '36', '7', 'lower wings', 'ASE "Tjamat": wings'),
    ('wšꜣtỉ', '1a', '8', '', ''),
    ('wšꜣty bkꜣty', '1', None, '', ''),
    ('bkꜣtỉ', '1b', '9', '', ''),
    ('ỉpḏs', '2', None, 'bright star', 'ASE "Ipedjes"'),
    ('sšpt', None, '10', '', ''),
    ('sbšsn', '3', None, 'sage\'s star', 'ASE "Sebsesen"'),
    ('tpy-ꜥ ḫntt', None, '11', 'predecessor of Khentet', L18 + ', 261'),
    ('ḫntt ḥrt', '4', '12', 'upper Khentet', L18 + ', 260'),
    ('ḫntt ẖrt', '5', '13', 'lower Khentet', L18 + ', 260'),
    ('ṯms n ḫntt', '6', '14', 'the red (star) of Khentet', L18 + ', 260'),
    ('ḳdty', '7', None, 'two nets', 'ASE "Qedty"'),
    ('spty', None, '15a', '', ''),
    ('sꜣptỉ ḫnwy', None, '15', '', ''),
    ('"ḫnwy"', '8', None, '(two) Khenwy-fishes', L18 + ', 261'),
    ('ḫnwy', None, '15b', '(two) Khenwy-fishes', L18 + ', 261'),
    ('ḥry-ỉb wỉꜣ', '9', '16', '(the star) in the middle of the boat', L18 + ', 261'),
    ('"crew"', '10', None, '', ''),
    ('sšmw', None, '17', 'guides', L18 + ', 261'),
    ('knmw', '11', '18', '', ''),
    ('tpy-ꜥ smd', None, '19', 'which is before Semed', L18 + ', 262'),
    ('smd srt', '12', None, '', ''),
    ('smd', '12a', '20', '', ''),
    ('srt', '13', '21', 'sheep', STEL),
    ('sꜣwy srt', '14', '22', '', ''),
    ('ẖry ḫpd srt', '15', '23', '', ''),
    ('tpy-ꜥ ꜣḫwy', '16', '24', '', ''),
    ('ỉmy-ḫt ꜣḫwy', '17', None, '', ''),
    ('ꜣḫwy', '18', '25', 'two spirits', 'ASE "Egyptian (All Terms)"'),
    ('bꜣwy', '19', '26', 'two souls', 'ASE "Bawy"'),
    ('ḫntw ḥrw', None, '27', '', ''),
    ('ḫntw ẖrw', None, '28', '', ''),
    ('ḳd', '20', '29', 'net, circle', 'ASE "Qed"'),
    ('sꜣwy ḳd', None, '30', '', ''),
    ('ḫꜣw', '21', '31', '', ''),
    ('ꜥrt', '22', '32', 'jaw', 'ASE "Aret"'),
    ('ẖry ꜥrt', '23', None, '', ''),
    ('rmn ḥry (sꜣḥ)', '24', '33', 'upper arm (of Sah)', 'ASE "Sah"'),
    ('rmn ẖry (sꜣḥ)', '25', '34', '', ''),
    ('rmn sꜣḥ', None, '35', '', ''),
    ('ꜥbwt', '26', None, 'trident', 'ASE "Sah"'),
    ('wꜥrt ẖrt (sꜣḥ)', '27', None, 'below the thigh', 'ASE "Sah"'),
    ('tpy-ꜥ spdt', '28', None, '', ''),
    ('spdt', '29', '36', 'Sopdet (Sothis)', ''),
    ('tpy-ꜥ knmt', None, '1', '', ''),
    ('knmt', '30', '2', 'cow (?)', 'ASE "Egyptian (All Terms)"'),
    ('sꜣwy knmt', '31', None, '', ''),
    ('ẖry ḫpd n knmt', '32', '3', '', ''),
    ('ḥꜣt ḫꜣw', '33', None, '', ''),
    ('ḥꜣt ḏꜣt', None, '4', '', ''),
    ('pḥwy ḫꜣw', '34', None, '', ''),
    ('pḥwy ḏꜣt', None, '5', '', ''),
]

# The Book of Nut's dates in the civil calendar (Lull 2018, Table 3, p. 264; Sirius from the text quoted there).
BOOK_OF_NUT = {
    'tpy-ꜥ ḫntt': 'III šmw 26', 'ḫntt ḥrt': 'IV šmw 6', 'ḫntt ẖrt': 'IV šmw 16', 'ṯms n ḫntt': 'IV šmw 26',
    'sꜣptỉ ḫnwy': 'I ꜣḫt 6', 'ḥry-ỉb wỉꜣ': 'I ꜣḫt 16', 'sšmw': 'I ꜣḫt 26', 'knmw': 'II ꜣḫt 6', 'tpy-ꜥ smd': 'II ꜣḫt 16',
    'spdt': 'IV prt 16',
}

# Identified groups: id, the decans it stands for (the first names the group on the sky unless 'name' is given),
# ident text, cert, who, source, figure, other views.
# figure: {'points': [...], 'lines': [[...]], 'label': d, 'region': d}
G = [
    dict(id='wsAty-bkAty', decans=['wšꜣty bkꜣty', 'wšꜣtỉ', 'bkꜣtỉ'], ident='Crux (α, β, γ, δ Cru)', cert='uncertain',
         who='Belmonte', src=f'{STEL}: figure "Waty Bekety" (HIP only, no wording)',
         fig={'lines': [['γ Cru', 'δ Cru', 'α1 Cru', 'β Cru', 'γ Cru']], 'label': 'γ Cru'}),
    dict(id='TmAt', decans=['ṯmꜣt ḥrt', 'ṯmꜣt ẖrt'], name='ṯmꜣt ḥrt, ẖrt', ident='ε, ι Car and δ, κ Vel (the "False Cross")', cert='uncertain',
         who='Belmonte', src=f'{STEL}: figure "Chematy" (HIP only, no wording)',
         fig={'lines': [['κ Vel', 'δ Vel', 'ε Car', 'ι Car', 'κ Vel']], 'label': 'δ Vel'}),
    dict(id='xntt-Hrt', decans=['ḫntt ḥrt'], ident='α² Lib (Zubenelgenubi)', cert='uncertain', who='Lull',
         src=f'{L18}, Table 4 p. 264; p. 261: only approximate, west of Antares', fig={'points': ['α2 Lib']},
         alts=[dict(who='Leitz', ident='γ Lup', src=f'{LZ}, 96, as cited by {L18}, 260', fig={'points': ['γ Lup']})]),
    dict(id='xntt-Xrt', decans=['ḫntt ẖrt'], ident='γ Lib', cert='uncertain', who='Lull',
         src=f'{L18}, Table 4 p. 264; p. 261: only approximate, west of Antares', fig={'points': ['γ Lib']},
         alts=[dict(who='Leitz', ident='ζ Sco', src=f'{LZ}, 96, as cited by {L18}, 260', fig={'points': ['ζ2 Sco']})]),
    dict(id='Tms-n-xntt', decans=['ṯms n ḫntt'], ident='Antares (α Sco)', cert='probable', who='Lull',
         src=f'{L18}, 260 and Table 4 p. 264 (after Lull 2004, Göttinger Miszellen 199)', fig={'points': ['α Sco']},
         alts=[dict(who='Leitz', ident='ε Sco', src=f'{LZ}, 96, as cited by {L18}, 260', fig={'points': ['ε Sco']})]),
    dict(id='qdty', decans=['ḳdty'], ident='a pair of nets south of Sagittarius, one of them Corona Australis',
         cert='uncertain', who='Belmonte & Lull', region=True,
         src=f'Belmonte 2003, Lull 2004, kept in {BL}, Table 4.7, as reported by {ASE} "Qedty"',
         fig={'region': 'α CrA', 'lines': [['ε CrA', 'γ CrA', 'α CrA', 'β CrA', 'δ CrA', 'ζ CrA']]},
         alts=[dict(who='Leitz', ident='η Sgr', src=f'{LZ}, 89, quoted in {ASE} "Qedty"', fig={'points': ['η Sgr']})]),
    dict(id='xnwy', decans=['sꜣptỉ ḫnwy', '"ḫnwy"', 'ḫnwy'], ident='Shaula and Lesath (λ, υ Sco)', cert='probable',
         who='Lull', src=f'{L18}, 261 ("very possible") and Table 4 p. 264 (printed "α Sco Shaula"; Shaula is λ Sco)',
         fig={'points': ['λ Sco', 'υ Sco'], 'label': 'λ Sco'},
         alts=[dict(who='Belmonte', ident='α, β¹, ι Sgr and HIP 97749 (two fish)', src=f'{STEL}: figure "Khanuwy Fish"',
                    fig={'lines': [['β1 Sgr', 'ι Sgr'], ['α Sgr', 97749]], 'label': 'α Sgr'})]),
    dict(id='Hry-ib-wiA', decans=['ḥry-ỉb wỉꜣ'], ident='Kaus Australis (ε Sgr)', cert='probable', who='Lull; Belmonte & Lull',
         src=f'{L18}, 261 and Table 4 p. 264; {BL} ("strongly believe"), as reported by {ASE} "Wia"', fig={'points': ['ε Sgr']},
         alts=[dict(who='Leitz', ident='Nunki (σ Sgr), or τ Sgr', src=f'{LZ}, 90, as cited by {L18}, 261 and {ASE} "Wia"',
                    fig={'points': ['σ Sgr', 'τ Sgr'], 'label': 'σ Sgr'})]),
    dict(id='sSmw', decans=['sšmw'], ident='Nunki (σ Sgr), with φ and ζ Sgr', cert='probable', who='Lull',
         src=f'{L18}, Table 4 p. 264 (σ); p. 261 (the group of φ, σ and Ascella, printed "38-θ": Ascella is ζ, 38 Sgr)',
         fig={'lines': [['φ Sgr', 'σ Sgr', 'ζ Sgr']], 'label': 'σ Sgr'}),
    dict(id='knmw', decans=['knmw'], ident='ρ¹ Sgr (44 Sgr) and the stars about π Sgr (ο, ξ², ρ¹)', cert='probable',
         who='Lull; Belmonte & Lull',
         src=f'{L18}, 262 and Table 4 p. 264; {BL}, as reported by {ASE} "Kenemu"',
         fig={'points': ['ρ1 Sgr', 'π Sgr', 'ο Sgr', 'ξ2 Sgr'], 'label': 'ρ1 Sgr'},
         alts=[dict(who='Leitz', ident='λ Aql, or Unukalhai (α Ser)', src=f'{LZ}, 91, quoted in {ASE} "Kenemu" (refuted by {BL})',
                    fig={'points': ['λ Aql', 'α Ser'], 'label': 'λ Aql'})]),
    dict(id='srt', decans=['srt'], ident='Grus (α, γ, δ¹, ε Gru)', cert='uncertain', who='Belmonte',
         src=f'{STEL}: figure "Sheep" (HIP only, no wording)',
         fig={'lines': [['γ Gru', 'α Gru', 'ε Gru', 'δ1 Gru', 'γ Gru']], 'label': 'α Gru'}),
    dict(id='bAwy', decans=['bꜣwy'], ident='a pair of stars in Pegasus or Cetus (not drawn)', cert='uncertain',
         who='Belmonte & Lull', src=f'{BL}, as reported by {ASE} "Bawy"', fig={},
         alts=[dict(who='Leitz', ident='ζ and χ Cet (if the emendation to bꜣwy holds; else γ Per or θ Cet)',
                    src=f'{LZ}, 92, quoted in {ASE} "Bawy"', fig={'points': ['ζ Cet', 'χ Cet'], 'label': 'ζ Cet'})]),
    dict(id='qd', decans=['ḳd'], ident='the head of Cetus (α, γ, ν, ξ², μ Cet)', cert='probable', who='Belmonte & Lull',
         src=f'Belmonte 2003, Lull 2004, {BL}, as reported by {ASE} "Qed" (stars after Maravelia 2006, 450)',
         fig={'lines': [['α Cet', 'μ Cet', 'ξ2 Cet', 'ν Cet', 'γ Cet', 'α Cet']], 'label': 'γ Cet'},
         alts=[dict(who='Leitz', ident='α And (which he rejects himself)', src=f'{LZ}, 92, quoted in {ASE} "Qed"',
                    fig={'points': ['α And']})]),
    dict(id='xAw', decans=['ḫꜣw'], ident='the Pleiades', cert='uncertain', who='ASE',
         src=f'{ASE} "Egyptian (All Terms)", note to Khau (no reference given)',
         fig={'points': ['η Tau', '17 Tau', '16 Tau', '19 Tau', '20 Tau', '23 Tau', '27 Tau', '28 Tau'], 'label': 'η Tau'}),
    dict(id='art', decans=['ꜥrt'], ident='the Hyades', cert='probable', who='Belmonte & Lull',
         src=f'{BL}, as reported by {ASE} "Aret"',
         fig={'lines': [['ε Tau', 'δ Tau', 'γ Tau', 'θ1 Tau']], 'label': 'γ Tau'}),
    dict(id='rmn-Hry', decans=['rmn ḥry (sꜣḥ)'], ident='π⁵ Ori', cert='probable', who='Belmonte et al.',
         src=f'{ASE} "Sah", table of Sah\'s stars (column "Belmonte+"); {LZ}, 93-94 leaves it open',
         fig={'points': ['π5 Ori']}),
    dict(id='rmn-Xry', decans=['rmn ẖry (sꜣḥ)'], ident='γ Tau', cert='uncertain', who='Leitz',
         src=f'{LZ}, 93-94, as reported by {ASE} "Sah"', fig={'points': ['γ Tau']}),
    dict(id='abwt', decans=['ꜥbwt'], ident='Rigel (β Ori), or β Eri', cert='uncertain', who='Leitz',
         src=f'{LZ}, 93-94, as reported by {ASE} "Sah"', fig={'points': ['β Ori', 'β Eri'], 'label': 'β Ori'}),
    dict(id='wart-Xrt', decans=['wꜥrt ẖrt (sꜣḥ)'], ident='ζ Ori', cert='uncertain', who='Leitz',
         src=f'{LZ}, 93-94, as reported by {ASE} "Sah"', fig={'points': ['ζ Ori']}),
    dict(id='spdt', decans=['spdt'], ident='Sirius (α CMa)', cert='firm', who='all',
         src=f'{L18}, 262 ("Sepedet-Sirius"); one of the few names in wide agreement (Porceddu et al. 2018, Open Astronomy 27, 243)',
         fig={'points': ['α CMa']}),
    dict(id='knmt', decans=['knmt'], ident='β, δ, ε CMa with Sirius', cert='uncertain', who='Belmonte',
         src=f'{STEL}: figure "Kenemet" (HIP only, no wording)',
         fig={'lines': [['δ CMa', 'α CMa', 'β CMa', 'ε CMa', 'δ CMa']], 'label': 'δ CMa'}),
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
            by.setdefault(f'#{hip}', (hip, v))
            for d in ([bayer] if bayer else []) + ([flam] if flam else []):
                key = f'{d} {con}'
                if key not in by or v < by[key][1]:
                    by[key] = (hip, v)
    return by


def main():
    stars = load_stars()
    missing = []

    def hip(d):
        key = f'#{d}' if isinstance(d, int) else d
        if key in stars:
            return stars[key][0]
        missing.append(str(d))
        return None

    def figure(fig):
        out = {}
        lines = [[h for h in (hip(d) for d in l) if h] for l in fig.get('lines', [])]
        points = [h for h in (hip(d) for d in fig.get('points', [])) if h]
        if lines:
            out['lines'] = lines
        if points:
            out['points'] = points
        lab = fig.get('label') or fig.get('region')
        if lab:
            out['label'] = hip(lab)
        if 'region' in fig:
            out['region'] = True
        return out

    names = [d[0] for d in DECANS]
    group_of = {}
    entries = []
    for g in G:
        for d in g['decans']:
            if d not in names:
                sys.exit('decan not in the list: ' + d)
            if d in group_of:
                sys.exit('decan in two groups: ' + d)
            group_of[d] = g['id']
        first = g['decans'][0]
        gloss = next(x[3] for x in DECANS if x[0] == first)
        e = {'id': g['id'], 'name': g.get('name', first),
             'gloss': gloss, 'decans': g['decans'], 'ident': g['ident'], 'cert': g['cert'], 'who': g['who'], 'src': g['src']}
        e.update(figure(g['fig']))
        if g.get('alts'):
            e['alts'] = []
            for a in g['alts']:
                x = {'who': a['who'], 'ident': a['ident'], 'src': a['src']}
                x.update(figure(a['fig']))
                e['alts'].append(x)
        entries.append(e)
    decans = []
    for i, (name, t, k, gloss, gsrc) in enumerate(DECANS):
        d = {'n': i + 1, 'name': name}
        if t:
            d['t'] = t
        if k:
            d['k'] = k
        if gloss:
            d['gloss'] = gloss
            if gsrc:
                d['glossSrc'] = gsrc
        if name in group_of:
            d['group'] = group_of[name]
        if name in BOOK_OF_NUT:
            d['bookOfNut'] = BOOK_OF_NUT[name]
        decans.append(d)
    if missing:
        sys.exit('not found in stars.csv: ' + ', '.join(missing))
    doc = {
        'source': 'Egyptian decans. Names, order, T and K numbers: Ancient Egyptian Astronomy database (S. Symons et al., '
                  'aea.mcmaster.ca), Decans table. Identifications: J. Lull 2018 (Aula Orientalis 36/2, 257-277); C. Leitz 1995 '
                  '(Altägyptische Sternuhren) and J. A. Belmonte & J. Lull 2023 (Astronomy of Ancient Egypt) as cited there or '
                  'in the IAU All Skies Encyclopaedia (CC BY 4.0); figures of the Stellarium sky culture "egyptian" (GPL-2.0, '
                  'after J. A. Belmonte). Dates: the Book of Nut as tabulated by Lull 2018, Table 3. Figures as chains or '
                  'points: ours. Built by scripts/skycultures/build_decans.py.',
        'decans': decans,
        'entries': entries,
    }
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(doc, f, ensure_ascii=False, separators=(',', ':'))
        f.write('\n')
    print(len(decans), 'decans,', len(entries), 'identified groups,', os.path.getsize(OUT), 'bytes')
    write_cs(decans, entries)


def cs(s):
    return 'null' if s is None else '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'


def hips_of(e):
    out = []
    for l in e.get('lines', []):
        out += l
    out += e.get('points', [])
    if not out and e.get('label'):
        out = [e['label']]
    seen = []
    for h in out:
        if h not in seen:
            seen.append(h)
    return seen


def write_cs(decans, entries):
    """The same tables for AstroTool.Core (the Tools card computes from them; DecanTests checks both agree)."""
    L = ['// <auto-generated> by scripts/skycultures/build_decans.py from the tables that also write',
         '// AstroTool/wwwroot/data/decans.json. Do not edit by hand: change the script and run it.',
         'namespace AstroTool.Core.Sky;', '', 'public static partial class Decans', '{',
         '    /// <summary>The decans of the T and K lists, in the AEA database\'s order.</summary>',
         '    public static readonly IReadOnlyList<Decan> All = new Decan[]', '    {']
    for d in decans:
        L.append(f'        new({d["n"]}, {cs(d["name"])}, {cs(d.get("t"))}, {cs(d.get("k"))}, {cs(d.get("gloss", ""))}, '
                 f'{cs(d.get("glossSrc", ""))}, {cs(d.get("group"))}, {cs(d.get("bookOfNut"))}),')
    L += ['    };', '', '    /// <summary>The identified groups: the default identification and the other views.</summary>',
          '    public static readonly IReadOnlyList<DecanGroup> Groups = new DecanGroup[]', '    {']
    for e in entries:
        alts = ', '.join(f'new DecanView({cs(a["who"])}, {cs(a["ident"])}, {cs(a["src"])}, new[] {{ {", ".join(map(str, hips_of(a)))} }})'
                         for a in e.get('alts', []))
        hs = ', '.join(map(str, hips_of(e))) if not e.get('region') else ''
        L.append(f'        new({cs(e["id"])}, new[] {{ {", ".join(cs(x) for x in e["decans"])} }}, {cs(e["ident"])}, {cs(e["cert"])}, '
                 f'{cs(e["who"])}, {cs(e["src"])}, new int[] {{ {hs} }}, new DecanView[] {{ {alts} }}, {"true" if e.get("region") else "false"}),')
    L += ['    };', '}', '']
    with open(OUT_CS, 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(L))
    print('wrote', os.path.relpath(OUT_CS, ROOT))


if __name__ == '__main__':
    main()
