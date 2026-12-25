"""Bake Alyx's EMP tool prop (models/alyx_emptool_prop.mdl) into a GSMD v1 asset."""
import io, re, struct, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).parent))
from srcmdl import Mdl, get
import srcmdl
from srctools.vtf import VTF

OUT = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs/AlyxVance')
TEX = OUT / 'Textures'
BASIS = np.array([[0., -1, 0], [0, 0, 1], [1, 0, 0]])

m = Mdl('models/alyx_emptool_prop.mdl')
i = m.i
vvd = get('models/alyx_emptool_prop.vvd')
vtx = get('models/alyx_emptool_prop.dx90.vtx')
assert m.i(4) == 44 and m.i(8) == struct.unpack_from('<i', vvd, 8)[0] == struct.unpack_from('<i', vtx, 16)[0]
assert m.i(232) == 1 and m.i(m.i(236) + 4) == 1 and struct.unpack_from('<i', vtx, 0)[0] == 7
tex = [m.s(i(208) + k * 64 + i(i(208) + k * 64)) for k in range(i(204))]
dirs = [m.s(i(i(216) + k * 4)) for k in range(i(212))]
skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
raw = np.frombuffer(vvd, dtype='<f4', count=struct.unpack_from('<i', vvd, 16)[0] * 12,
                    offset=struct.unpack_from('<i', vvd, 56)[0]).reshape(-1, 12)
parts = []
for k in range(struct.unpack_from('<i', vvd, 48)[0]):
    _, start, count = struct.unpack_from('<3i', vvd, struct.unpack_from('<i', vvd, 52)[0] + 12 * k)
    parts.append(raw[start:start + count])
verts = np.concatenate(parts) if parts else raw
bp = i(236); model = bp + i(bp + 12)
body = struct.unpack_from('<i', vtx, 32)[0]
vm = body + struct.unpack_from('<i', vtx, body + 4)[0]
lod = vm + struct.unpack_from('<i', vtx, vm + 4)[0]
assert m.i(model + 72) == struct.unpack_from('<i', vtx, lod)[0]

key = 'alyx_prop_emptool'
TEX.mkdir(parents=True, exist_ok=True)
out = io.BytesIO()


def w(fmt, *args):
    out.write(struct.pack('<' + fmt, *args))


def s(value):
    raw = value.encode('utf8')
    w('i', len(raw)); out.write(raw)


def transform(mtx):
    return BASIS @ mtx[:, :3] @ BASIS.T, BASIS @ mtx[:, 3] * .019


w('4si', b'GSMD', 1)
s(key)
w('ii', 0, i(156))
for k, b in enumerate(m.bones):
    o = i(160) + 216 * k
    s(m.rs(o))
    w('i', i(o + 4))
    pos = BASIS @ np.array(b['pos']) * .019
    q = b['quat']
    w('7f', *pos, *(-BASIS @ np.array(q[:3])), q[3])
    P = np.array(b['pose_to_bone']).reshape(3, 4)
    rot, trans = transform(P)
    w('12fi', *rot.T.flat, *trans, 0)
