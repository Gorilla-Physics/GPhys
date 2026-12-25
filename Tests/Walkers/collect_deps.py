# Prints every asset (relative to the Unity project) reachable by GUID from the given starting assets.
# Usage: python -I collect_deps.py <UnityProject> <Assets-relative path>...
import os, re, sys
from concurrent.futures import ThreadPoolExecutor
root = sys.argv[1]
starts = sys.argv[2:]
assets = os.path.join(root, 'Assets')


def guid_of(p):
    try:
        with open(p, 'r', encoding='utf-8', errors='ignore') as fh:
            for line in fh:
                if line.startswith('guid:'):
                    return line.split()[1], p[:-5]
    except Exception:
        pass


# opening the metas is nearly all waiting, so a few threads cut minutes off it
metas = [os.path.join(d, f) for d, _, files in os.walk(assets) for f in files if f.endswith('.meta')]
with ThreadPoolExecutor(8) as pool:
    guidmap = dict(hit for hit in pool.map(guid_of, metas, chunksize=64) if hit)
TEXT = ('.prefab', '.mat', '.controller', '.asset', '.overrideController', '.shadergraph', '.shadersubgraph', '.anim', '.unity', '.mask', '.playable', '.physicMaterial', '.lighting')
seen = set()
stack = [os.path.join(assets, s) for s in starts]
gre = re.compile(r'guid:\s*([0-9a-f]{32})')
gre2 = re.compile(r'\\"guid\\":\s*\\"([0-9a-f]{32})\\"|"guid":\s*"([0-9a-f]{32})"')
while stack:
    p = stack.pop()
    p = os.path.normpath(p)
    if p in seen or not os.path.exists(p):
        continue
    seen.add(p)
    if p.lower().endswith(TEXT):
        try:
            txt = open(p, 'r', encoding='utf-8', errors='ignore').read()
        except Exception:
            continue
        gs = set(gre.findall(txt))
        for a, b in gre2.findall(txt):
            gs.add(a or b)
        gs.update(re.findall(r'"m_FunctionSource":\s*"([0-9a-f]{32})"', txt))
        for g in gs:
            if g in guidmap:
                stack.append(guidmap[g])
    meta = p + '.meta'
    if os.path.exists(meta) and not p.lower().endswith(TEXT):
        txt = open(meta, 'r', encoding='utf-8', errors='ignore').read()
        for g in set(gre.findall(txt)):
            if g in guidmap and guidmap[g] != p:
                stack.append(guidmap[g])
for p in sorted(seen):
    rel = os.path.relpath(p, root)
    print(rel.replace(os.sep, "/"))
