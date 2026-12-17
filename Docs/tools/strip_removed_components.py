# -*- coding: utf-8 -*-
# Python 3. Remove components whose classes no longer exist in current Unity from text-serialised
# scenes and prefabs, so they load without "Component ... could not be loaded" errors:
#   92 GUILayer (removed in 2019.3), and the legacy particle system removed in 2018.3:
#   12 ParticleAnimator, 15 EllipsoidParticleEmitter, 26 ParticleRenderer, 76 WorldParticleCollider,
#   87 MeshParticleEmitter.
# Unity already drops these on load; this makes the files match. The legacy particle effects have
# rendered nothing since Unity 2018.3, so nothing visible is lost.
#
#   python Docs/tools/strip_removed_components.py <path> [<path> ...] [--apply]
#
# Each path is a .unity/.prefab file or a folder searched recursively. Without --apply it only reports.
import os, re, sys
from collections import Counter

REMOVED = {b'92', b'12', b'15', b'26', b'76', b'87'}
APPLY = '--apply' in sys.argv
paths = [a for a in sys.argv[1:] if a != '--apply']

header_re = re.compile(rb'^--- !u!(\d+) &(-?\d+)', re.M)


def files(paths):
    for p in paths:
        if os.path.isdir(p):
            for d, _, fs in os.walk(p):
                for f in fs:
                    if f.endswith(('.unity', '.prefab')):
                        yield os.path.join(d, f)
        else:
            yield p


total = Counter()
changed = 0
for p in files(paths):
    data = open(p, 'rb').read()
    if not data.startswith(b'%YAML'):
        continue
    starts = [m.start() for m in header_re.finditer(data)]
    if not starts:
        continue
    docs = [data[:starts[0]]] + [data[a:b] for a, b in zip(starts, starts[1:] + [len(data)])]
    removed_ids = set()
    keep = [docs[0]]
    for doc in docs[1:]:
        m = header_re.match(doc)
        if m.group(1) in REMOVED:
            removed_ids.add(m.group(2))
            total[m.group(1).decode()] += 1
        else:
            keep.append(doc)
    if not removed_ids:
        continue
    ids = b'|'.join(re.escape(i) for i in removed_ids)
    # GameObject component lists: "  - component: {fileID: N}" (2018.3+) or "  - 92: {fileID: N}" (older)
    comp_re = re.compile(rb'^  - (?:component|\d+): \{fileID: (?:' + ids + rb')\}\r?\n', re.M)
    new = b''.join(comp_re.sub(b'', d) if header_re.match(d) and header_re.match(d).group(1) == b'1' else d for d in keep)
    changed += 1
    if APPLY:
        open(p, 'wb').write(new)

print('Components removed by class: %s' % dict(total))
print('Files changed: %d%s' % (changed, '' if APPLY else ' (dry run; add --apply)'))
