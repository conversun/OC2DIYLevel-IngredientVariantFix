import re, struct, pathlib
import UnityPy, lz4.block
from UnityPy.helpers import CompressionHelper

levels = None; shared = {}; gamecab = {}; loaded = {}; game_envs = {}; sa = None

def _cstring(f):
    d = bytearray()
    while (b := f.read(1)) not in (b'\0', b''): d.extend(b)
    return bytes(d)

def cabs(path):
    try:
        with path.open('rb') as f:
            if f.read(8) != b'UnityFS\0': return []
            v, = struct.unpack('>I', f.read(4)); _cstring(f); _cstring(f)
            size, comp, raw, flags = struct.unpack('>QIII', f.read(20))
            if v >= 7: f.seek((f.tell() + 15) & ~15)
            if flags & 128: f.seek(-comp, 2)
            blob = f.read(comp); m = flags & 63
            if m in (2, 3): blob = lz4.block.decompress(blob, uncompressed_size=raw)
            elif m == 1: blob = CompressionHelper.decompress_lzma(blob)
            elif m: return []
            return [x.decode().lower() for x in re.findall(rb'(?i)cab-[0-9a-f]{32}(?=\x00)', blob)]
    except OSError:
        return []

def init(game):
    global levels, sa
    plugins = game / 'BepInEx' / 'plugins'; core = plugins / 'oc2diylevel'; levels = core / 'levels'
    wl = next(p for p in plugins.iterdir() if p.is_dir() and p.name.endswith('RuntimeWLoader'))
    sa = game / 'Overcooked2_Data' / 'StreamingAssets' / 'Windows'
    for p in list(core.glob('common*')) + list(wl.glob('commonW*')):
        if p.is_file():
            for c in cabs(p): shared[c] = p
    for p in sa.glob('bundle[0-9]*'):
        for c in cabs(p): gamecab[c] = p

def _register(env):
    for o in env.objects: loaded.setdefault(o.assets_file.name.lower(), o.assets_file)

def load_game(bundle):
    if bundle not in game_envs:
        e = UnityPy.load(str(sa / bundle)); _register(e); game_envs[bundle] = e
    return game_envs[bundle]

_containers = {}
def container_of(bundle):
    if bundle not in _containers:
        _containers[bundle] = {k.lower(): v for k, v in load_game(bundle).container.items()}
    return _containers[bundle]

def file_for(cab, local):
    cab = cab.lower()
    if cab not in loaded:
        p = local.get(cab) or shared.get(cab) or gamecab.get(cab)
        if p is None: return None
        if p in gamecab.values() and p.parent == sa: load_game(p.name)
        else: _register(UnityPy.load(str(p)))
    return loaded.get(cab)

def resolve(f, ref, local):
    fid, pid = ref['m_FileID'], ref['m_PathID']
    if pid == 0: return None
    dest = f if fid == 0 else file_for(f.externals[fid - 1].path.split('/')[-1], local)
    return None if dest is None else dest.objects.get(pid)

def describe_node(o, depth=0):
    d = o.read_typetree(); leaves = []
    for r in d.get('m_composition', []) or []:
        n = resolve(o.assets_file, r, {})
        if n is None: continue
        sub = describe_node(n, depth + 1) if depth < 4 else None
        if sub and sub[2]: leaves.extend(sub[2])
        elif sub: leaves.append((sub[0], sub[1]))
    return (d.get('m_uID'), d.get('m_Name'), leaves)

def so_info(obj):
    if obj is None: return None
    try: d = obj.read_typetree()
    except Exception: return {'name': '?', 'asset': None, 'bundle': None, 'custom': False, 'obj': obj}
    return {'name': d.get('m_Name') or d.get('recipeName') or '?', 'asset': d.get('assetPath'),
            'bundle': d.get('bundleName'), 'custom': 'recipeName' in d, 'obj': obj}

def local_cabs(setdir):
    local = {}
    for p in setdir.iterdir():
        if p.is_file() and p.suffix == '':
            for c in cabs(p): local[c] = p
    return local

def read_scene(scene, local):
    e = UnityPy.load(str(scene))
    files = {o.assets_file.name.lower(): o.assets_file for o in e.objects}
    if not any('buildplayer-' in k for k in files): return [], []
    loaded.update(files)
    utensils, spawners = [], []
    for f in files.values():
        gos = {o.path_id: o for o in f.objects.values() if o.type.name == 'GameObject'}
        for o in f.objects.values():
            if o.type.name != 'MonoBehaviour': continue
            try: d = o.read_typetree()
            except Exception: continue
            if 'spawnerItemPrefabSO' in d:
                s = so_info(resolve(f, d['spawnerItemPrefabSO'], local))
                if s: spawners.append(s)
            if 'allowedIngredientSOs' in d:
                go = gos.get(d['m_GameObject']['m_PathID'])
                entries, unresolved = [], 0
                for r in d['allowedIngredientSOs']:
                    s = so_info(resolve(f, r, local))
                    if s is None: unresolved += 1
                    else: entries.append(s)
                utensils.append({'obj': go.read().m_Name if go else '?', 'entries': entries, 'unresolved': unresolved,
                                 'type': so_info(resolve(f, d['pseudoPrefabSO'], local))})
    return utensils, spawners

def drop_scene():
    for k in [k for k in loaded if 'buildplayer-' in k]: loaded.pop(k, None)

def drop_local(local):
    for c in local: loaded.pop(c, None)
