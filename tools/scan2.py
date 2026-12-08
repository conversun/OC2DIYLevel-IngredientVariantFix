import sys, re, json, pathlib, collections, traceback
sys.path.insert(0, str(pathlib.Path(__file__).parent))
import UnityPy
import scanlib as L

game = pathlib.Path(sys.argv[1]); out = pathlib.Path(sys.argv[2])
L.init(game)

def find_refs(d, pred, acc):
    if isinstance(d, dict):
        for k, v in d.items():
            if isinstance(v, dict) and 'm_PathID' in v:
                if v['m_PathID'] and pred(k): acc.append(v)
            else: find_refs(v, pred, acc)
    elif isinstance(d, list):
        for v in d: find_refs(v, pred, acc)
    return acc

def prefab_node(go_obj, hop):
    nxt = []
    for c in go_obj.read().m_Component:
        co = c.component.deref()
        if co.type.name != 'MonoBehaviour': continue
        d = co.read_typetree()
        for v in find_refs(d, lambda k: 'ordernode' in k.lower(), []):
            n = L.resolve(co.assets_file, v, {})
            if n is not None: return L.describe_node(n)
        nxt += [(co.assets_file, v) for v in find_refs(d, lambda k: k == 'm_nextPrefab', [])]
    if hop < 3:
        for f, v in nxt:
            n = L.resolve(f, v, {})
            if n is not None and n.type.name == 'GameObject':
                r = prefab_node(n, hop + 1)
                if r: return r
    return None

node_cache = {}
def node_of(so):
    """Resolve a PseudoPrefabSO dict to the game's order node: (uid, name, [component names])."""
    key = (so.get('bundle'), (so.get('asset') or '').lower())
    if key in node_cache: return node_cache[key]
    res = None
    try:
        if key[0] and key[1]:
            e = L.load_game(key[0])
            ref = L.container_of(key[0]).get(key[1])
            if ref is not None:
                o = ref.deref()
                if o.type.name == 'MonoBehaviour':
                    res = L.describe_node(o)
                elif o.type.name == 'GameObject':
                    res = prefab_node(o, 0)
    except Exception as ex:
        res = ('ERR', str(ex)[:80], [])
    node_cache[key] = res
    return res

def base(n):
    n = (n or '').lower(); n = re.sub(r'^dlc\d+_', '', n); n = re.sub(r'(_?so)$', '', n)
    return n.replace('_', '').rstrip('s')

report = []
for setdir in sorted(L.levels.iterdir()):
    if not setdir.is_dir(): continue
    local = L.local_cabs(setdir)
    for scene in sorted(setdir.iterdir()):
        if not scene.is_file() or scene.suffix or scene.name.startswith(('info_', 'custom_recipes')): continue
        try:
            utensils, spawners = L.read_scene(scene, local)
            if not utensils: continue
            # obtainable leaf ingredients in this level (uid -> name)
            have = {}
            for s in spawners:
                n = node_of(s)
                if n and n[0] != 'ERR': have[n[0]] = n[1]
            have_by_base = collections.defaultdict(set)
            for uid, name in have.items(): have_by_base[base(name)].add(uid)
            issues = []
            for u in utensils:
                if u['unresolved']:
                    issues.append(f"{u['obj']}：{u['unresolved']} 个条目找不到资源")
                if not u['entries']: continue
                listed = {}
                for s in u['entries']:
                    if s['custom']: continue
                    n = node_of(s)
                    if n and n[0] != 'ERR': listed[n[0]] = (s['name'], n)
                for uid, (soname, (_, nname, comps)) in listed.items():
                    leaves = comps or [(uid, nname)]
                    wrong = []
                    for cu, cn in leaves:
                        if cu in have: continue
                        alts = have_by_base.get(base(cn), set()) - {cu}
                        if alts: wrong.append((cn, cu, [(have[a], a) for a in alts]))
                    if wrong and len(wrong) == len([l for l in leaves if l[0] not in have]):
                        txt = '; '.join(f"{cn}({cu}) 本关实际是 {', '.join(f'{an}({au})' for an, au in alts)}" for cn, cu, alts in wrong)
                        issues.append(f"{u['obj']}：允许 {soname}，但成分与本关食材 ID 不符：{txt}")
            if issues:
                report.append({'set': setdir.name, 'scene': scene.name, 'issues': issues,
                               'spawners': sorted({s['name'] for s in spawners})})
        except Exception as ex:
            report.append({'set': setdir.name, 'scene': scene.name, 'error': ''.join(traceback.format_exception_only(ex))[:300]})
        finally:
            L.drop_scene()
    L.drop_local(local)

out.write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding='utf-8')
for r in report:
    print('##', r['set'], r['scene'])
    for i in r.get('issues', [r.get('error')]): print('  ', i)
