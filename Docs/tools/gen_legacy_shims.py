# -*- coding: utf-8 -*-
"""Generate fields-only C# shims for the original UnityScript (.js) components.

Each shim is a C# class with the same name and serialised fields as the .js script, in the
Kubrik.Legacy namespace. Its .cs.meta takes over the .js file's GUID, and the .js.meta gets a new
GUID, so every scene and prefab that used the .js component loads its data into the shim
without any scene editing (doc 07, Stage 4).

usage: python Docs/tools/gen_legacy_shims.py <project root> [--apply]

Without --apply it only parses and reports. With --apply it writes
Assets/Original/Legacy/<same subfolders as the .js>/<Name>.cs (+ .meta), rewrites the .js.meta
files with fresh GUIDs, and writes Assets/Original/Legacy/Kubrik.Legacy.asmdef. Running it again
regenerates the .cs files and keeps the GUIDs (it reads them back from the existing shim metas).
"""
import os, re, io, sys, uuid, hashlib

ROOT = sys.argv[1]
APPLY = '--apply' in sys.argv
JS_ROOT = os.path.join(ROOT, 'Assets', 'Original')
OUT_ROOT = os.path.join(JS_ROOT, 'Legacy')
# Pristine copies of the scripts (doc 08). The repo's copies were edited and some fields were
# commented out although the scenes still hold their data, so fields from both are kept.
PRISTINE = os.path.join(ROOT, 'Original', 'KobotoU4', 'KobotoU4', 'Assets')

# UnityScript type -> C# type. Types Unity no longer has become UnityEngine.Object: the reference
# is kept in the data but resolves to nothing.
REMOVED = {'GUIText', 'GUITexture', 'ParticleEmitter', 'ParticleAnimator', 'ParticleRenderer',
           'EllipsoidParticleEmitter', 'MeshParticleEmitter', 'WorldParticleCollider', 'GUILayer',
           'iPhoneKeyboard', 'NetworkView', 'MovieTexture', 'ProceduralMaterial'}
BASIC = {'float': 'float', 'int': 'int', 'boolean': 'bool', 'bool': 'bool', 'String': 'string',
         'string': 'string', 'double': 'double', 'long': 'long', 'byte': 'byte', 'char': 'char',
         'short': 'short', 'uint': 'uint', 'Single': 'float', 'Int32': 'int', 'Boolean': 'bool',
         'PhysicMaterial': 'UnityEngine.PhysicsMaterial'}
UNITY = set('''Vector2 Vector3 Vector4 Quaternion Color Color32 Rect Bounds Matrix4x4 LayerMask
AnimationCurve Gradient GameObject Transform Component Behaviour MonoBehaviour Material Texture
Texture2D RenderTexture Cubemap Shader Mesh AudioClip AudioSource GUISkin GUIStyle GUIContent Font
Light Camera Rigidbody Collider BoxCollider SphereCollider CapsuleCollider MeshCollider
WheelCollider CharacterController MeshFilter MeshRenderer Renderer SkinnedMeshRenderer
LineRenderer TrailRenderer Animation AnimationClip AnimationState Joint HingeJoint FixedJoint
SpringJoint ConfigurableJoint CharacterJoint ConstantForce Projector Skybox LensFlare Flare
TextMesh TextAsset ScriptableObject Sprite KeyCode ForceMode RigidbodyConstraints WrapMode
Space PrimitiveType LightType Object TextAnchor TextAlignment FontStyle Rigidbody2D
AudioListener JointDrive JointLimits JointSpring SoftJointLimit'''.split())
SKIP_TYPES = {'Array', 'Hashtable', 'ArrayList', 'Function', 'System.Object', 'Boo.Lang.Hash',
              'RaycastHit', 'Touch', 'Particle', 'ContactPoint', 'Collision'}
KEYWORDS = set('''abstract as base bool break byte case catch char checked class const continue
decimal default delegate do double else enum event explicit extern false finally fixed float for
foreach goto if implicit in int interface internal is lock long namespace new null object operator
out override params private protected public readonly ref return sbyte sealed short sizeof
stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe
ushort using virtual void volatile while'''.split())


