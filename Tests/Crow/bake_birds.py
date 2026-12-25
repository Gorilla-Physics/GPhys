import io, re, struct, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).parent.parent / 'BarneyCalhoun'))
import srcmdl
from srcmdl import Mdl, get, u_vec, u_quat
from srctools.vtf import VTF
from srctools.vpk import VPK

HU = 0.019
ROOT = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs')
HL2 = Path('C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2')

SPECIES = {
    'Pigeon': {
        'model': 'models/pigeon.mdl',
        'key': 'pigeon',
        'tex_prefix': 'pigeon_',
        'audio': {
            'pigeon_hop1.wav': 'sound/ambient/creatures/pigeon_idle2.wav',
            'pigeon_hop2.wav': 'sound/ambient/creatures/pigeon_idle3.wav',
            'pigeon_idle1.wav': 'sound/ambient/creatures/pigeon_idle1.wav',
            'pigeon_idle2.wav': 'sound/ambient/creatures/pigeon_idle2.wav',
            'pigeon_idle3.wav': 'sound/ambient/creatures/pigeon_idle3.wav',
            'pigeon_idle4.wav': 'sound/ambient/creatures/pigeon_idle4.wav',
            'pigeon_alert1.wav': 'sound/ambient/creatures/pigeon_idle2.wav',
            'pigeon_alert2.wav': 'sound/ambient/creatures/pigeon_idle3.wav',
            'pigeon_alert3.wav': 'sound/ambient/creatures/pigeon_idle4.wav',
            'pigeon_pain1.wav': 'sound/ambient/creatures/pigeon_idle1.wav',
            'pigeon_pain2.wav': 'sound/ambient/creatures/pigeon_idle3.wav',
            'pigeon_die1.wav': 'sound/ambient/creatures/pigeon_idle4.wav',
            'pigeon_die2.wav': 'sound/ambient/creatures/pigeon_idle1.wav',
            'pigeon_flap2.wav': 'sound/npc/crow/flap2.wav',
            'pigeon_squawk2.wav': 'sound/ambient/creatures/pigeon_idle3.wav',
            'pigeon_squawk3.wav': 'sound/ambient/creatures/pigeon_idle2.wav',
            'pigeon_gib.wav': 'sound/physics/flesh/flesh_squishy_impact_hard1.wav',
        },
    },
    'Seagull': {
        'model': 'models/seagull.mdl',
        'key': 'seagull',
        'tex_prefix': 'seagull_',
        'audio': {
            'seagull_hop1.wav': 'sound/ambient/creatures/seagull_idle2.wav',
            'seagull_hop2.wav': 'sound/ambient/creatures/seagull_idle3.wav',
            'seagull_idle1.wav': 'sound/ambient/creatures/seagull_idle1.wav',
            'seagull_idle2.wav': 'sound/ambient/creatures/seagull_idle2.wav',
            'seagull_idle3.wav': 'sound/ambient/creatures/seagull_idle3.wav',
            'seagull_idle4.wav': 'sound/ambient/creatures/seagull_idle1.wav',
            'seagull_alert1.wav': 'sound/ambient/creatures/seagull_idle1.wav',
            'seagull_alert2.wav': 'sound/ambient/creatures/seagull_idle2.wav',
            'seagull_alert3.wav': 'sound/ambient/creatures/seagull_idle3.wav',
            'seagull_pain1.wav': 'sound/ambient/creatures/seagull_pain1.wav',
            'seagull_pain2.wav': 'sound/ambient/creatures/seagull_pain2.wav',
            'seagull_die1.wav': 'sound/ambient/creatures/seagull_pain3.wav',
            'seagull_die2.wav': 'sound/ambient/creatures/seagull_idle3.wav',
            'seagull_flap2.wav': 'sound/npc/crow/flap2.wav',
            'seagull_squawk2.wav': 'sound/ambient/creatures/seagull_idle2.wav',
            'seagull_squawk3.wav': 'sound/ambient/creatures/seagull_idle3.wav',
            'seagull_gib.wav': 'sound/physics/flesh/flesh_squishy_impact_hard1.wav',
        },
    },
}


