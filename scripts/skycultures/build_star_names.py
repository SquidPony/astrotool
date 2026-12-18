"""Build the "Names in other cultures" tables (AstroTool.Core/Data/StarNames/*.csv) and their source note.

Two files, one per licence family, so that the share-alike data stays apart:

  star-names-cc-by.csv     CC BY 4.0 / CC BY: Stellarium "indian_nakshatras" and "norse_edda" (CC BY 4.0), the IAU
                           WGSN's notes on the origin of IAU names (exopla.net; "CC BY normally"), and this app's
                           own Egyptian decan identifications (data/decans.json, shared under CC BY 4.0).
  star-names-cc-by-sa.csv  CC BY-SA: Stellarium sky cultures under CC BY-SA 4.0, and this app's MUL.APIN list
                           (data/mulapin.json, after Oracc GKAB, shared under CC BY-SA 3.0; those rows keep 3.0).

Only sources whose licence allows adaptation in this app are read. Left out on purpose (see the README this script
writes): CC BY-ND and CC BY-NC(-ND/-SA) sky cultures, GPL ones, withdrawn cultures (Ojibwe, Lakota), and anything a
source marks as restricted.

Inputs are pinned: Stellarium files at one commit, the IAU page as retrieved on one day; each is checked against its
SHA-256 below before use. Fetch them into a cache folder first (the script prints the commands if a file is missing):

  python -I scripts/skycultures/build_star_names.py <cache-dir>     (from the repository root)

Row fields: culture_id, culture, region, period, evidence, name, native, meaning, hips, refers_to, certainty, note,
source, licence. "hips" is a space-separated list of Hipparcos numbers (the stars the name refers to: one star, or
the stars of an asterism as the source draws it). "evidence" is the source's own class of the culture (Stellarium's
classification), "certainty" the source's own label where it has one, else "as given by <source>".
"""
import csv, hashlib, html, io, json, os, re, sys, unicodedata

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STARS = os.path.join(ROOT, 'AstroTool.Core', 'Data', 'stars.csv')
MULAPIN = os.path.join(ROOT, 'AstroTool', 'wwwroot', 'data', 'mulapin.json')
DECANS = os.path.join(ROOT, 'AstroTool', 'wwwroot', 'data', 'decans.json')
OUT_DIR = os.path.join(ROOT, 'AstroTool.Core', 'Data', 'StarNames')

STEL_COMMIT = 'c13f4e136ecb612c7ba4ecf06a7f57fa1c6d50bf'  # Stellarium/stellarium master, 2026-12-18T09:07:14Z
STEL_RAW = 'https://raw.githubusercontent.com/Stellarium/stellarium/' + STEL_COMMIT + '/skycultures/'
IAU_URL = 'https://exopla.net/star-names/modern-iau-star-names/'
IAU_DATE = '2026-12-18'

