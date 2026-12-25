import io
import re
import shutil
import struct
import sys
from pathlib import Path

import numpy as np
from srctools.vpk import VPK
from srctools.vtf import VTF

sys.path.insert(0, str(Path(__file__).parent))
import srcmdl
from srcmdl import Mdl, get, u_quat, u_vec

HU = 0.019
OUT = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs/StoryNpcs')
TEX = OUT / 'Textures'
AUDIO = OUT / 'Audio'
HL2 = Path('C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2')
GPHYS_AUDIO = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/Audio')
PREFIX = 'story_'


def use_ep2_packs():
    srcmdl._packs = [
        VPK(str(HL2 / 'ep2' / 'ep2_pak_dir.vpk')),
        VPK(str(HL2 / 'episodic' / 'ep1_pak_dir.vpk')),
    ] + [VPK(str(HL2 / 'hl2' / f'hl2_{s}_dir.vpk')) for s in ('misc', 'pak', 'textures', 'sound_misc', 'sound_vo_english')]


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


MODELS = {
    'Eli': ('models/eli.mdl', 'EliFace', 'EliAnims',
            ['models/Eli_anims.mdl', 'models/Eli_postures.mdl', 'models/Eli_gestures.mdl',
             'models/humans/male_shared.mdl', 'models/humans/male_ss.mdl'], 0),
    'Kleiner': ('models/kleiner.mdl', 'KleinerFace', 'KleinerAnims',
                ['models/Kleiner_animations.mdl', 'models/humans/male_shared.mdl',
                 'models/Kleiner_postures.mdl', 'models/Kleiner_gestures.mdl'], 0),
    'Mossman': ('models/mossman.mdl', 'MossmanFace', 'MossmanAnims',
                ['models/mossman_anims.mdl', 'models/mossman_postures.mdl', 'models/mossman_gestures.mdl',
                 'models/humans/female_shared.mdl'], 1),
    'Breen': ('models/breen.mdl', 'BreenFace', 'BreenAnims',
              ['models/breen_anims.mdl', 'models/breen_postures.mdl', 'models/breen_gestures.mdl',
               'models/humans/male_shared.mdl'], 0),
    'GMan': ('models/gman.mdl', 'GManFace', 'GManAnims',
             ['models/gman.mdl', 'models/Gman_gestures.mdl', 'models/Gman_postures.mdl', 'models/Gman_animations.mdl'], 0),
    'Magnusson': ('models/magnusson.mdl', 'MagnussonFace', 'MagnussonAnims',
                  ['models/magnusson_animations.mdl', 'models/magnusson_postures.mdl',
                   'models/magnusson_gestures.mdl', 'models/humans/male_shared.mdl'], 0),
}


