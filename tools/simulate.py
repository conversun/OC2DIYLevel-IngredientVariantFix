"""Offline simulation of the plugin against the DIY levels installed in a game folder.

For every utensil whose allowed list was set by the level author, it:
  1. builds the "crate version" of each listed food, i.e. the same food made from the
     ingredients this level's crates actually hand out;
  2. checks whether the original list accepts it (before the plugin);
   3. compares v0.4 list expansion against v0.5 on-demand ingredient checks;
  4. checks that no unrelated crate ingredient became accepted (no over-widening).

The legacy generator is retained as a regression baseline, not used by the plugin.
It reads level files read-only and does not run the game, so it cannot catch
in-game matching or visual issues. Keep it in sync with the C# code.

  python tools/simulate.py --names tests/name_cases.txt
  python tools/simulate.py --game "D:/Steam/steamapps/common/Overcooked! 2" --out report.json [--only tutu]
"""
import argparse, itertools, json, pathlib, re, sys, traceback

DLC = re.compile(r'^(dlc\d+)_', re.I)


def family(name):
    m = DLC.match(name or '')
    return m.group(1).lower() if m else ''


def key(name):
    k = DLC.sub('', (name or '').strip(), count=1).lower().replace('_', '').replace(' ', '')
    if k.endswith('so') and len(k) > 4: k = k[:-2]
    if k.endswith('ies') and len(k) > 4: k = k[:-3] + 'y'
    elif k.endswith('s') and not k.endswith('ss') and len(k) > 3: k = k[:-1]
    return k


def check_names(path):
    total = failed = 0
    for raw in pathlib.Path(path).read_text(encoding='utf-8').splitlines():
        line = raw.strip()
        if not line or line.startswith('#'): continue
        name, want_key, want_family = line.split('|')
        total += 1
        if key(name) != want_key or family(name) != want_family:
            failed += 1
            print(f'FAIL {name}: key={key(name)} (want {want_key}) family={family(name)} (want {want_family})')
    for line in pathlib.Path(path).with_name('aliases.txt').read_text(encoding='utf-8').splitlines():
        if not line or line.startswith('#'): continue
        a, b, expected = line.split('|')
        total += 1
        if any(equivalent(x, y) != (expected == '1') for x, y in ((a,b),(b,a))):
            failed += 1
            print('FAIL alias:', line)
    print(f'Python naming tests: {total - failed}/{total} passed')
    return failed == 0 and total > 0


# ---------- order-node model ----------

class Node:
    __slots__ = ('kind', 'cls', 'uid', 'name', 'progress', 'step', 'children')

    def __init__(self, kind, cls, uid, name, progress=0, step=0, children=None):
        self.kind, self.cls, self.uid, self.name = kind, cls, uid, name
        self.progress, self.step, self.children = progress, step, children

    def with_children(self, children, suffix=''):
        return Node(self.kind, self.cls, self.uid, self.name + suffix, self.progress, self.step, tuple(children))


def sig(n, depth=0):
    """Port of VariantFixer.Signature."""
    if n is None or depth > 6: return '-'
    if n.kind == 'I': return f'I{n.uid}'
    if n.kind == 'C': s = f'C{n.step}:{n.progress}'
    elif n.kind == 'M': s = f'M{n.progress}'
    else: s = f'{n.cls}{n.uid}'
    if n.children is None: return s
    return s + '(' + ','.join(sorted(sig(c, depth + 1) for c in n.children)) + ')'


def leaves(n, depth=0):
    if n is None or depth > 6: return []
    if n.kind == 'I': return [n]
    return [l for c in (n.children or ()) for l in leaves(c, depth + 1)]


# ---------- v0.5: only the DLC prefix may differ ----------

def equivalent(a, b):
    left = re.sub(r'^dlc[0-9]+_', '', (a or '').lower(), count=1)
    right = re.sub(r'^dlc[0-9]+_', '', (b or '').lower(), count=1)
    return bool(left) and left == right and family(a) != family(b)