def strip(src):
    """Remove comments and string contents (keeping quotes), preserving braces outside them."""
    out, i, n = [], 0, len(src)
    while i < n:
        c = src[i]
        if src.startswith('//', i):
            j = src.find('\n', i); i = n if j < 0 else j
        elif src.startswith('/*', i):
            j = src.find('*/', i + 2); i = n if j < 0 else j + 2; out.append(' ')
        elif c in '"\'':
            j = i + 1
            while j < n and src[j] != c:
                j += 2 if src[j] == '\\' else 1
            out.append(c + 'S' + c); i = j + 1
        else:
            out.append(c); i += 1
    return ''.join(out)


def split_statements(body):
    """Yield (depth, statement) for statements at brace depth 0 of body, plus block headers."""
    depth, cur, res = 0, [], []
    for ch in body:
        if ch == '{':
            if depth == 0:
                res.append(('header', ''.join(cur).strip())); cur = []
            depth += 1
            cur.append(ch) if depth > 1 else None
        elif ch == '}':
            depth -= 1
            if depth == 0:
                res.append(('block', ''.join(cur))); cur = []
            else:
                cur.append(ch)
        elif ch == ';' and depth == 0:
            res.append(('stmt', ''.join(cur).strip())); cur = []
        else:
            cur.append(ch)
    if ''.join(cur).strip():
        res.append(('stmt', ''.join(cur).strip()))
    return res


var_re = re.compile(r'^((?:@[\w.]+(?:\([^)]*\))?\s*)*)((?:(?:public|private|protected|static|final|internal)\s+)*)var\s+(\w+)\s*(?::\s*([\w.]+(?:\.<[\w.]+>)?(?:\[\])*))?\s*(?:=\s*(.*))?$', re.S)


def infer(init):
    if init is None:
        return None
    s = init.strip()
    if re.match(r'^-?\d+\.\d*f?$|^-?\d*\.\d+f?$|^-?\d+f$', s) or re.match(r'^-?[\d.]+\s*[/*+-]\s*[\d.]+$', s) and '.' in s:
        return 'float'
    if re.match(r'^-?\d+$', s):
        return 'int'
    if s in ('true', 'false'):
        return 'boolean'
    if s.startswith('"') or s.startswith("'"):
        return 'String'
    m = re.match(r'^(?:new\s+)?(Vector2|Vector3|Vector4|Quaternion|Color|Rect|LayerMask)\b', s)
    if m:
        return m.group(1)
    m = re.match(r'^new\s+([\w.]+)\s*\(', s)
    if m:
        return m.group(1)
    m = re.match(r'^([A-Z]\w*)\s*\(', s)
    if m:
        return m.group(1)
    return None


def parse_file(path):
    src = io.open(path, encoding='utf-8-sig', errors='replace').read()
    s = strip(src)
    s = '\n'.join(l for l in s.split('\n') if not l.strip().startswith(('#pragma', 'import ', '@script')))
    items = split_statements(s)
    fname = os.path.splitext(os.path.basename(path))[0]
    main = {'name': fname, 'base': 'MonoBehaviour', 'fields': [], 'explicit': False}
    classes, enums, skipped = [], [], []
    pending = None
    for kind, text in items:
        if kind == 'header':
            pending = text
            continue
        if kind == 'block':
            h = pending or ''
            pending = None
            m = re.search(r'\bclass\s+(\w+)(?:\s+extends\s+([\w.]+))?', h)
            if m and not h.lstrip().startswith('function'):
                cname, base = m.group(1), m.group(2)
                fields, sk, nested = parse_class_body(split_statements(text))
                skipped += [(cname + '.' + a, b) for a, b in sk]
                classes += nested
                if cname == fname:
                    main.update(fields=fields, explicit=True, base=base or 'MonoBehaviour')
                else:
                    classes.append({'name': cname, 'base': base or 'System.Object', 'fields': fields})
                continue
            m = re.search(r'\benum\s+(\w+)', h)
            if m and 'function' not in h:
                vals = [v.strip() for v in text.split(',') if v.strip()]
                enums.append({'name': m.group(1), 'values': vals})
            continue
        fields, sk = parse_fields([('stmt', text)])
        main['fields'] += fields
        skipped += sk
    return main, classes, enums, skipped


def parse_class_body(items):
    fields, skipped, nested = [], [], []
    pending = None
    for kind, text in items:
        if kind == 'header':
            pending = text
        elif kind == 'block':
            h, pending = pending or '', None
            m = re.search(r'\bclass\s+(\w+)(?:\s+extends\s+([\w.]+))?', h)
            if m and 'function' not in h:
                f2, s2, n2 = parse_class_body(split_statements(text))
                nested.append({'name': m.group(1), 'base': m.group(2) or 'System.Object', 'fields': f2})
                nested += n2
                skipped += s2
        else:
            f, s = parse_fields([(kind, text)])
            fields += f
            skipped += s
    return fields, skipped, nested