def bake_anims(name, base_path, includes, out_name):
    base = Mdl(base_path)
    incs = [Mdl(p) for p in includes]
    bones = base.bones
    names = [b['name'] for b in bones]
    for m, p in zip(incs, includes):
        mn = [b['name'] for b in m.bones]
        assert mn == names[:len(mn)], (name, p, len(mn), len(names), mn[-3:], names[-3:])
    poses = []
    for m in incs:
        for p in m.pose_params:
            if p['name'] not in [q['name'] for q in poses]:
                poses.append(p)
    pidx = {p['name']: k for k, p in enumerate(poses)}
    w = W()
    w.raw(b'GSAL'); w.i(2)
    w.i(len(bones))
    for b in bones:
        w.s(b['name']); w.i(b['parent'])
        w.f(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); w.i(b['flags'])
    w.i(len(poses))
    for p in poses:
        w.s(p['name']); w.f(p['start'], p['end'], p['loop'])
    atts = {}
    for m in incs:
        for a in m.attachments:
            atts.setdefault(a['name'], a)
    w.i(len(atts))
    for a in atts.values():
        w.s(a['name']); w.i(a['bone']); w.f(*a['local'])
    w.i(len(base.ikchains))
    for c in base.ikchains:
        w.s(c['name']); w.i(len(c['links']), *c['links'])
    w.i(len(incs))
    for m in incs:
        extra = bones[len(m.bones):]
        for b in list(m.bones) + extra:
            w.f(*b['posscale'], *b['rotscale'])
    blob = io.BytesIO()
    anim_base, seq_base = [], []
    na = ns = 0
    for m in incs:
        anim_base.append(na); seq_base.append(ns); na += len(m.anims); ns += len(m.seqs)
    w.i(na)
    for si, m in enumerate(incs):
        for a in m.anims:
            w.s(a['name']); w.f(a['fps']); w.i(a['flags'], a['numframes'], a['sectionframes'], si)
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
    w.i(ns)
    for mi, m in enumerate(incs):
        def gp(local):
            return pidx[m.pose_params[local]['name']] if 0 <= local < len(m.pose_params) else -1
        for k, sq in enumerate(m.seqs):
            so = m.i(192) + 212 * k
            w.s(sq['name']); w.s(sq['activity']); w.i(sq['actweight'], sq['flags']); w.f(sq['fadein'], sq['fadeout'])
            gx, gy = sq['groupsize']
            w.i(gx, gy, gp(sq['paramindex'][0]), gp(sq['paramindex'][1]))
            w.f(*sq['paramstart'], *sq['paramend'])
            if sq['posekeys']:
                w.i(1); w.f(*[sq['posekeys'][p][x] for p in range(2) for x in range(gx)])
            else:
                w.i(0)
            for y in range(gy):
                for x in range(gx):
                    w.i(sq['anims'][y][x] + anim_base[mi])
            wts = list(sq['weights'])
            assert len(wts) == len(m.bones), (name, len(wts), len(m.bones))
            wts += [0.0] * (len(bones) - len(wts))
            w.f(*wts)
            w.i(sq['nextseq'] + seq_base[mi] if sq['nextseq'] > 0 else -1)
            w.i(len(sq['events']))
            for e in sq['events']:
                w.f(e['cycle']); w.i(e['event'], e['type']); w.s(e['options']); w.s(e['name'])
            w.i(len(sq['autolayers']))
            for al in sq['autolayers']:
                w.i(al['seq'] + seq_base[mi], gp(al['pose']), al['flags']); w.f(al['start'], al['peak'], al['tail'], al['end'])
            w.s(sq['keyvalues'])
            nlocks = m.i(so + 164)
            w.i(nlocks)
            for l in range(nlocks):
                lo = so + m.i(so + 168) + 32 * l
                w.i(m.i(lo)); w.f(m.f(lo + 4), m.f(lo + 8)); w.i(m.i(lo + 12))
            w.i(gp(m.i(so + 180)))
            w.f(*sq_bounds(m, so))
    data = blob.getvalue()
    w.i(len(data)); w.raw(data)
    out = w.bytes()
    (OUT / f'{out_name}.bytes').write_bytes(out)
    print(f'{name} anims: {len(out) // 1024} KB, {na} anims, {ns} seqs, {len(poses)} poses, {len(bones)} bones')


CANON = None
tex_done = {}


def vtf_png(path, name):
    if path in tex_done:
        return tex_done[path]
    data = get(path)
    if data is None:
        raise FileNotFoundError(path)
    img = VTF.read(io.BytesIO(data)).get().to_PIL()
    TEX.mkdir(parents=True, exist_ok=True)
    img.save(TEX / (name + '.png'))
    tex_done[path] = name
    return name


def material(texname, dirs):
    for d in dirs:
        p = ('materials/' + d + texname + '.vmt').replace(chr(92), '/').lower()
        vmt = get(p)
        if vmt is not None:
            return p, vmt.decode('latin1')
    raise FileNotFoundError(texname)


def vmt_value(vmt, key):
    r = re.findall(r'"?\$' + key + r'"?\s+"?([^"\r\n]+?)"?\s*[\r\n]', vmt, re.I)
    return r[-1].strip().replace(chr(92), '/').lower() if r else None


def tex_key(path):
    return PREFIX + re.sub(r'[^a-z0-9]+', '_', path.replace('materials/models/', '')[:-4])