w('i', 0)
w('iii', 0, 0, i(model + 72))
tex_done = {}
for j in range(i(model + 72)):
    p = model + i(model + 76) + 116 * j
    mat, _, nv, vbase = struct.unpack_from('<4i', m.d, p)
    t = tex[skin[mat]]
    vmt = get('materials/' + dirs[0].replace('\\', '/') + t + '.vmt').decode('latin1')
    base = re.search(r'"\$basetexture"\s*"([^"]+)"', vmt, re.I)[1].replace('\\', '/').lower()
    image = VTF.read(io.BytesIO(get('materials/' + base + '.vtf'))).get().to_PIL()
    texture = key + '_' + t
    image.save(TEX / (texture + '.png'))
    s(t); s(texture)
    w('ii', 0, nv)
    rows = verts[vbase:vbase + nv]
    for row in rows:
        bones = row[3:4].view('uint8')
        weights = np.rint(255 * row[:3]).astype(int)
        weights[0] += 255 - weights.sum()
        w('3f3h2f6B', *(BASIS @ row[4:7] * .019),
          *np.rint(BASIS @ row[7:10] * 32767).clip(-32767, 32767).astype(int),
          row[10], 1 - row[11], *[int(x) for x in bones[:3]], *[int(x) for x in weights])
    mesh = lod + struct.unpack_from('<i', vtx, lod + 4)[0] + 9 * j
    indices = []
    for k in range(struct.unpack_from('<i', vtx, mesh)[0]):
        group = mesh + struct.unpack_from('<i', vtx, mesh + 4)[0] + 25 * k
        n, vo, ni, ioff, ns, so = struct.unpack_from('<6i', vtx, group)
        mapping = [struct.unpack_from('<H', vtx, group + vo + 9 * x + 4)[0] for x in range(n)]
        for h in range(ns):
            size, start, _, _, _, flag = struct.unpack_from('<4ihB', vtx, group + so + h * 27)
            assert flag == 1 and size % 3 == 0
            indices.extend(mapping[x] for x in struct.unpack_from(f'<{size}H', vtx, group + ioff + start * 2))
    ids = np.array(indices).reshape(-1, 3)
    xyz = rows[ids, 4:7]
    align = np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * rows[ids, 7:10].mean(axis=1)
    if np.median(align.sum(axis=1)) > 0:
        ids = ids[:, ::-1]
    w('i', ids.size); out.write(ids.astype('<i4').tobytes())
    w('i', 0)
    print(texture, nv, ids.size // 3)

(OUT / (key + '.bytes')).write_bytes(out.getvalue())
print('emptool', len(out.getvalue()) // 1024, 'KB')


def bake_anims():
    ab = io.BytesIO()

    def wi(*v): ab.write(struct.pack(f'<{len(v)}i', *v))
    def wf(*v): ab.write(struct.pack(f'<{len(v)}f', *v))
    def ws(t):
        raw = t.encode('utf8'); wi(len(raw)); ab.write(raw)

    ab.write(b'GSAL'); wi(2)
    wi(len(m.bones))
    for b in m.bones:
        ws(b['name']); wi(b['parent'])
        wf(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); wi(b['flags'])
    wi(0)
    wi(0)
    wi(0)
    wi(1)
    for b in m.bones:
        wf(*b['posscale'], *b['rotscale'])
    wi(len(m.anims))
    blob = io.BytesIO()
    for a in m.anims:
        ws(a['name']); wf(a['fps']); wi(a['flags'], a['numframes'], a['sectionframes'], 0)
        nf, sf = a['numframes'], a['sectionframes']
        sections = []
        if sf:
            count = nf // sf + (2 if nf > sf else 1)
            for sec in range(count):
                so = a['offset'] + a['sectionindex'] + 8 * sec
                sections.append((m.i(so), m.i(so + 4), sf + 1))
        else:
            sections.append((a['animblock'], a['animindex'], nf))
        wi(len(sections))
        for block, index, frames in sections:
            d, o = m.anim_block(block, index, a)
            if d is None or block == -1:
                wi(-1); continue
            st, en = srcmdl.chain_extent(d, o, frames)
            wi(blob.tell()); blob.write(d[st:en])
            while blob.tell() % 4: blob.write(b'\0')
        wi(len(a['movements']))
        for mv in a['movements']:
            wi(mv['endframe'], mv['flags']); wf(mv['v0'], mv['v1'], mv['angle'], *mv['vector'], *mv['position'])
        wi(0)
    wi(len(m.seqs))
    for k, sq in enumerate(m.seqs):
        so = m.i(192) + 212 * k
        ws(sq['name']); ws(sq['activity']); wi(sq['actweight'], sq['flags']); wf(sq['fadein'], sq['fadeout'])
        gx, gy = sq['groupsize']
        wi(gx, gy, -1, -1)
        wf(*sq['paramstart'], *sq['paramend'])
        wi(0)
        for y in range(gy):
            for x in range(gx): wi(sq['anims'][y][x])
        wf(*sq['weights'])
        wi(sq['nextseq'] - 1 if sq['nextseq'] > 0 else -1)
        wi(len(sq['events']))
        wi(len(sq['autolayers']))
        ws(sq['keyvalues'])
        wi(0)
        wi(-1)
        wf(*struct.unpack_from('<6f', m.d, so + 32))
    data = blob.getvalue()
    wi(len(data)); ab.write(data)
    (OUT / (key + '_anims.bytes')).write_bytes(ab.getvalue())
    print('emptool anims', len(ab.getvalue()) // 1024, 'KB', len(m.anims), 'anims', len(m.seqs), 'seqs')


bake_anims()
