"""v_portalgun.mdl (or w_portalgun.mdl) -> .smd, one reference mesh and one file per sequence. dev time only, the mod never reads valve files.
python decompile.py <folder the vpk was extracted into> <output folder> [v_portalgun]"""
import struct, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).resolve().parent.parent / 'Alyx'))
from srcmdl import Mdl

src, out = Path(sys.argv[1]) / 'models/weapons', Path(sys.argv[2])
name = sys.argv[3] if len(sys.argv) > 3 else 'v_portalgun'
out.mkdir(parents=True, exist_ok=True)
m = Mdl(name + '.mdl', (src / (name + '.mdl')).read_bytes())
vvd, vtx = (src / (name + '.vvd')).read_bytes(), (src / (name + '.dx90.vtx')).read_bytes()
i = m.i
vi = lambda o: struct.unpack_from('<i', vvd, o)[0]
ti = lambda o: struct.unpack_from('<i', vtx, o)[0]
assert i(8) == vi(8) == ti(16), 'these files are from different compiles'

raw = np.frombuffer(vvd, dtype='<f4', count=vi(16) * 12, offset=vi(56)).reshape(-1, 12)
fix = [struct.unpack_from('<3i', vvd, vi(52) + 12 * k) for k in range(vi(48))]
verts = np.concatenate([raw[a:a + n] for _, a, n in fix]) if fix else raw


def euler(q):
    x, y, z, w = q
    m00, m10, m20 = 1 - 2 * (y * y + z * z), 2 * (x * y + w * z), 2 * (x * z - w * y)
    m21, m22 = 2 * (y * z + w * x), 1 - 2 * (x * x + y * y)
    return np.arctan2(m21, m22), np.arcsin(np.clip(-m20, -1, 1)), np.arctan2(m10, m00)


def smd(path, frames, tris=()):
    with open(path, 'w') as f:
        f.write('version 1\nnodes\n')
        for k, b in enumerate(m.bones): f.write(f'{k} "{b["name"]}" {b["parent"]}\n')
        f.write('end\nskeleton\n')
        for n, pose in enumerate(frames):
            f.write(f'time {n}\n')
            for k, (p, q) in enumerate(pose):
                f.write(f'{k} ' + ' '.join(f'{v:.6f}' for v in (*p, *euler(q))) + '\n')
        f.write('end\n')
        if tris:
            f.write('triangles\n' + ''.join(tris) + 'end\n')


bp = i(236); model = bp + i(bp + 12); vm = ti(32) + ti(ti(32) + 4); lod = vm + ti(vm + 4)
names = [m.s(i(208) + k * 64 + i(i(208) + k * 64)) for k in range(i(204))]
tris = []
for j in range(i(model + 72)):
    p = model + i(model + 76) + 116 * j
    mat, nv, base = i(p), i(p + 8), i(p + 12)
    rows = verts[i(model + 84) // 48 + base:][:nv]
    mesh = lod + ti(lod + 4) + 9 * j
    ids = []
    for k in range(ti(mesh)):
        g = mesh + ti(mesh + 4) + 25 * k
        n, vo, ni, io, ns, so = struct.unpack_from('<6i', vtx, g)
        back = [struct.unpack_from('<H', vtx, g + vo + 9 * x + 4)[0] for x in range(n)]
        for h in range(ns):
            size, start, _, _, _, flag = struct.unpack_from('<4ihB', vtx, g + so + 27 * h)
            assert flag == 1 and size % 3 == 0
            ids += [back[x] for x in struct.unpack_from(f'<{size}H', vtx, g + io + start * 2)]
    ids = np.array(ids).reshape(-1, 3)
    # smd wants them wound so the front faces the way the normals do
    xyz = rows[ids, 4:7]
    side = (np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * rows[ids, 7:10].mean(1)).sum(1)
    if np.median(side) < 0: ids = ids[:, ::-1]
    for t in ids:
        tris.append(names[mat] + '\n')
        for v in t:
            r = rows[v]; b = r[3:4].view('u1'); n = int(b[3])
            links = ' '.join(f'{b[x]} {r[x]:.6f}' for x in range(n))
            tris.append(f'{b[0]} ' + ' '.join(f'{x:.6f}' for x in (*r[4:10], r[10], 1 - r[11])) + f' {n} {links}\n')
    print(names[mat], nv, 'verts', len(ids), 'tris')

smd(out / 'portalgun_reference.smd', [[(b['pos'], b['quat']) for b in m.bones]], tris)
for s in m.seqs:
    a = s['anims'][0][0]
    smd(out / f'{s["name"]}.smd', [m.frame(a, f)[0] for f in range(m.anims[a]['numframes'])])
    print(s['name'], m.anims[a]['numframes'], 'frames', m.anims[a]['fps'], 'fps', 'loops' if s['flags'] & 1 else '')