SHA = {
    'anutan/index.json': 'd31f7d810893281447c67a03cff11e06c7bd813a0c0ea1dcda5b5f176fb7e19d',
    'anutan/description.md': '85efb64ce7e6beb890edf41d946795195686db8d713d07736cdfdb6691259409',
    'boorong/index.json': 'e06f1a159c4c2344c946c285002bb8c9987669b21da31987ea9fadcad53def34',
    'boorong/description.md': '6dfcc6ecff631cdab49d76babe515a216ec77c92e6a70d16fc81da6911653c61',
    'chinese/index.json': 'f81e5d65a5b1c2e48d93fe30e2c4d0d1507352a0cd50ca6cbd209b65008b2674',
    'chinese/description.md': 'f0dec3d4fb115bb8d5667e96fb9af0450f33489ec02747c8229903c15b3a2cac',
    'chinese_song_dynasty/index.json': '4ae4995203985f2f67f454cc96cf9e33a3fd8892387562c6dc2691fd050e966d',
    'chinese_song_dynasty/description.md': '6183766d9f453a3fe456b8b9b0a897a4714a23b3e04fafeb124fdf3796f41e19',
    'hawaiian_starlines/index.json': 'a8eca92b95045238fc3cdf2a74f2defec963385e986e9d6da38a6da443c5086c',
    'hawaiian_starlines/description.md': '8f8db5a56ae08f853ede4d1916194617d0293a1a895eaf0ea397e6682e05c601',
    'indian/index.json': '315064d1c41bb5cb20db27e0101bf86e64e6c20277101d102777ee8d2b4d3878',
    'indian/description.md': '4b8b9461edf78f2359b15e01b2c7490ac5e986d4356f6854207a513a43e814ce',
    'indian_nakshatras/index.json': '382b4d0d82d50cbe407994e45575aae892b82b795da8e8e8049ac5788cf67628',
    'indian_nakshatras/description.md': 'bdd940a0c40d892213a17dbeef04c6f38cacf869f80a476099104633b6ee55a1',
    'maori/index.json': '4ca531674f856b22697d85231c8a6cc71fcfa885f6e0e15b184eb541a0f40374',
    'maori/description.md': 'e8983e1920fb35ff7ebb1b7039e58efb3f5e9feec41905bc2bdf701636eb7839',
    'mongolian/index.json': 'f6397a6ca2422f468fc14aa5b88477c47a5ef66917e30fe25991dbb9c33e7fbe',
    'mongolian/description.md': 'f2afc2e1219117d679a8879a45bb12d0afcdb3ed36d1e0dffb072c5b31aae37d',
    'norse_edda/index.json': 'f243afd16065ec762e9c631e315a6b3f25e763d296709fd834032067ebe1cc86',
    'norse_edda/description.md': 'a6074ca7a1c85fc331b15eeb94b208dd4b53edf0e1b2fd67e867c24e5eb37b21',
    'ruanui_sky_tahiti_and_society_islands/index.json': '4fb43c3ba2646d61c13a5c0787cf41cd9a32fa2fd6c6bf9663ea2bca4023bd3a',
    'ruanui_sky_tahiti_and_society_islands/description.md': 'fadeab54d736586108da382e2bffd910b3b8dd4c3d9512876b42c9d0f74d33e1',
    'russian_siberian/index.json': '19273213f753283ed499ef3b7512144c2edf6fadea714e8ac2e49edded3065e9',
    'russian_siberian/description.md': '18043fe8558191c5af3a7e339b24f0c62e2661c5735c541a3b7cb30ef2519aa0',
    'samoan/index.json': '38a1fa5ea2ca375df5a1f05a08675ca4515cef0182cd7334b2ef686a1b19b83f',
    'samoan/description.md': '48807e6083d15cdeae8ddce3cf5807514c45d8291c80c314a537616a9351b4fa',
    'seri/index.json': 'ea0bd109195e2c8430a76cbb07edec8976de927227866b6c962407dd6e14c037',
    'seri/description.md': '458257fd208d8d8b8a13e17e2fa472081ad320aa80933143f51d3553a3d0d76e',
    'tongan/index.json': '7c0dd33afaaa262b564f70c34d6b0ff941231980e7c06579cb0e13e5b2f7dafb',
    'tongan/description.md': 'e96f3db8f108ca7ff3b6951e3bad8162f3bc85c64f04f5117034d954406984e6',
    'vanuatu_netwar/index.json': '8b8e0c4f6210bc5f146e1889cdcba22bdb9cc703810e2bcb7c551e2350a0ecec',
    'vanuatu_netwar/description.md': '6b2200f128f0b9945fa780325c2c94ca80a4dc8145274d528b4c77e24f250efc',
    'iau/page.html': 'fd03ee75a04eb3bc789de8cfa2be6f3fd6970b6e4793db67ccec87278c0658b5',
}