def flex_rules(m, descs, ctrl):
    out = []
    i = m.i
    for k in range(i(276)):
        o = i(280) + 12 * k
        flex, nops, opi = i(o), i(o + 4), i(o + 8)
        ops = []
        for j in range(nops):
            op, v = struct.unpack_from('<ii', m.d, o + opi + 8 * j)
            fv = struct.unpack_from('<f', m.d, o + opi + 8 * j + 4)[0]
            idx = 0
            if op == 1:
                idx = 0
            elif op == 3:
                idx = CANON.index(descs[v])
            elif op in (2, 15, 16, 17, 18, 19, 20, 21):
                assert 0 <= v < len(ctrl), (op, v)
                idx = v
            elif op in (4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14):
                idx = 0
            else:
                raise ValueError(('unknown flex rule op', op, v))
            out_v = fv if op == 1 else 0.0
            ops.append((op, idx, out_v))
        out.append((CANON.index(descs[flex]), ops))
    return out


def bake_face(path, face_key, face_file, female=0):
    m = Mdl(path)
    i = m.i
    vvd = get(path[:-4] + '.vvd')
    vtx = get(path[:-4] + '.dx90.vtx')
    assert m.i(8) == struct.unpack_from('<i', vvd, 8)[0]
    tex = [m.s(i(208) + k * 64 + i(i(208) + k * 64)) for k in range(i(204))]
    dirs = [m.s(i(i(216) + k * 4)) for k in range(i(212))]
    skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
    descs = [m.s(i(264) + 4 * k + i(i(264) + 4 * k)) for k in range(i(260))]
    ctrl = []
    for k in range(i(268)):
        o = i(272) + 20 * k
        ctrl.append(m.s(o + i(o + 4)))
    print(f'{face_file}: {len(descs)} descs, {sum(d in CANON for d in descs)} in canon, {len(ctrl)} controllers')
    w = W()
    w.raw(b'GSMD'); w.i(1)
    w.s(face_key); w.i(1 if female else 0)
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
        if proctype == 2:
            po = o + procidx
            control, ntrig, tidx = i(po), i(po + 4), i(po + 8)
            w.i(2, control, ntrig)
            for t in range(ntrig):
                to = po + tidx + 48 * t
                inv_tol = m.f(to); trig = struct.unpack_from('<4f', m.d, to + 4)
                pos = m.f3(to + 20); q = struct.unpack_from('<4f', m.d, to + 32)
                w.f(inv_tol, *u_quat(trig), *[c * HU for c in u_vec(pos)], *u_quat(q))
        else:
            if proctype not in (0, 4):
                print('skipping procedural bone', b['name'], proctype)
            w.i(0)
    w.i(len(m.attachments))
    for a in m.attachments:
        L = np.array(a['local']).reshape(3, 4)
        R = L[:, :3]; t = L[:, 3]
        C = np.array([[0, -1, 0], [0, 0, 1], [1, 0, 0]], float)
        Ru = C @ R @ C.T
        w.s(a['name']); w.i(a['bone']); w.f(*(C @ t * HU), *Ru.T.flatten())
    w.i(len(m.hitboxes))
    for h in m.hitboxes:
        lo = np.array(u_vec(h['min'])) * HU; hi = np.array(u_vec(h['max'])) * HU
        w.i(h['bone'], h['group']); w.f(*np.minimum(lo, hi), *np.maximum(lo, hi))
    rules = flex_rules(m, descs, ctrl)
    w.i(len(rules))
    for d, ops in rules:
        w.i(d, len(ops))
        for op, idx, v in ops:
            w.B(op); w.h(idx); w.f(v)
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
    for j in range(nmesh):
        a = model + i(model + 76) + 116 * j
        mat, _, nv, vbase, nflex, flexidx, eye_mat, ei = struct.unpack_from('<8i', m.d, a)
        texname = tex[skin[mat]]
        mpath, vmt = material(texname, dirs)
        basetex = vmt_value(vmt, 'basetexture')
        base_key = vtf_png('materials/' + basetex + '.vtf', tex_key('materials/' + basetex + '.vtf'))
        w.s(texname); w.s(base_key)
        if eye_mat:
            iris = vmt_value(vmt, 'iris')
            iris_key = vtf_png('materials/' + iris + '.vtf', tex_key('materials/' + iris + '.vtf'))
            e = model + i(model + 104) + 172 * ei
            w.i(1); w.s(iris_key)
            bone = i(e + 4)
            org = m.f3(e + 8); zoff, rad = m.f(e + 20), m.f(e + 24)
            up = m.f3(e + 28); fwd = m.f3(e + 40); iris_scale = m.f(e + 60)
            P = np.array(m.bones[bone]['pose_to_bone']).reshape(3, 4)
            inv = np.linalg.inv(P[:, :3])
            origin = inv @ (np.array(org) - P[:, 3])
            upm = inv @ np.array(up); fwdm = -(inv @ np.array(fwd))
            w.i(bone); w.f(*[c * HU for c in u_vec(origin)], *u_vec(upm), *u_vec(fwdm), zoff, rad * HU, HU / iris_scale)
            upper = struct.unpack_from('<3i', m.d, e + 68); lower = struct.unpack_from('<3i', m.d, e + 80)
            ut = struct.unpack_from('<3f', m.d, e + 92); lt = struct.unpack_from('<3f', m.d, e + 104)
            ul, ll = i(e + 116), i(e + 120)
            cm = lambda x: CANON.index(descs[x]) if 0 <= x < len(descs) and descs[x] in CANON else -1
            w.i(cm(ul), *[cm(x) for x in upper]); w.f(*ut)
            w.i(cm(ll), *[cm(x) for x in lower]); w.f(*lt)
        else:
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
        shapes = []
        for k in range(nflex):
            p = a + flexidx + k * 60
            desc, *targets = struct.unpack_from('<i4f', m.d, p)
            fnv, fvi, pair = i(p + 20), i(p + 24), i(p + 28)
            vtype = m.d[p + 32]
            assert vtype == 0
            recs = [struct.unpack_from('<HBB6e', m.d, p + fvi + 16 * hh) for hh in range(fnv)]
            for side, index in enumerate([desc, pair] if pair else [desc]):
                for delay in range(2):
                    rows = []
                    for vert, speed, balance, *delta in recs:
                        wt = (balance if side else 255 - balance) * (255 - speed if delay else speed) / 65025
                        if pair == 0:
                            wt = (255 - speed if delay else speed) / 255
                        if wt:
                            dp = u_vec(delta[:3]); dn = u_vec(delta[3:])
                            rows.append(struct.pack('<H6e', vert, *[c * HU * wt for c in dp], *[c * wt for c in dn]))
                    if rows:
                        key = 'V44:' + ':'.join(map(str, [CANON.index(descs[index]), delay, *targets, k]))
                        shapes.append((key, rows))
        w.i(len(shapes))
        for key, rows in shapes:
            w.s(key); w.i(len(rows)); w.raw(b''.join(rows))
    data = w.bytes()
    (OUT / 'Faces').mkdir(parents=True, exist_ok=True)
    (OUT / 'Faces' / (face_file + '.bytes')).write_bytes(data)
    print(f'{face_file}: {len(data) // 1024} KB')


