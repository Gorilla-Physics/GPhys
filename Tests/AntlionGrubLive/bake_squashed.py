"""models/antlion_grub_squashed.mdl -> JSON for AntlionGrubRagdollBake.cs. Dev-time only.
Skeleton, skin weights, .phy solids (as bone-space boxes), masses and joint limits all come out of Valve's files.
Usage: python bake_squashed.py <out.json>"""
import json, re, struct, sys
from srctools.vpk import VPK

HL2 = r'C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2\ep2\ep2_pak_dir.vpk'
NAME = 'models/antlion_grub_squashed'
HU = .019
pak = VPK(HL2)
mdl, vvd, vtx, phy = (pak[NAME + e].read() for e in ('.mdl', '.vvd', '.dx90.vtx', '.phy'))


def I(d, o, n=1):
    v = struct.unpack_from(f'<{n}i', d, o)
    return v[0] if n == 1 else v


def F(d, o, n): return struct.unpack_from(f'<{n}f', d, o)
def name_at(d, o): return d[o:d.index(b'\0', o)].decode('latin1')
def direction(v): return [-v[1], v[2], v[0]]                # Source (x fwd, y left, z up) -> Unity
def point(v): return [c * HU for c in direction(v)]
def rotation(q): return [q[1], -q[2], -q[0], q[3]]


count, first = I(mdl, 156, 2)
bones = []
for i in range(count):
    o = first + 216 * i
    bones.append(dict(name=name_at(mdl, o + I(mdl, o)), parent=I(mdl, o + 4), pos=point(F(mdl, o + 32, 3)), rot=rotation(F(mdl, o + 44, 4))))
index = {b['name'].lower(): i for i, b in enumerate(bones)}

# geometry, lod 0
fixups, fix_at, vert_at = I(vvd, 48, 3)
raw = []
for i in range(I(vvd, 16)):
    o = vert_at + 48 * i
    raw.append((F(vvd, o, 3), struct.unpack_from('<3b', vvd, o + 12), vvd[o + 15], F(vvd, o + 16, 3), F(vvd, o + 28, 3), F(vvd, o + 40, 2)))
if fixups:
    raw = [v for f in range(fixups) for _, src, n in [I(vvd, fix_at + 12 * f, 3)] for v in raw[src:src + n]]
verts, seen, tris = [], {}, []
body_parts, body_at = I(mdl, 232, 2)
_, vtx_body_at = I(vtx, 28, 2)
for bp in range(body_parts):
    bpo, vbp = body_at + 16 * bp, vtx_body_at + 8 * bp
    for mi in range(I(mdl, bpo + 4)):
        mo = bpo + I(mdl, bpo + 12) + 148 * mi
        vmod = vbp + I(vtx, vbp + 4) + 8 * mi
        vlod = vmod + I(vtx, vmod + 4)
        for me in range(I(mdl, mo + 72)):
            mesh_first = I(mdl, mo + 84) // 48 + I(mdl, mo + I(mdl, mo + 76) + 116 * me + 12)
            vme = vlod + I(vtx, vlod + 4) + 9 * me
            groups, group_at = I(vtx, vme, 2)
            for g in range(groups):
                so = vme + group_at + 25 * g
                nv, vo, ni, io = I(vtx, so, 4)
                local = []
                for k in range(nv):
                    source = mesh_first + struct.unpack_from('<H', vtx, so + vo + 9 * k + 4)[0]
                    if source not in seen:
                        seen[source] = len(verts)
                        verts.append(raw[source])
                    local.append(seen[source])
                idx = [local[struct.unpack_from('<H', vtx, so + io + 2 * k)[0]] for k in range(ni)]
                for k in range(0, len(idx), 3):
                    tris += [idx[k], idx[k + 2], idx[k + 1]]  # same winding as the live grub, whose material is two-sided too

# .phy: hull points per solid, then the keyvalues
at, solids_n = I(phy, 0), I(phy, 8)
hulls = []
for _ in range(solids_n):
    size, body = I(phy, at), at + 4
    at = body + size
    surface = body + 28
    stop, ledge, points_at, pts = surface + I(phy, surface + 32), surface + 48, 1 << 30, set()
    while ledge + 16 <= stop and ledge < points_at:
        offset, n = I(phy, ledge), struct.unpack_from('<h', phy, ledge + 12)[0]
        if offset <= 0 or n <= 0:
            break
        points_at = min(points_at, ledge + offset)
        if not I(phy, ledge + 8) & 3:
            for t in range(n):
                for e in range(3):
                    p = I(phy, ledge + 16 + 16 * t + 4 + 4 * e) & 0xffff
                    x, y, z = F(phy, ledge + offset + 16 * p, 3)
                    pts.add((x / .0254, z / .0254, -y / .0254))
        ledge += 16 + 16 * n
    hulls.append(pts)
blocks = [(k, dict(re.findall(r'"([^"]+)"\s+"([^"]*)"', b))) for k, b in re.findall(r'(\w+)\s*\{(.*?)\}', phy[at:].decode('latin1'), re.S)]
solids = []
for kind, kv in blocks:
    if kind != 'solid':
        continue
    pts = [point(p) for p in hulls[int(kv['index'])]]
    lo, hi = [min(p[k] for p in pts) for k in range(3)], [max(p[k] for p in pts) for k in range(3)]
    solids.append(dict(bone=index[kv['name'].lower()], mass=float(kv['mass']), parent=-1, limits=[],
                       center=[(a + b) / 2 for a, b in zip(lo, hi)], size=[b - a for a, b in zip(lo, hi)]))
for kind, kv in blocks:
    if kind == 'ragdollconstraint':
        s = solids[int(kv['child'])]
        s['parent'] = int(kv['parent'])
        s['limits'] = [float(kv[k]) for k in ('xmin', 'xmax', 'ymin', 'ymax', 'zmin', 'zmax')]

weights, owners = [], []
for w, b, n, *_ in verts:
    total = sum(w[:n])
    weights += [w[k] / total if k < n else 0 for k in range(3)]
    owners += [b[k] if k < n else 0 for k in range(3)]
flat = lambda rows: [c for r in rows for c in r]
json.dump(dict(bones=bones, solids=solids, pos=flat(point(v[3]) for v in verts), nrm=flat(direction(v[4]) for v in verts),
               uv=flat((v[5][0], 1 - v[5][1]) for v in verts), tris=tris, weights=weights, owners=owners), open(sys.argv[1], 'w'))
print(f'{len(verts)} verts, {len(tris) // 3} tris, {len(bones)} bones, {len(solids)} solids')
for s in solids:
    print(bones[s['bone']]['name'], 'on', s['parent'], 'size', [round(c, 3) for c in s['size']], s['limits'])