def accepts(a, b):
    # crate_versions substitutes leaves without reordering the original tree.
    if a is None or b is None: return a is b
    if a.kind != b.kind: return False
    if a.kind == 'I': return a.uid == b.uid or equivalent(a.name, b.name)
    if (a.cls, a.step, a.progress) != (b.cls, b.step, b.progress): return False
    if a.kind == 'X' and a.uid != b.uid: return False
    ac, bc = a.children or (), b.children or ()
    return len(ac) == len(bc) and all(accepts(x, y) for x, y in zip(ac, bc))


# ---------- v0.4 baseline ----------

def aliases_of(n, table):
    return [a for a in table.get(key(n.name), []) if a.uid != n.uid]


def collect_families(n, out, table, depth=0):
    if n is None or depth > 6: return
    if n.kind == 'I':
        out.update(family(a.name) for a in aliases_of(n, table))
    elif n.children:
        for c in n.children: collect_families(c, out, table, depth + 1)


def rebuild(n, fam, table, depth=0):
    if n is None or depth > 6: return n, False
    if n.kind == 'I':
        if family(n.name) == fam: return n, False
        for a in aliases_of(n, table):
            if family(a.name) == fam: return a, True
        return n, False
    if n.children is None: return n, False
    kids, changed = [], False
    for c in n.children:
        k, ch = rebuild(c, fam, table, depth + 1)
        kids.append(k); changed |= ch
    if not changed: return n, False
    return n.with_children(kids, '~' + (fam or 'base')), True


MAX_COMBOS = 64  # VariantFixer.MaxCombos


def options(n, table, depth=0):
    """Port of VariantFixer.Options: the node first, then any mix of ingredient versions."""
    if n is None or depth > 6: return [n]
    if n.kind == 'I': return [n] + aliases_of(n, table)
    if not n.children: return [n]
    child_opts = [options(c, table, depth + 1) for c in n.children]
    out = []
    for combo in itertools.islice(itertools.product(*child_opts), MAX_COMBOS):
        out.append(n if all(a is b for a, b in zip(combo, n.children)) else n.with_children(combo, '~v'))
    return out


def variants(n, table):
    if n.kind == 'I': return aliases_of(n, table)
    if n.children is None: return []
    out = options(n, table)[1:]
    fams = set(); collect_families(n, fams, table)
    for f in sorted(fams):
        v, ch = rebuild(n, f, table)
        if ch: out.append(v)
    return out


def widen(entries, table):
    seen = {sig(e) for e in entries}
    result = list(entries)
    for e in entries:
        for v in variants(e, table):
            s = sig(v)
            if s not in seen:
                seen.add(s); result.append(v)
    return result


def substitute(n, mapping, depth=0):
    if n is None or depth > 6: return n
    if n.kind == 'I': return mapping.get(n.uid, n)
    if n.children is None: return n
    return n.with_children([substitute(c, mapping, depth + 1) for c in n.children])


def crate_versions(entry, crate_uids, crate_by_key, limit=16):
    """The same food made only from what this level's crates give out."""
    missing = {l.uid: l for l in leaves(entry) if l.uid not in crate_uids}
    if not missing: return []
    choices = []
    for uid, leaf in missing.items():
        cands = crate_by_key.get(key(leaf.name), [])
        if not cands: return []  # this food cannot be made here at all
        choices.append([(uid, c) for c in cands])
    return [substitute(entry, dict(combo)) for combo in itertools.islice(itertools.product(*choices), limit)]


# ---------- reading the game's assets ----------