# Stellarium star names (common_names), CC BY-SA 4.0 (each culture's description.md "License" section, checked at
# the pinned commit). (id, display name, authors as the description gives them, period as the description states it,
# brightest V to include). Chinese cultures are large, so only their brightest stars are kept.
STEL_SA = [
    ('chinese', 'Chinese (traditional)', 'K. Berglund; Sun Shuwei after Yi Shitong 1981', 'modern traditional names (Yi Shitong, Chinese and Western Contrast Star Chart and Catalogue 1950.0)', 2.0),
    ('chinese_song_dynasty', 'Chinese (Song dynasty)', 'Stellarium contributors after the Xinyixiangfayao star map (Su Song)', 'observations of 1052 CE (Song dynasty)', 2.5),
    ('indian', 'Indian (Vedic)', 'T. Saha and the sanskrit-coders community', '', 3.5),
    ('hawaiian_starlines', 'Hawaiian (star lines)', 'Kamehameha Schools Kapālama celestial navigation class (2017), after Nainoa Thompson', 'star lines used 2013–17 on the Mālama Honua voyage', 3.5),
    ('maori', 'Māori', 'D. Smale', '', 3.5),
    ('samoan', 'Samoan', 'J. Fitisemanu, with Samoan cultural custodians', '', 3.5),
    ('tongan', 'Tongan', 'D. Smale', '', 3.5),
    ('ruanui_sky_tahiti_and_society_islands', 'Tahitian (Ruanui sky)', 'C. Briant, L. Prokop, R. Plichart, T. Guillaud-Saumur, with Fa\'afaite i te Ao Ma\'ohi and Te Fare Hiroà no Vavau', '', 3.5),
    ('anutan', 'Anutan', 'D. Smale after Feinberg 1998', 'fieldwork published 1998 (Feinberg)', 3.5),
    ('vanuatu_netwar', 'Vanuatu (Netwar, Tanna)', 'D. M. Ramík, with elders of Tanna', '', 3.5),
    ('boorong', 'Boorong (Wergaia)', 'J. Morieson and A. Cherney', 'recorded 1857 by W. Stanbridge; identifications by J. Morieson', 3.5),
    ('mongolian', 'Mongolian', 'A. Lagain and B. Rousseau, from oral tales', '', 3.5),
    ('seri', 'Seri (Comcaac)', 'R. Pérez-Enríquez', '', 3.5),
    ('russian_siberian', 'Russian (Siberian)', 'A. Wolf', '', 3.5),
]

# Stellarium asterisms (constellations), CC BY 4.0: the name refers to a small group; kept when it has at most
# MAX_ASTERISM stars. Certainty: the culture's own statement.
STEL_BY_ASTERISMS = [
    ('indian_nakshatras', 'Indian (Nakshatras)', 'S. M. Hoffmann (with B. S. Shylaja)',
     'one source: the nakshatras of the Athmanathaswamy temple, Tirupperunthurai, 10th century CE',
     'as given by Stellarium "indian_nakshatras" (one historical source)'),
    ('norse_edda', 'Norse (Edda)', 'Stellarium contributors after Eddic scholarship',
     'myths of the 13th-century Edda (Snorri Sturluson); no constellation records survive from the time',
     'reconstruction, "not always certain (in some cases even speculative)" (Stellarium "norse_edda")'),
]
MAX_ASTERISM = 8

# The description's own remarks on single nakshatras (indian_nakshatras/description.md, "Constellations").
NAKSHATRA_NOTES = {
    'Krittika': 'the meaning of the name is uncertain',
    'Vishakha': 'only α and β Lib are certain',
    'Jyeshtha': 'what the name signifies is unknown',
    'Mula': 'may be a group of up to ten stars or a pattern of bright and dark Milky Way clouds',
    'Magha': 'sometimes Regulus alone, sometimes a zigzag of four stars',
    'Chitra': 'usually Spica alone; this temple draws it as two stars',
}

# Ruanui also lists codes of a modern alphanumeric nomenclature (Prokop, "Nomenclature alphanumérique des étoiles du
# ciel tahitien": "A2a", "A7/9", "A5/T5"): catalogue labels, not names; left out.
CATALOGUE_LABEL = re.compile(r'^[A-Z]\d+[a-z]?(/[A-Z]?\d+[a-z]?)?$')

IAU_V_LIMIT = 2.5   # IAU-named stars this bright get a row with their name's origin

STELLARIUM_LICENCE_SA = 'CC BY-SA 4.0'
STELLARIUM_LICENCE_BY = 'CC BY 4.0'