def parse_fields(items):
    fields, skipped = [], []
    for kind, text in items:
        if kind != 'stmt':
            continue
        t = ' '.join(text.split())
        if not re.search(r'(^|\s|@[\w.]+(\([^)]*\))?\s*)var\s', t) or t.startswith(('function', 'for', 'if', 'while')):
            continue
        m = var_re.match(t)
        if not m:
            skipped.append((t[:60], 'unparsed'))
            continue
        attrs, mods, name, typ, init = m.groups()
        if 'static' in mods or 'NonSerialized' in attrs:
            continue
        if ('private' in mods or 'protected' in mods) and 'SerializeField' not in attrs:
            continue
        if typ is None:
            typ = infer(init)
            if typ is None:
                skipped.append((name, 'untyped: ' + (init or '')[:40]))
                continue
        fields.append({'name': name, 'type': typ, 'hide': 'HideInInspector' in attrs})
    return fields, skipped


def merge(into, other):
    def add(dst, src):
        names = {f['name'] for f in dst}
        dst += [f for f in src if f['name'] not in names]
    add(into[0]['fields'], other[0]['fields'])
    mine = {c['name']: c for c in into[1]}
    for c in other[1]:
        if c['name'] in mine:
            add(mine[c['name']]['fields'], c['fields'])
        else:
            into[1].append(c)
    enames = {e['name'] for e in into[2]}
    into[2].extend(e for e in other[2] if e['name'] not in enames)