class W:
    def __init__(self): self.b = io.BytesIO()
    def i(self, *v): self.b.write(struct.pack(f'<{len(v)}i', *v))
    def f(self, *v): self.b.write(struct.pack(f'<{len(v)}f', *v))
    def h(self, *v): self.b.write(struct.pack(f'<{len(v)}h', *v))
    def B(self, *v): self.b.write(struct.pack(f'<{len(v)}B', *v))
    def s(self, t):
        e = t.encode('utf8'); self.i(len(e)); self.b.write(e)
    def raw(self, d): self.b.write(d)
    def bytes(self): return self.b.getvalue()


def sq_bounds(m, so):
    return struct.unpack_from('<6f', m.d, so + 32)


def bake_anims(name, cfg):
    out = ROOT / name
    m = Mdl(cfg['model'])
    bones = m.bones
    w = W()
    w.raw(b'GSAL'); w.i(2)
    w.i(len(bones))
    for b in bones:
        w.s(b['name']); w.i(b['parent'])
        w.f(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); w.i(b['flags'])
    w.i(0)
    w.i(0)
    w.i(len(m.ikchains))
    for c in m.ikchains:
        w.s(c['name']); w.i(len(c['links']), *c['links'])
    w.i(1)
    for b in bones:
        w.f(*b['posscale'], *b['rotscale'])
    blob = io.BytesIO()
    w.i(len(m.anims))
    for a in m.anims:
        w.s(a['name']); w.f(a['fps']); w.i(a['flags'], a['numframes'], a['sectionframes'], 0)
        nf, sf = a['numframes'], a['sectionframes']
        sections = []
        if sf:
            count = nf // sf + (2 if nf > sf else 1)
            for s in range(count):
                so = a['offset'] + a['sectionindex'] + 8 * s
                sections.append((m.i(so), m.i(so + 4), sf + 1))
        else:
            sections.append((a['animblock'], a['animindex'], nf))
        w.i(len(sections))
        for block, index, frames in sections:
            d, o = m.anim_block(block, index, a)
            if d is None or block == -1:
                w.i(-1); continue
            st, en = srcmdl.chain_extent(d, o, frames)
            w.i(blob.tell()); blob.write(d[st:en])
            while blob.tell() % 4: blob.write(b'\0')
        w.i(len(a['movements']))
        for mv in a['movements']:
            w.i(mv['endframe'], mv['flags']); w.f(mv['v0'], mv['v1'], mv['angle'], *mv['vector'], *mv['position'])
        rules = m.ikrules(m.anims.index(a))
        w.i(len(rules))
        for r in rules:
            w.i(r['type'], r['chain'], r['bone'], r['slot'])
            w.f(r['height'], r['radius'], r['floor'], r['start'], r['peak'], r['tail'], r['end'], r['contact'], r['drop'], r['top'])
    w.i(len(m.seqs))
    for k, sq in enumerate(m.seqs):
        so = m.i(192) + 212 * k
        w.s(sq['name']); w.s(sq['activity']); w.i(sq['actweight'], sq['flags']); w.f(sq['fadein'], sq['fadeout'])
        gx, gy = sq['groupsize']
        w.i(gx, gy, -1, -1)
        w.f(*sq['paramstart'], *sq['paramend'])
        if sq['posekeys']:
            w.i(1); w.f(*[sq['posekeys'][p][x] for p in range(2) for x in range(gx)])
        else:
            w.i(0)
        for y in range(gy):
            for x in range(gx):
                w.i(sq['anims'][y][x])
        wts = list(sq['weights'])
        assert len(wts) == len(bones), (len(wts), len(bones))
        w.f(*wts)
        w.i(sq['nextseq'] if sq['nextseq'] > 0 else -1)
        w.i(len(sq['events']))
        for e in sq['events']:
            w.f(e['cycle']); w.i(e['event'], e['type']); w.s(e['options']); w.s(e['name'])
        w.i(len(sq['autolayers']))
        for al in sq['autolayers']:
            w.i(al['seq'], -1, al['flags']); w.f(al['start'], al['peak'], al['tail'], al['end'])
        w.s(sq['keyvalues'])
        nlocks = m.i(so + 164)
        w.i(nlocks)
        for l in range(nlocks):
            lo = so + m.i(so + 168) + 32 * l
            w.i(m.i(lo)); w.f(m.f(lo + 4), m.f(lo + 8)); w.i(m.i(lo + 12))
        w.i(-1)
        w.f(*sq_bounds(m, so))
    data = blob.getvalue()
    w.i(len(data)); w.raw(data)
    out_bytes = w.bytes()
    out.mkdir(parents=True, exist_ok=True)
    (out / f'{name}Anims.bytes').write_bytes(out_bytes)
    print(name, 'anims', len(out_bytes) // 1024, 'KB', len(m.anims), 'anims', len(m.seqs), 'seqs')


def vtf_png(tex_dir, path, name):
    data = get(path)
    if data is None:
        raise FileNotFoundError(path)
    img = VTF.read(io.BytesIO(data)).get().to_PIL()
    tex_dir.mkdir(parents=True, exist_ok=True)
    img.save(tex_dir / (name + '.png'))
    return name


def material(texname, dirs):
    for d in dirs:
        p = ('materials/' + d + texname + '.vmt').replace(chr(92), '/').lower()
        vmt = get(p)
        if vmt is not None:
            return p, vmt.decode('latin1')
    raise FileNotFoundError(texname)


def vmt_value(vmt, key):
    r = re.search(r'"?\$' + key + r'"?\s+"?([^"\r\n]+?)"?\s*[\r\n]', vmt, re.I)
    return r[1].strip().replace(chr(92), '/').lower() if r else None


def bake_face(name, cfg):
    out = ROOT / name
    tex_dir = out / 'Textures'
    path = cfg['model']
    m = Mdl(path)
    i = m.i
    vvd = get(path[:-4] + '.vvd'); vtx = get(path[:-4] + '.dx90.vtx')
    assert m.i(8) == struct.unpack_from('<i', vvd, 8)[0]
    tex = [m.s(i(208) + k * 64 + i(i(208) + k * 64)) for k in range(i(204))]
    dirs = [m.s(i(i(216) + k * 4)) for k in range(i(212))]
    skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
    w = W()
    w.raw(b'GSMD'); w.i(1)
    w.s(cfg['key']); w.i(0)
    w.i(len(m.bones))
    for k, b in enumerate(m.bones):
        o = i(160) + 216 * k
        w.s(b['name']); w.i(b['parent'])
        w.f(*[c * HU for c in u_vec(b['pos'])], *u_quat(b['quat']))
        P = np.eye(4); P[:3, :] = np.array(b['pose_to_bone']).reshape(3, 4)
        T = np.zeros((4, 4)); T[0, 1] = -HU; T[1, 2] = HU; T[2, 0] = HU; T[3, 3] = 1
        B = T @ P @ np.linalg.inv(T)
        w.f(*B[:3, :].T.flatten())
        proctype, procidx = i(o + 164), i(o + 168)
        assert proctype == 0, (path, b['name'], proctype)
        w.i(0)
    w.i(0)
    w.i(len(m.hitboxes))
    for h in m.hitboxes:
        lo = np.array(u_vec(h['min'])) * HU; hi = np.array(u_vec(h['max'])) * HU
        w.i(h['bone'], h['group']); w.f(*np.minimum(lo, hi), *np.maximum(lo, hi))
    w.i(0)
    raw = np.frombuffer(vvd, dtype='<f4', count=struct.unpack_from('<i', vvd, 16)[0] * 12,
                        offset=struct.unpack_from('<i', vvd, 56)[0]).reshape(-1, 12)
    nfix = struct.unpack_from('<i', vvd, 48)[0]
    if nfix:
        parts = []
        for k in range(nfix):
            lod, start, count = struct.unpack_from('<3i', vvd, struct.unpack_from('<i', vvd, 52)[0] + 12 * k)
            parts.append(raw[start:start + count])
        verts = np.concatenate(parts)
    else:
        verts = raw
    bp = i(236); model = bp + i(bp + 12)
    body = struct.unpack_from('<i', vtx, 32)[0]
    vm = body + struct.unpack_from('<i', vtx, body + 4)[0]
    lodo = vm + struct.unpack_from('<i', vtx, vm + 4)[0]
    nmesh = i(model + 72)
    w.i(nmesh)
    base_key = ''
    for j in range(nmesh):
        a = model + i(model + 76) + 116 * j
        mat, _, nv, vbase, nflex, flexidx, eye_mat, ei = struct.unpack_from('<8i', m.d, a)
        texname = tex[skin[mat]]
        mpath, vmt = material(texname, dirs)
        basetex = vmt_value(vmt, 'basetexture')
        base_key = vtf_png(tex_dir, 'materials/' + basetex + '.vtf',
                           cfg['tex_prefix'] + re.sub(r'[^a-z0-9]+', '_', basetex.split('/')[-1]))
        w.s(texname); w.s(base_key)
        assert eye_mat == 0
        w.i(0)
        mesh = lodo + struct.unpack_from('<i', vtx, lodo + 4)[0] + 9 * j
        tri = []
        for k in range(struct.unpack_from('<i', vtx, mesh)[0]):
            g = mesh + struct.unpack_from('<i', vtx, mesh + 4)[0] + 25 * k
            n, vo, ni, idxoff, nstrip, so = struct.unpack_from('<6i', vtx, g)
            mapping = [struct.unpack_from('<H', vtx, g + vo + 9 * x + 4)[0] for x in range(n)]
            for hh in range(nstrip):
                count, start, _, _, _, flag = struct.unpack_from('<4ihB', vtx, g + so + hh * 27)
                assert flag == 1 and count % 3 == 0
                tri.extend(mapping[x] for x in struct.unpack_from(f'<{count}H', vtx, g + idxoff + start * 2))
        v = verts[vbase:vbase + nv]
        pos = v[:, 4:7]; norm = v[:, 7:10]
        ids = np.array(tri, dtype=np.int32).reshape(-1, 3)
        xyz = pos[ids]
        align = (np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * norm[ids].mean(axis=1)).sum(axis=1)
        if np.median(align) > 0:
            ids = ids[:, ::-1]
        w.i(nv)
        bw = v[:, 0:3]; bidx = v[:, 3:4].copy().view(np.uint8)
        for r in range(nv):
            row = v[r]
            p = u_vec(row[4:7]); nn = u_vec(row[7:10])
            w.f(p[0] * HU, p[1] * HU, p[2] * HU); w.h(*[int(round(max(-1, min(1, c)) * 32767)) for c in nn]); w.f(row[10], 1 - row[11])
            nb = bidx[r, 3]
            bs = [int(bidx[r, q]) if q < nb else 0 for q in range(3)]
            ws = [float(bw[r, q]) if q < nb else 0.0 for q in range(3)]
            q8 = [int(round(x * 255)) for x in ws]
            q8[0] += 255 - sum(q8) if nb else 0
            w.B(*bs, *q8)
        w.i(ids.size); w.raw(ids.astype('<i4').tobytes())
        assert nflex == 0
        w.i(0)
    data = w.bytes()
    (out / 'Faces').mkdir(parents=True, exist_ok=True)
    (out / 'Faces' / f'{name}Face.bytes').write_bytes(data)
    print(name, 'face', len(data) // 1024, 'KB, texture', base_key, 'meshes', nmesh)


def bake_audio():
    plan = {}
    for name, cfg in SPECIES.items():
        out = ROOT / name / 'Audio'
        for target, source in cfg['audio'].items():
            plan.setdefault(source.lower(), []).append((out, target))
    vpk = VPK(HL2 / 'hl2' / 'hl2_sound_misc_dir.vpk')
    found = set()
    for fi in vpk:
        key = fi.filename.lower().replace(chr(92), '/')
        if key not in plan:
            continue
        data = fi.read()
        for out, target in plan[key]:
            out.mkdir(parents=True, exist_ok=True)
            (out / target).write_bytes(data)
        found.add(key)
    missing = sorted(set(plan) - found)
    if missing:
        raise FileNotFoundError(missing)
    print('audio', sum(len(v) for v in plan.values()), 'files from', len(found), 'sources')


def main():
    what = sys.argv[1:] or ['anims', 'face', 'audio']
    if 'anims' in what:
        for name, cfg in SPECIES.items():
            bake_anims(name, cfg)
    if 'face' in what:
        for name, cfg in SPECIES.items():
            bake_face(name, cfg)
    if 'audio' in what:
        bake_audio()


if __name__ == '__main__':
    main()