def bake_audio():
    AUDIO.mkdir(parents=True, exist_ok=True)
    src = GPHYS_AUDIO / 'Player' / 'footsteps'
    for k in range(1, 5):
        for base in (f'tile{k}', f'concrete{k}'):
            p = src / f'{base}.wav'
            if p.exists():
                shutil.copyfile(p, AUDIO / f'story_step{k}.wav')
                break
        else:
            raise FileNotFoundError(f'no footstep wave for slot {k}')
    print('audio:', sorted(x.name for x in AUDIO.glob('*.wav')))


def main():
    global CANON
    use_ep2_packs()
    src = (Path(__file__).resolve().parents[2] / 'GPhys/Types/Choreo/SourceTables.cs').read_text(encoding='utf-8-sig')
    block = re.search(r'public static readonly string\[\] Descs\s*=\s*\{(.*?)\};', src, re.S).group(1)
    CANON = re.findall(r'"([^"]+)"', re.sub(r'//.*', '', block))
    OUT.mkdir(parents=True, exist_ok=True)
    what = sys.argv[1:] or ['anims', 'face', 'audio']
    if 'anims' in what:
        for name, (path, _, anims, includes, _) in MODELS.items():
            bake_anims(name, path, includes, anims)
    if 'face' in what:
        for name, (path, face_key, _, _, female) in MODELS.items():
            bake_face(path, face_key.replace('Face', '').lower(), face_key, female)
        bake_face('models/props_c17/briefcase001a.mdl', 'gman_briefcase', 'gman_briefcase', 0)
        print('textures:', len(tex_done), sorted(tex_done.values()))
    if 'audio' in what:
        bake_audio()


if __name__ == '__main__':
    main()