def main():
    js_files = []
    for d, dirs, fs in os.walk(JS_ROOT):
        if os.path.abspath(d).startswith(os.path.abspath(OUT_ROOT)):
            continue
        for f in fs:
            if f.endswith('.js'):
                js_files.append(os.path.join(d, f))
    parsed = {}
    bad = []
    for p in sorted(js_files):
        name = os.path.splitext(os.path.basename(p))[0]
        if not re.match(r'^[A-Za-z_]\w*$', name):
            bad.append((p, 'file name is not a class name'))
            continue
        parsed[p] = parse_file(p)
        pristine = os.path.join(PRISTINE, os.path.relpath(p, JS_ROOT))
        if os.path.exists(pristine):
            merge(parsed[p], parse_file(pristine))

    script_names = {os.path.splitext(os.path.basename(p))[0] for p in parsed}
    class_names = set(script_names)
    enum_names = set()
    owner = {}
    for p, (m, cl, en, sk) in parsed.items():
        for c in cl:
            if c['name'] in class_names:
                bad.append((p, 'duplicate class ' + c['name']))
            class_names.add(c['name']); owner[c['name']] = p
        for e in en:
            enum_names.add(e['name'])
    known = class_names | enum_names
    # C# forbids a member named like its class (CameraManager's PStack has a field PStack). The
    # name of a plain data class is not stored in the data, so such classes get a suffix.
    rename = {}
    for p, (m, cl, en, sk) in parsed.items():
        for c in cl:
            if any(f['name'] == c['name'] for f in c['fields']):
                rename[c['name']] = c['name'] + 'Data'


    def cs_type(t, where, unknown):
        arr = ''
        while t.endswith('[]'):
            arr += '[]'; t = t[:-2]
        gm = re.match(r'^(?:System\.Collections\.Generic\.)?List\.<([\w.]+)>$', t)
        if gm:
            inner = cs_type(gm.group(1), where, unknown)
            return None if inner is None else 'System.Collections.Generic.List<%s>%s' % (inner, arr)
        if t.startswith('UnityEngine.'):
            t = t[len('UnityEngine.'):]
        if t in SKIP_TYPES:
            return None
        if t in BASIC:
            return BASIC[t] + arr
        if t in REMOVED:
            return 'UnityEngine.Object' + arr
        if t in known:
            return 'global::Kubrik.Legacy.' + rename.get(t, t) + arr
        if t in UNITY:
            return 'UnityEngine.' + t + arr
        unknown.append((where, t))
        return 'UnityEngine.Object' + arr if t[:1].isupper() else None

    report = {'files': 0, 'fields': 0, 'skipped': [], 'unknown': [], 'bad': bad}
    outputs = {}
    for p, (m, cl, en, sk) in sorted(parsed.items()):
        rel = os.path.relpath(p, JS_ROOT)
        lines = ['// Generated by Docs/tools/gen_legacy_shims.py from %s. Do not edit.' % rel.replace('\\', '/'),
                 '// Fields only: holds the original component data so the level converter can read it.',
                 'namespace Kubrik.Legacy', '{']
        for e in en:
            lines.append('    public enum %s { %s }' % (e['name'], ', '.join(e['values'])))
        def emit(cname, base, fields, serial):
            unknown = report['unknown']
            if serial:
                lines.append('    [System.Serializable]')
            if base in ('MonoBehaviour', 'ScriptableObject'):
                b = 'UnityEngine.' + base
            elif base == 'System.Object':
                b = None
            elif base in known:
                b = 'global::Kubrik.Legacy.' + base
            else:
                b = 'UnityEngine.' + base if base in UNITY else None
            lines.append('    public class %s%s' % (rename.get(cname, cname), ' : ' + b if b else ''))
            lines.append('    {')
            seen = set()
            for f in fields:
                if f['name'] in seen:
                    continue
                seen.add(f['name'])
                t = cs_type(f['type'], '%s.%s' % (cname, f['name']), unknown)
                if t is None:
                    report['skipped'].append(('%s.%s' % (cname, f['name']), 'type ' + f['type']))
                    continue
                n = '@' + f['name'] if f['name'] in KEYWORDS else f['name']
                attr = '[UnityEngine.HideInInspector] ' if f['hide'] else ''
                lines.append('        %spublic %s %s;' % (attr, t, n))
                report['fields'] += 1
            lines.append('    }')
        emit(m['name'], m['base'], m['fields'], False)
        for c in cl:
            emit(c['name'], c['base'], c['fields'], c['base'] == 'System.Object')
        lines.append('}')
        report['skipped'] += [('%s: %s' % (m['name'], a), b) for a, b in sk]
        outputs[p] = '\n'.join(lines) + '\n'
        report['files'] += 1

    print('shims: %d files, %d fields' % (report['files'], report['fields']))
    for p, why in report['bad']:
        print('NOT SHIMMED: %s (%s)' % (os.path.relpath(p, ROOT), why))
    for w, t in report['unknown']:
        print('unknown type %s in %s (kept as UnityEngine.Object)' % (t, w))
    for w, why in report['skipped']:
        print('skipped field %s (%s)' % (w, why))
    if not APPLY:
        return

    guid_re = re.compile(r'^guid:\s*([0-9a-f]{32})', re.M)
    for p, text in outputs.items():
        rel = os.path.relpath(p, JS_ROOT)
        cs = os.path.join(OUT_ROOT, os.path.splitext(rel)[0] + '.cs')
        if not os.path.isdir(os.path.dirname(cs)):
            os.makedirs(os.path.dirname(cs))
        io.open(cs, 'w', encoding='utf-8', newline='\n').write(text)
        cs_meta = cs + '.meta'
        js_meta = p + '.meta'
        if os.path.exists(cs_meta):
            continue  # already took over the GUID on an earlier run
        js_meta_text = io.open(js_meta, encoding='utf-8').read()
        old = guid_re.search(js_meta_text).group(1)
        new = uuid.uuid4().hex
        io.open(cs_meta, 'w', encoding='utf-8', newline='\n').write(
            'fileFormatVersion: 2\nguid: %s\nMonoImporter:\n  externalObjects: {}\n  serializedVersion: 2\n'
            '  defaultReferences: []\n  executionOrder: 0\n  icon: {instanceID: 0}\n  userData: \n'
            '  assetBundleName: \n  assetBundleVariant: \n' % old)
        io.open(js_meta, 'w', encoding='utf-8', newline='\n').write(
            'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n'
            '  assetBundleName: \n  assetBundleVariant: \n' % new)
    asmdef = os.path.join(OUT_ROOT, 'Kubrik.Legacy.asmdef')
    io.open(asmdef, 'w', encoding='utf-8', newline='\n').write(
        '{\n    "name": "Kubrik.Legacy",\n    "rootNamespace": "Kubrik.Legacy",\n    "references": [],\n'
        '    "includePlatforms": [],\n    "excludePlatforms": [],\n    "allowUnsafeCode": false,\n'
        '    "overrideReferences": false,\n    "precompiledReferences": [],\n    "autoReferenced": true,\n'
        '    "defineConstraints": [],\n    "versionDefines": [],\n    "noEngineReferences": false\n}\n')
    print('written to', OUT_ROOT)


main()
