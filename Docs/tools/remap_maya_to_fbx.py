# -*- coding: utf-8 -*-
# Python 3. Point the repo's references to Maya models (.mb files that were never committed) at the
# FBX conversions already in the repo (*_fbx.fbx), so meshes and animation clips resolve again.
#
#   python Docs/tools/remap_maya_to_fbx.py <repo root> <Unity 4 Assets dir> [--apply]
#
# Without --apply it only reports. With --apply it rewrites text-serialised .unity, .prefab and
# .asset files under <repo root>/Assets in place, and sets FBX importers to Legacy animation where
# their clips are played by legacy Animation components.
#
# What is remapped: references whose fileID is a Mesh (class 43) or an AnimationClip (class 74),
# wherever they appear (m_Mesh, m_Animation, m_Animations lists, prefab property overrides).
# Sub-asset IDs are matched by name between the Maya file's .meta (Unity 4 table) and the FBX's
# .meta. The Maya main take "Take 001 //// <model>" maps to the FBX's "Take 001".
#
# What is left alone: links to the model as a prefab source (GameObject, Transform and other
# component IDs in m_PrefabParent / m_CorrespondingSourceObject / modification targets). Those were
# connections to the imported model and stay broken, as they are today, so Unity does not try to
# reconnect scene objects to the FBX as prefab instances.
import io, os, re, sys
from collections import Counter, defaultdict

ROOT, U4 = sys.argv[1], sys.argv[2]
APPLY = '--apply' in sys.argv
ASSETS = os.path.join(ROOT, 'Assets')

MODELS = '''puzzle001B_floor world1_tree02 plant1 world1_tree01 world1_tree03 Cloud2D rollingshell
floorPlain switchup tiltboard Scales switchdown balloonholder puzzle001_floor spikes physics_wedge
World1Waterplane genericLandPiece sadcloud w1_bgTree2 poyo snowTree stomper rampbird
token world1_house world3_house world2_house butterfly treeguy falltree owlFace sky1'''.split()

entry_re = re.compile(r'^    (-?\d+): (.*?)\s*$', re.M)


def table(meta_text):
    parts = meta_text.split('fileIDToRecycleName:', 1)
    if len(parts) < 2:
        return {}
    body = re.split(r'\n  \w', parts[1], maxsplit=1)[0]
    return dict((int(a), b) for a, b in entry_re.findall(body))


def find(root, suffix):
    out = defaultdict(list)
    for d, _, fs in os.walk(root):
        for f in fs:
            if f.lower().endswith(suffix):
                out[f[:-len(suffix)].lower()].append(os.path.join(d, f))
    return out


def read(p):
    return io.open(p, 'r', encoding='utf-8', newline='').read()


mb_metas = find(U4, '.mb.meta')
fbx_metas = find(ASSETS, '.fbx.meta')

models = {}   # mb guid -> dict(name, fbx_guid, fbx_meta, idmap, unmapped)
for name in MODELS:
    k = name.lower()
    mbs = mb_metas.get(k, [])
    fbxs = fbx_metas.get(k + '_fbx', []) or fbx_metas.get(k, [])
    if len(mbs) != 1 or len(fbxs) != 1:
        print('SKIP %-18s mb=%d fbx=%d' % (name, len(mbs), len(fbxs)))
        continue
    mb_meta, fbx_meta = read(mbs[0]), read(fbxs[0])
    mb_guid = re.search(r'guid: (\w+)', mb_meta).group(1)
    fbx_guid = re.search(r'guid: (\w+)', fbx_meta).group(1)
    mt, ft = table(mb_meta), table(fbx_meta)
    by_name = {}
    for i, n in ft.items():
        by_name.setdefault((i // 100000, n), i)
    idmap, unmapped = {}, {}
    for i, n in mt.items():
        cls = i // 100000
        if cls not in (43, 74):
            continue
        target = by_name.get((cls, n))
        if target is None and cls == 74:
            m = re.match(r'Take 001 //// (.*)$', n)
            if m and m.group(1).lower() == k:
                target = by_name.get((74, 'Take 001'))
        if target is None:
            unmapped[i] = n
        else:
            idmap[i] = target
    models[mb_guid] = dict(name=name, fbx_guid=fbx_guid, fbx_meta=fbxs[0], idmap=idmap, unmapped=unmapped)

guids = dict((g.encode(), g) for g in models)
ref_re = re.compile(rb'\{fileID: (-?\d+), guid: ([0-9a-f]{32}), type: (\d)\}')
legacy_anim_re = re.compile(rb'--- !u!111 ')  # Animation component

changed_files = 0
remapped = Counter()
left = Counter()
unmapped_hits = Counter()
legacy_needed = set()

for d, _, fs in os.walk(ASSETS):
    for f in fs:
        if not f.endswith(('.unity', '.prefab', '.asset')):
            continue
        p = os.path.join(d, f)
        data = open(p, 'rb').read()
        if not data.startswith(b'%YAML') or not any(g in data for g in guids):
            continue

        def sub(m):
            fid, g = int(m.group(1)), m.group(2).decode()
            info = models.get(g)
            if info is None:
                return m.group(0)
            cls = fid // 100000
            if cls not in (43, 74):
                left[info['name']] += 1
                return m.group(0)
            new = info['idmap'].get(fid)
            if new is None:
                unmapped_hits[(info['name'], fid, info['unmapped'].get(fid, '?'))] += 1
                return m.group(0)
            remapped[info['name']] += 1
            if cls == 74:
                legacy_needed.add(g)
            return b'{fileID: %d, guid: %s, type: %s}' % (new, info['fbx_guid'].encode(), m.group(3))

        new = ref_re.sub(sub, data)
        if new != data:
            changed_files += 1
            if APPLY:
                open(p, 'wb').write(new)

print('Remapped references by model:')
for name in MODELS:
    if remapped[name] or left[name]:
        print('  %-18s remapped %5d   prefab links left %5d' % (name, remapped[name], left[name]))
print('Files changed: %d%s' % (changed_files, '' if APPLY else ' (dry run; add --apply)'))
if unmapped_hits:
    print('References with no FBX equivalent (left pointing at the Maya file):')
    for (name, fid, n), c in sorted(unmapped_hits.items()):
        print('  %-18s %d "%s" x%d' % (name, fid, n, c))

# Clips played by legacy Animation components need the FBX imported as Legacy.
for g in sorted(legacy_needed, key=lambda g: models[g]['name']):
    info = models[g]
    meta = read(info['fbx_meta'])
    m = re.search(r'^  animationType: (\d+)', meta, re.M)
    if m and m.group(1) == '1':
        continue
    print('Set Legacy animation: %s (was %s)' % (info['name'], m.group(1) if m else 'unset'))
    if APPLY:
        if m:
            meta = meta[:m.start(1)] + '1' + meta[m.end(1):]
        else:
            nl = '\r\n' if '\r\n' in meta else '\n'
            meta = meta.rstrip('\r\n') + nl + '  animationType: 1' + nl
        io.open(info['fbx_meta'], 'w', encoding='utf-8', newline='').write(meta)