def sha256(path):
    with open(path, 'rb') as f:
        return hashlib.sha256(f.read()).hexdigest()


def need(cache, rel):
    path = os.path.join(cache, rel)
    if not os.path.exists(path):
        url = IAU_URL if rel.startswith('iau/') else STEL_RAW + rel
        sys.exit(f'missing {path}\n  fetch: curl -sfL -o "{path}" {url}')
    got = sha256(path)
    if got != SHA[rel]:
        sys.exit(f'{rel}: SHA-256 {got} is not the pinned {SHA[rel]}; check the new version\'s licence and update SHA')
    return path


def read_stars():
    stars = {}
    with open(STARS, encoding='utf-8') as f:
        rows = csv.reader(l for l in f if not l.startswith('#'))
        head = next(rows)
        ix = {k: i for i, k in enumerate(head)}
        for r in rows:
            hip = int(r[ix['hip']])
            v = float(r[ix['vmag']]) if r[ix['vmag']] else 99.0
            stars[hip] = (v, r[ix['name']], r[ix['bayer']], r[ix['con']])
    return stars


def licence_of(desc):
    m = re.search(r'\n#+\s*Licen[sc]e\s*\n(.*?)(\n#|\Z)', desc, re.S | re.I)
    return m.group(1).strip() if m else ''


def references(desc):
    m = re.search(r'\n#+\s*References?\s*\n(.*?)(\n#|\Z)', desc, re.S | re.I)
    refs = {}
    if not m:
        return refs
    for line in m.group(1).splitlines():
        mm = re.match(r'\s*-\s*\[#(\d+)\]:\s*(.*)', line)
        if mm:
            text = re.sub(r'\[([^\]]*)\]\(([^)]*)\)', r'\1 (\2)', mm.group(2)).replace('*', '').strip()
            refs[int(mm.group(1))] = html.unescape(text)
    return refs


def clean(s):
    return html.unescape(re.sub(r'<[^>]+>', '', s or '')).replace('\n', ' ').strip()


def is_latin(s):
    return all(ord(c) < 0x0370 or 0x1E00 <= ord(c) <= 0x1EFF or c in '‘’ʻʼ' for c in s)


def name_fields(e):
    """(name in Latin letters, native script or '', meaning or '') from a Stellarium name entry."""
    native = clean(e.get('native'))
    pron = clean(e.get('transliteration') or e.get('pronounce'))
    eng = clean(e.get('english'))
    if not native and not pron:
        return eng, '', ''          # only an "english" field: it holds the name itself (e.g. Boorong)
    if native and is_latin(native):
        name, nat = native, ''
    else:
        name, nat = (pron or native), native
    meaning = eng if eng and eng not in (name, nat, native) else ''
    return name, nat, meaning


def merge_translations(entries):
    """Some cultures (Anutan) give a name and its translation as two entries: native, then english only."""
    out = []
    for e in entries:
        if out and set(e) <= {'english', 'references'} and 'english' not in out[-1] and out[-1].get('native'):
            out[-1] = dict(out[-1], english=e['english'])
        else:
            out.append(e)
    return out


def stel_source(cid, title, authors, refs, used):
    base = f'Stellarium sky culture "{cid}" ({authors}), github.com/Stellarium/stellarium skycultures/{cid} at {STEL_COMMIT[:10]}'
    cited = [refs[r] for r in used if r in refs]
    if cited:
        return base + '; per-name reference: ' + ' | '.join(cited)
    return base + '; no reference is tied to single names (see the culture\'s reference list)'


