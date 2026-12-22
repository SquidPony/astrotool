"""Resolve add/add merge conflicts in append-only logs (DECISIONS.md, TESTS-DEFERRED.md) by keeping BOTH sides.

Usage: python scripts/dev/union-merge.py DECISIONS.md TESTS-DEFERRED.md   (then git add them)
Only for append-only markdown logs; never for code. Keeps the file's line endings."""
import sys
for p in sys.argv[1:]:
    b=open(p,'rb').read().decode('utf-8')
    nl='\r\n' if '\r\n' in b else '\n'
    out=[]; state=0
    for l in b.split(nl):
        if l.startswith('<<<<<<< '): state=1; continue
        if l=='=======' and state==1:
            if out and out[-1].strip(): out.append('')
            state=2; continue
        if l.startswith('>>>>>>> ') and state==2: state=0; continue
        out.append(l)
    open(p,'wb').write(nl.join(out).encode('utf-8'))
    print(p, 'resolved')
