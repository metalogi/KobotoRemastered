# -*- coding: utf-8 -*-
"""Check the Kubrik.Legacy shims against the data stored in scenes and prefabs.

For every MonoBehaviour whose script is a shim, compares the top-level field names in the YAML
with the shim's fields (including the base class). A YAML field the shim lacks is data Unity will
drop when it loads the component; those are listed. Also reports nested serializable classes'
fields the same way, one level deep.

usage: python Docs/tools/check_legacy_shims.py <project root> [scene or prefab paths...]
With no paths it checks the 60 level scenes and every prefab under Assets/Original.
"""
import os, re, io, sys
from collections import defaultdict

ROOT = sys.argv[1]
LEGACY = os.path.join(ROOT, 'Assets', 'Original', 'Legacy')
guid_re = re.compile(r'^guid:\s*([0-9a-f]{32})', re.M)

classes = {}      # name -> (base, [fields], {field: type})
shim_guid = {}    # guid -> class name
for d, _, fs in os.walk(LEGACY):
    for f in fs:
        if not f.endswith('.cs'):
            continue
        p = os.path.join(d, f)
        t = io.open(p, encoding='utf-8').read()
        g = guid_re.search(io.open(p + '.meta', encoding='utf-8').read()).group(1)
        shim_guid[g] = f[:-3]
        for m in re.finditer(r'public class (\w+)(?: : ([\w.:]+))?\s*\{(.*?)\n    \}', t, re.S):
            fields = re.findall(r'public ([\w.<>:\[\]]+) @?(\w+);', m.group(3))
            base = (m.group(2) or '').split('.')[-1]
            classes[m.group(1)] = (base, [n for _, n in fields], {n: ty for ty, n in fields})


def all_fields(cname):
    out = []
    while cname in classes:
        base, fields, _ = classes[cname]
        out += fields
        cname = base
    return out


UNITY_KEYS = {'m_ObjectHideFlags', 'm_CorrespondingSourceObject', 'm_PrefabInstance', 'm_PrefabAsset',
              'm_GameObject', 'm_Enabled', 'm_EditorHideFlags', 'm_Script', 'm_Name', 'm_EditorClassIdentifier',
              'm_PrefabParentObject', 'm_PrefabInternal', 'serializedVersion'}

files = sys.argv[2:]
if not files:
    src = io.open(os.path.join(ROOT, 'Docs/tools/level_missing_assets.py'), encoding='utf-8').read()
    files = ['Assets/Original/Scenes/%s.unity' % l for l in re.search(r"LEVELS = '''(.*?)'''", src, re.S).group(1).split()]
    for d, _, fs in os.walk(os.path.join(ROOT, 'Assets', 'Original')):
        files += [os.path.relpath(os.path.join(d, f), ROOT) for f in fs if f.endswith('.prefab')]

dropped = defaultdict(lambda: defaultdict(int))
checked = defaultdict(int)
for path in files:
    t = io.open(os.path.join(ROOT, path), encoding='utf-8', errors='replace').read().replace('\r\n', '\n')
    for doc in re.split(r'^--- !u!', t, flags=re.M)[1:]:
        if not doc.startswith('114 '):
            continue
        m = re.search(r'm_Script: \{fileID: 11500000, guid: ([0-9a-f]{32})', doc)
        if not m or m.group(1) not in shim_guid:
            continue
        cname = shim_guid[m.group(1)]
        checked[cname] += 1
        have = set(all_fields(cname))
        keys = re.findall(r'^  (\w+):', doc, re.M)
        for k in keys:
            if k not in UNITY_KEYS and k not in have:
                dropped[cname][k] += 1

print('components checked: %d, scripts: %d' % (sum(checked.values()), len(checked)))
if not dropped:
    print('no field in the data is missing from its shim')
for c in sorted(dropped):
    print('%s (%d components): %s' % (c, checked[c], ', '.join('%s x%d' % kv for kv in sorted(dropped[c].items()))))