def build_stellarium_sa(cache, stars):
    rows, notes = [], []
    for cid, title, authors, period, vlim in STEL_SA:
        desc = open(need(cache, cid + '/description.md'), encoding='utf-8').read()
        idx = json.load(open(need(cache, cid + '/index.json'), encoding='utf-8'))
        lic = licence_of(desc)
        assert lic == STELLARIUM_LICENCE_SA, (cid, lic)
        refs = references(desc)
        cls = ', '.join(idx.get('classification', []))
        asterism_of = {cid: {}}
        for c in idx.get('constellations', []):
            for h in flat_hips(c.get('lines', [])):
                asterism_of[cid].setdefault(h, c.get('common_name', {}))
        n = 0
        for key, entries in idx.get('common_names', {}).items():
            if not key.startswith('HIP '):
                continue
            hip = int(key[4:])
            if hip not in stars or stars[hip][0] > vlim:
                continue
            entries = merge_translations(entries)
            determinative = any(clean(e.get('pronounce')) == 'Jùxīng' for e in entries)
            names = [e for e in entries if clean(e.get('pronounce')) != 'Jùxīng']
            if determinative and not names and cid in asterism_of:
                # Song dynasty: a star named only "determinative star" (距星): give the asterism it measures.
                names = [dict(asterism_of[cid][hip], _det=True)] if hip in asterism_of[cid] else []
            for e in names:
                name, nat, meaning = name_fields(e)
                if not name or CATALOGUE_LABEL.match(name):
                    continue
                note = clean(e.get('translators_comments'))
                if note == 'Pinyin transliteration':
                    note = ''
                refers = ''
                if e.get('_det'):
                    refers = 'the asterism of which this star is the determinative star (距星, jùxīng)'
                elif determinative:
                    note = (note + '; ' if note else '') + 'also the determinative star (距星, jùxīng) of its asterism'
                rows.append(dict(culture_id=cid, culture=title, region=idx.get('region', ''), period=period,
                                 evidence=cls, name=name, native=nat, meaning=meaning, hips=str(hip), refers_to=refers,
                                 certainty=f'as given by Stellarium "{cid}"', note=note,
                                 source=stel_source(cid, title, authors, refs, e.get('references', [])),
                                 licence=STELLARIUM_LICENCE_SA))
                n += 1
        notes.append((cid, title, lic, cls, n))
    return rows, notes


def flat_hips(lines):
    out = []
    def walk(x):
        if isinstance(x, list):
            for y in x:
                walk(y)
        elif isinstance(x, int) and x not in out:
            out.append(x)
    walk(lines)
    return out


def build_stellarium_by(cache, stars):
    rows, notes = [], []
    for cid, title, authors, period, certainty in STEL_BY_ASTERISMS:
        desc = open(need(cache, cid + '/description.md'), encoding='utf-8').read()
        idx = json.load(open(need(cache, cid + '/index.json'), encoding='utf-8'))
        lic = licence_of(desc)
        assert lic == STELLARIUM_LICENCE_BY, (cid, lic)
        cls = ', '.join(idx.get('classification', []))
        n = 0
        for c in idx.get('constellations', []):
            hips = [h for h in flat_hips(c.get('lines', [])) if h in stars]
            if not hips or len(hips) > MAX_ASTERISM:
                continue
            name, nat, meaning = name_fields(c.get('common_name', {}))
            note = NAKSHATRA_NOTES.get(name, '') if cid == 'indian_nakshatras' else ''
            if cid == 'indian_nakshatras':
                # The constellation's english field repeats the name; the meaning is in the description.
                meaning = nakshatra_meaning(desc, name) or meaning
            rows.append(dict(culture_id=cid, culture=title, region=idx.get('region', ''), period=period,
                             evidence=cls, name=name, native=nat, meaning=meaning, hips=' '.join(map(str, hips)),
                             refers_to=f'asterism of {len(hips)} stars as the source draws it',
                             certainty=certainty, note=note,
                             source=f'Stellarium sky culture "{cid}" ({authors}), github.com/Stellarium/stellarium skycultures/{cid} at {STEL_COMMIT[:10]}',
                             licence=STELLARIUM_LICENCE_BY))
            n += 1
        notes.append((cid, title, lic, cls, n))
    return rows, notes


def nakshatra_meaning(desc, name):
    m = re.search(r'#####\s*' + re.escape(name) + r'\s*\n\s*\n(.*?)\n', desc)
    if not m:
        return ''
    q = re.search(r'["“]([^"”]{1,40})["”]', m.group(1))
    return q.group(1) if q else ''