def main_game(args):
    sys.path.insert(0, str(pathlib.Path(__file__).parent))
    import scanlib as L

    L.init(pathlib.Path(args.game))
    tree_cache, obj_cache = {}, {}

    def class_name(o):
        try: return o.read().m_Script.read().m_ClassName
        except Exception: return ''

    def tree(o, depth=0):
        if o is None or depth > 8: return None
        ck = (o.assets_file.name, o.path_id)
        if ck in tree_cache: return tree_cache[ck]
        d = o.read_typetree(); cls = class_name(o)
        kind = 'I' if cls.endswith('IngredientOrderNode') else 'C' if cls == 'CookedCompositeOrderNode' \
            else 'M' if cls == 'MixedCompositeOrderNode' else 'X'
        children = None
        if 'm_composition' in d:
            children = tuple(tree(L.resolve(o.assets_file, r, {}), depth + 1) for r in d['m_composition'] or [])
        step = 0
        ref = d.get('m_cookingStep')
        if isinstance(ref, dict) and ref.get('m_PathID'):
            so = L.resolve(o.assets_file, ref, {})
            if so is not None: step = so.read_typetree().get('m_uID', 0)
        n = Node(kind, cls, d.get('m_uID'), d.get('m_Name') or '', d.get('m_progress') or 0, step, children)
        tree_cache[ck] = n
        return n

    def find_refs(d, pred, acc):
        if isinstance(d, dict):
            for k, v in d.items():
                if isinstance(v, dict) and 'm_PathID' in v:
                    if v['m_PathID'] and pred(k): acc.append(v)
                else: find_refs(v, pred, acc)
        elif isinstance(d, list):
            for v in d: find_refs(v, pred, acc)
        return acc

    def prefab_node(go, hop):
        nxt = []
        for c in go.read().m_Component:
            co = c.component.deref()
            if co.type.name != 'MonoBehaviour': continue
            d = co.read_typetree()
            for v in find_refs(d, lambda k: 'ordernode' in k.lower(), []):
                n = L.resolve(co.assets_file, v, {})
                if n is not None: return n
            nxt += [(co.assets_file, v) for v in find_refs(d, lambda k: k == 'm_nextPrefab', [])]
        if hop < 3:
            for f, v in nxt:
                n = L.resolve(f, v, {})
                if n is not None and n.type.name == 'GameObject':
                    r = prefab_node(n, hop + 1)
                    if r is not None: return r
        return None

    def node_of(so):
        ck = (so.get('bundle'), (so.get('asset') or '').lower())
        if ck in obj_cache: return obj_cache[ck]
        res = None
        try:
            if ck[0] and ck[1]:
                ref = L.container_of(ck[0]).get(ck[1])
                if ref is not None:
                    o = ref.deref()
                    if o.type.name == 'MonoBehaviour': res = tree(o)
                    elif o.type.name == 'GameObject':
                        n = prefab_node(o, 0)
                        res = tree(n) if n is not None else None
        except Exception:
            res = None
        obj_cache[ck] = res
        return res

    # Port of OC2DIYLevel RecipeHelper.GetOrderDefinitionNodeCustomRecipe.
    # RecipeType: 1 Composite, 2 Cooked, 3 Mixed, 4 Ingredient (copy of base node), 5 Item (copy).
    # Burger/pizza/platter/sandwich "optional" recipes are built elsewhere and are not modelled.
    custom_cache = {}
    CUSTOM_KIND = {1: ('X', 'CompositeOrderNode'), 2: ('C', 'CookedCompositeOrderNode'), 3: ('M', 'MixedCompositeOrderNode')}

    def step_uid(so):
        if so is None: return 0
        d = so.read_typetree()
        if 'm_uID' in d: return d['m_uID']
        ref = L.container_of(d.get('bundleName')).get((d.get('assetPath') or '').lower()) if d.get('bundleName') else None
        return ref.deref().read_typetree().get('m_uID', 0) if ref is not None else 0

    def sub_node(o, local, depth):
        if o is None: return None
        d = o.read_typetree()
        if 'recipeName' in d: return custom_node(o, local, depth)
        return node_of({'bundle': d.get('bundleName'), 'asset': d.get('assetPath')})

    def custom_node(o, local, depth=0):
        ck = (o.assets_file.name, o.path_id)
        if ck in custom_cache: return custom_cache[ck]
        custom_cache[ck] = None  # recursion guard
        res = None
        try:
            d = o.read_typetree(); t = d.get('type')
            if 'recipeName' in d and t in (1, 2, 3, 4, 5) and depth < 6 and 'optional' not in class_name(o).lower():
                comps = [sub_node(L.resolve(o.assets_file, r, local), local, depth + 1) for r in d.get('compositionSOs') or []]
                if t in (4, 5):
                    res = comps[0] if comps else None
                elif comps and all(c is not None for c in comps):
                    kind, cls = CUSTOM_KIND[t]
                    step = step_uid(L.resolve(o.assets_file, d['cookingStepSO'], local)) if t == 2 else 0
                    prog = d.get('cookingProgress', 0) if t == 2 else d.get('mixingProgress', 0) if t == 3 else 0
                    res = Node(kind, cls, d.get('uID'), d.get('recipeName') or '', prog, step, tuple(comps))
        except Exception:
            res = None
        custom_cache[ck] = res
        return res

    step_cache = {}

    def utensil_step(so):
        """uID of the cooking step of a utensil prefab (CookingHandler.m_cookingType), or None."""
        if not so or not so.get('bundle'): return None
        ck = (so['bundle'], (so.get('asset') or '').lower())
        if ck in step_cache: return step_cache[ck]
        res = None
        try:
            ref = L.container_of(ck[0]).get(ck[1])
            if ref is not None and ref.deref().type.name == 'GameObject':
                for c in ref.deref().read().m_Component:
                    co = c.component.deref()
                    if co.type.name != 'MonoBehaviour': continue
                    d = co.read_typetree()
                    if isinstance(d.get('m_cookingType'), dict) and d['m_cookingType'].get('m_PathID'):
                        s = L.resolve(co.assets_file, d['m_cookingType'], {})
                        if s is not None: res = s.read_typetree().get('m_uID'); break
        except Exception:
            res = None
        step_cache[ck] = res
        return res

    totals = dict(max_list=0, custom_built=0, scenes=0, utensils=0, already_accepted=0, cases=0, rejected_before=0, accepted_after=0,
                  still_rejected=0, over_widened=0, skipped_custom=0, unresolved=0, errors=0, missing_input=0, unknown_step=0)
    report = []
    totals.update(legacy_added=0, legacy_accepted=0, original_entries=0)
    missing = []
    skipped_kinds = {}
    for setdir in sorted(L.levels.iterdir()):
        if not setdir.is_dir(): continue
        local = L.local_cabs(setdir)
        for scene in sorted(setdir.iterdir()):
            if not scene.is_file() or scene.suffix or scene.name.startswith(('info_', 'custom_recipes')): continue
            if args.only and args.only.lower() not in (setdir.name + '/' + scene.name).lower(): continue
            try:
                utensils, spawners = L.read_scene(scene, local)
                if not any(u['entries'] for u in utensils): continue
                totals['scenes'] += 1
                crates = [n for n in (node_of(s) for s in spawners) if n is not None and n.kind == 'I']
                crate_uids = {c.uid for c in crates}
                crate_by_key = {}
                for c in crates:
                    lst = crate_by_key.setdefault(key(c.name), [])
                    if all(x.uid != c.uid for x in lst): lst.append(c)
                rows = []
                for u in utensils:
                    if not u['entries']: continue
                    totals['utensils'] += 1
                    listed = []
                    for e in u['entries']:
                        if e['custom']:
                            n = custom_node(e['obj'], local) if e.get('obj') is not None else None
                            if n is None:
                                totals['skipped_custom'] += 1
                                kind = class_name(e['obj']) if e.get('obj') is not None else '?'
                                skipped_kinds[kind] = skipped_kinds.get(kind, 0) + 1
                            else: totals['custom_built'] += 1; listed.append(n)
                            continue
                        n = node_of(e)
                        if n is None: totals['unresolved'] += 1
                        else: listed.append(n)
                    # Alias table: approximates the IngredientOrderNodes loaded in game.
                    table = {}
                    for n in crates + [l for e in listed for l in leaves(e)]:
                        lst = table.setdefault(key(n.name), [])
                        if all(x.uid != n.uid for x in lst): lst.append(n)
                    before = {sig(e) for e in listed}
                    totals['original_entries'] += len(listed)
                    widened = widen(listed, table)
                    after = {sig(e) for e in widened}
                    totals['legacy_added'] += len(widened) - len(listed)
                    totals['max_list'] = max(totals['max_list'], len(widened))
                    for e in listed:
                        for cv in crate_versions(e, crate_uids, crate_by_key):
                            s = sig(cv)
                            if s in before:  # the author also listed the crates' version
                                totals['already_accepted'] += 1; continue
                            totals['cases'] += 1; totals['rejected_before'] += 1
                            totals['legacy_accepted'] += int(s in after)
                            ok = any(accepts(candidate, cv) for candidate in listed)
                            totals['accepted_after' if ok else 'still_rejected'] += 1
                            if not ok:
                                rows.append(f"{u['obj']}: crate version of {e.name} still rejected "
                                            f"({', '.join(l.name for l in leaves(cv))})")
                    # Missing input: the list names a cooked product (so plated food can go back in)
                    # but not what you put in raw to make it, e.g. Pancake_Plain without MixedFlourEgg.
                    # The plugin cannot fix this; it only adds versions of foods already listed.
                    steps = {e.step for e in listed if e.kind == 'C'}
                    own = utensil_step(u.get('type'))
                    for e in listed:
                        if e.kind != 'C' or not e.children: continue
                        # Only products this utensil cooks itself; boiled rice listed in a frying pan
                        # comes from a pot, so raw rice is not expected there.
                        if own is None: totals['unknown_step'] += 1; continue
                        if e.step != own: continue
                        for x in e.children:
                            if x is None or sig(x) in before or any(accepts(y, x) for y in listed): continue
                            # Mixer bowls take raw ingredients one by one and mix them in place.
                            if x.kind == 'M' and all(any(accepts(y, l) for y in listed) for l in leaves(x)): continue
                            if not all(key(l.name) in crate_by_key for l in leaves(x)): continue  # not makeable here
                            totals['missing_input'] += 1
                            missing.append(f"{scene.name} / {u['obj']}: lists {e.name} but not its input "
                                           f"{x.name} ({', '.join(l.name for l in leaves(x))})"
                                           + (' [mixed cooking steps in list]' if len(steps) > 1 else ''))
                    listed_keys = {key(l.name) for e in listed for l in leaves(e)}
                    for c in crates:
                        if key(c.name) not in listed_keys and f'I{c.uid}' not in before and any(accepts(y, c) for y in listed):
                            totals['over_widened'] += 1
                            rows.append(f"{u['obj']}: unrelated {c.name} became accepted")
                if rows: report.append({'set': setdir.name, 'scene': scene.name, 'problems': rows})
            except Exception as ex:
                totals['errors'] += 1
                report.append({'set': setdir.name, 'scene': scene.name,
                               'error': ''.join(traceback.format_exception_only(ex))[:300]})
            finally:
                L.drop_scene()
        L.drop_local(local)

    if args.out:
        pathlib.Path(args.out).write_text(json.dumps({'totals': totals, 'report': report, 'missing_input': missing},
                                                     ensure_ascii=False, indent=1), encoding='utf-8')
    for r in report:
        print('##', r['set'], r['scene'])
        for p in r.get('problems', [r.get('error')]): print('  ', p)
    if missing:
        print('-- utensil lists missing a raw input (map issue, plugin cannot fix) --')
        for m in missing: print('  ', m)
    print('totals', json.dumps(totals))
    print('custom recipes not modelled, by type:', json.dumps(skipped_kinds, ensure_ascii=False))
    ok = totals['scenes'] > 0 and totals['still_rejected'] == 0 and totals['over_widened'] == 0 and totals['errors'] == 0
    print('SIMULATION', 'PASSED' if ok else 'FAILED')
    return ok


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--names'); ap.add_argument('--game'); ap.add_argument('--out'); ap.add_argument('--only', default='')
    a = ap.parse_args()
    good = True
    if a.names: good &= check_names(a.names)
    if a.game: good &= main_game(a)
    if not (a.names or a.game): ap.error('pass --names and/or --game')
    sys.exit(0 if good else 1)