SCRIPT_RUN = re.compile(r'[\u0370-\u03FF\u1F00-\u1FFF\u0590-\u05FF\u0600-\u06FF\u0900-\u097F\u2C80-\u2CFF'
                        r'\u3040-\u30FF\u4E00-\u9FFF\U00012000-\U000124FF]'
                        r'[\u0370-\u03FF\u1F00-\u1FFF\u0590-\u05FF\u0600-\u06FF\u064B-\u065F\u0900-\u097F\u2C80-\u2CFF'
                        r'\u3040-\u30FF\u4E00-\u9FFF\U00012000-\U000124FF\u0300-\u036F ]*')
# The WGSN's origin texts are long (and lean on Kunitzsch & Smart 2006, which they cite): only their first sentence
# is kept, and a native-script form only for languages not written in Latin letters (Capella's Greek "αίξ" is the
# Greek equivalent, not the name's own form).
NON_LATIN_LANGUAGES = {'Arabic', 'Greek', 'Chinese', 'Sumerian', 'Sanskrit', 'Coptic', 'Hebrew', 'Akkadian', 'Egyptian'}
SENTENCE_END = re.compile(r'(?<=[a-z0-9)"”’\'])[.!?]["”’]?(?=\s+[A-Z"“(])')


def first_sentences(text, limit=220):
    """The text's first sentence (and the next ones while under 60 characters), cut at a word with "…" past limit."""
    out = text
    for m in SENTENCE_END.finditer(text):
        if m.end() >= 60:
            out = text[:m.end()]
            break
    if len(out) > limit:
        out = out[:limit].rsplit(' ', 1)[0] + '…'
    return out.strip()


def build_iau(cache, stars):
    page = open(need(cache, 'iau/page.html'), encoding='utf-8').read()
    assert 'Creative Commons' in page and 'CC BY' in page, 'IAU page: licence statement not found'
    rows = []
    for r in re.findall(r'<tr[^>]*>(.*?)</tr>', page, re.S):
        cells = [clean(c) for c in re.findall(r'<t[dh][^>]*>(.*?)</t[dh]>', r, re.S)]
        if len(cells) < 11 or not cells[3].isdigit():
            continue
        name, hip, origin, lang, ref, adopted = cells[0], int(cells[3]), cells[7], cells[8], cells[9], cells[10]
        if hip not in stars or stars[hip][0] > IAU_V_LIMIT or not lang:
            continue
        first = first_sentences(origin)
        nat = next((m for m in SCRIPT_RUN.finditer(first) if len(m.group(0).strip()) >= 2), None) \
            if lang in NON_LATIN_LANGUAGES else None  # a lone Greek letter is a Bayer letter
        rows.append(dict(culture_id='iau_wgsn', culture=f'{lang} (IAU name)', region='', period=f'IAU name adopted {adopted.replace("/", "-")}',
                         evidence='official IAU name; origin researched by the IAU WGSN',
                         name=name, native=(nat.group(0).strip() if nat else ''), meaning='',
                         hips=str(hip), refers_to='', certainty='as given by the IAU WGSN',
                         note='origin (WGSN, shortened): ' + first,
                         source=f'IAU Working Group on Star Names (WGSN), Modern IAU star names, {IAU_URL} (retrieved {IAU_DATE}), "Origin" and "Language" columns; reference: {ref}',
                         licence='CC BY'))
    return rows


def build_mulapin(stars):
    d = json.load(open(MULAPIN, encoding='utf-8'))
    rows = []
    for e in d['entries']:
        hips = e.get('points') or flat_hips(e.get('lines', []))
        hips = [h for h in hips if h in stars]
        if not hips or len(hips) > MAX_ASTERISM:
            continue
        note = ('other view: ' + e['alt']) if e.get('alt') else ''
        rows.append(dict(culture_id='mulapin', culture='Babylonian (MUL.APIN)', region='Mesopotamia',
                         period='compendium compiled by about 1000 BCE; copies of the 7th century BCE on',
                         evidence='historical (cuneiform text)', name=e['name'], native='', meaning=e['gloss'],
                         hips=' '.join(map(str, hips)), refers_to=e['ident'] + (f' (line {e["line"]} of Mul-Apin 1)'),
                         certainty=e['cert'], note=note,
                         source=f'AstroTool data/mulapin.json (scripts/skycultures/build_mulapin.py): name and gloss after Oracc GKAB Mul-Apin 1 (Q002715); identification: {e["src"]}',
                         licence='CC BY-SA 3.0'))
    return rows


def build_decans(stars):
    d = json.load(open(DECANS, encoding='utf-8'))
    gloss = {x['name']: x.get('gloss', '') for x in d['decans']}
    rows = []
    for e in d['entries']:
        hips = e.get('points') or flat_hips(e.get('lines', []))
        hips = [h for h in hips if h in stars]
        if not hips or len(hips) > MAX_ASTERISM or e.get('region'):
            continue
        for name in e['decans']:
            rows.append(dict(culture_id='decans', culture='Egyptian (decans)', region='Egypt',
                             period='diagonal star tables from about 2100 BCE (Middle Kingdom coffins)',
                             evidence='historical (star clocks)', name=name, native='', meaning=gloss.get(name, ''),
                             hips=' '.join(map(str, hips)), refers_to=e['ident'] + f' (as {e["who"]})',
                             certainty=e['cert'], note='',
                             source=f'AstroTool data/decans.json (scripts/skycultures/build_decans.py): name after the Ancient Egyptian Astronomy database; identification: {e["src"]}',
                             licence='CC BY 4.0'))
    return rows


FIELDS = ['culture_id', 'culture', 'region', 'period', 'evidence', 'name', 'native', 'meaning', 'hips', 'refers_to',
          'certainty', 'note', 'source', 'licence']


def write(path, header, rows):
    buf = io.StringIO()
    buf.write(header)
    w = csv.DictWriter(buf, FIELDS, lineterminator='\n')
    w.writeheader()
    for r in rows:
        for k, v in r.items():
            assert '\n' not in v and '\r' not in v, (k, v)
        # NFC, so that e.g. Greek oxia and tonos compare equal (U+1F77 is U+03AF in NFC).
        w.writerow({k: unicodedata.normalize('NFC', v) for k, v in r.items()})
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        f.write(buf.getvalue())


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    cache = sys.argv[1]
    stars = read_stars()
    sa_rows, sa_notes = build_stellarium_sa(cache, stars)
    by_rows, by_notes = build_stellarium_by(cache, stars)
    iau_rows = build_iau(cache, stars)
    mul_rows = build_mulapin(stars)
    dec_rows = build_decans(stars)
    os.makedirs(OUT_DIR, exist_ok=True)
    write(os.path.join(OUT_DIR, 'star-names-cc-by.csv'),
          '# Names in other cultures, CC BY part. Written by scripts/skycultures/build_star_names.py: do not edit by hand.\n'
          '# Licences per row (column "licence"); attribution per row (column "source"). See README.md in this folder.\n',
          iau_rows + by_rows + dec_rows)
    write(os.path.join(OUT_DIR, 'star-names-cc-by-sa.csv'),
          '# Names in other cultures, share-alike part: CC BY-SA 4.0 (Stellarium sky cultures); the MUL.APIN rows are\n'
          '# CC BY-SA 3.0 as data/mulapin.json. Written by scripts/skycultures/build_star_names.py: do not edit by hand.\n'
          '# Attribution per row (column "source"). See LICENSE-CC-BY-SA.md and README.md in this folder.\n',
          sa_rows + mul_rows)
    sys.stdout.reconfigure(encoding='utf-8')
    print('CC BY:', len(iau_rows), 'IAU,', len(by_rows), 'asterisms,', len(dec_rows), 'decans')
    print('CC BY-SA:', len(sa_rows), 'Stellarium,', len(mul_rows), 'MUL.APIN')
    for cid, title, lic, cls, n in sa_notes + by_notes:
        print(f'  {cid}: {lic}, {cls}, {n} rows')


if __name__ == '__main__':
    main()
