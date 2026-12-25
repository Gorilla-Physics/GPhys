import re
import struct
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'StoryNPCs'))
import bake_story as b

OUT = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs/Vortigaunt')
b.OUT = OUT
b.TEX = OUT / 'Textures'
b.PREFIX = 'vortigaunt_'
b.CANON = None

DESC_MAP = {
    0: 0, 1: 1, 2: 2, 3: 3,
    4: 4, 5: 5, 6: 6, 7: 7,
    85: -1,
}

CTRL_MAP = [
    0, 2, 4, 6, 8, 9,
    10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27,
    28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41,
    42, 33, 34, 16, 17, 42, 43,
    44, 45, 46, 47, 48, 49, 50, 51, 52, 53,
]


def map_desc(model_index):
    if model_index in DESC_MAP:
        return DESC_MAP[model_index]
    return b.CANON.index(b.DESCS[model_index])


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
            if op == 3:
                idx = map_desc(v)
            elif op in (2, 15, 16, 17, 18, 19, 20, 21):
                idx = CTRL_MAP[v]
            else:
                idx = 0
            if idx < 0:
                raise ValueError(('unmapped flex input', op, v))
            out_v = fv if op == 1 else 0.0
            ops.append((op, idx, out_v))
        out.append((map_desc(flex), ops))
    return out


def bake_face(path, face_key, face_file, female=0):
    m = b.Mdl(path)
    i = m.i
    vvd = b.get(path[:-4] + '.vvd')
    vtx = b.get(path[:-4] + '.dx90.vtx')
    assert m.i(8) == struct.unpack_from('<i', vvd, 8)[0]
    had = getattr(b, 'DESCS', None)
    b.DESCS = [m.s(i(264) + 4 * k + i(i(264) + 4 * k)) for k in range(i(260))]
    tex = [m.s(i(208) + k * 64 + i(i(208) + k * 64)) for k in range(i(204))]
    dirs = [m.s(i(i(216) + k * 4)) for k in range(i(212))]
    skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
    descs = b.DESCS
    ctrl = []
    for k in range(i(268)):
        o = i(272) + 20 * k
        ctrl.append(m.s(o + i(o + 4)))
    print(f'{face_file}: {len(descs)} descs, {len(ctrl)} controllers')
    w = b.W()
    w.raw(b'GSMD'); w.i(1)
    w.s(face_key); w.i(1 if female else 0)
    w.i(len(m.bones))
    for k, bone in enumerate(m.bones):
        o = i(160) + 216 * k
        w.s(bone['name']); w.i(bone['parent'])
        w.f(*[c * b.HU for c in b.u_vec(bone['pos'])], *b.u_quat(bone['quat']))
        P = np.eye(4); P[:3, :] = np.array(bone['pose_to_bone']).reshape(3, 4)
        T = np.zeros((4, 4)); T[0, 1] = -b.HU; T[1, 2] = b.HU; T[2, 0] = b.HU; T[3, 3] = 1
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
                w.f(inv_tol, *b.u_quat(trig), *[c * b.HU for c in b.u_vec(pos)], *b.u_quat(q))
        else:
            w.i(0)
    w.i(len(m.attachments))
    for a in m.attachments:
        L = np.array(a['local']).reshape(3, 4)
        R = L[:, :3]; t = L[:, 3]
        C = np.array([[0, -1, 0], [0, 0, 1], [1, 0, 0]], float)
        Ru = C @ R @ C.T
        w.s(a['name']); w.i(a['bone']); w.f(*(C @ t * b.HU), *Ru.T.flatten())
    w.i(len(m.hitboxes))
    for h in m.hitboxes:
        lo = np.array(b.u_vec(h['min'])) * b.HU; hi = np.array(b.u_vec(h['max'])) * b.HU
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
        mpath, vmt = b.material(texname, dirs)
        basetex = b.vmt_value(vmt, 'basetexture')
        base_key = b.vtf_png('materials/' + basetex + '.vtf', b.tex_key('materials/' + basetex + '.vtf'))
        w.s(texname); w.s(base_key)
        if eye_mat:
            iris_match = re.search(r'"\$iris"\s+"([^"]+)"', vmt, re.I)
            iris = iris_match.group(1).strip().replace(chr(92), '/').lower()
            iris_key = b.vtf_png('materials/' + iris + '.vtf', b.tex_key('materials/' + iris + '.vtf'))
            e = model + i(model + 104) + 172 * ei
            w.i(1); w.s(iris_key)
            bone = i(e + 4)
            org = m.f3(e + 8); zoff, rad = m.f(e + 20), m.f(e + 24)
            up = m.f3(e + 28); fwd = m.f3(e + 40); iris_scale = m.f(e + 60)
            P = np.array(m.bones[bone]['pose_to_bone']).reshape(3, 4)
            inv = np.linalg.inv(P[:, :3])
            origin = inv @ (np.array(org) - P[:, 3])
            upm = inv @ np.array(up); fwdm = -(inv @ np.array(fwd))
            w.i(bone); w.f(*[c * b.HU for c in b.u_vec(origin)], *b.u_vec(upm), *b.u_vec(fwdm), zoff, rad * b.HU, b.HU / iris_scale)
            upper = struct.unpack_from('<3i', m.d, e + 68); lower = struct.unpack_from('<3i', m.d, e + 80)
            ut = struct.unpack_from('<3f', m.d, e + 92); lt = struct.unpack_from('<3f', m.d, e + 104)
            ul, ll = i(e + 116), i(e + 120)
            cm = lambda x: map_desc(x) if 0 <= x < len(descs) else -1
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
            p = b.u_vec(row[4:7]); nn = b.u_vec(row[7:10])
            w.f(p[0] * b.HU, p[1] * b.HU, p[2] * b.HU); w.h(*[int(round(max(-1, min(1, c)) * 32767)) for c in nn]); w.f(row[10], 1 - row[11])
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
                if map_desc(index) < 0:
                    continue
                for delay in range(2):
                    rows = []
                    for vert, speed, balance, *delta in recs:
                        wt = (balance if side else 255 - balance) * (255 - speed if delay else speed) / 65025
                        if pair == 0:
                            wt = (255 - speed if delay else speed) / 255
                        if wt:
                            dp = b.u_vec(delta[:3]); dn = b.u_vec(delta[3:])
                            rows.append(struct.pack('<H6e', vert, *[c * b.HU * wt for c in dp], *[c * wt for c in dn]))
                    if rows:
                        key = 'V44:' + ':'.join(map(str, [map_desc(index), delay, *targets, k]))
                        shapes.append((key, rows))
        w.i(len(shapes))
        for key, rows in shapes:
            w.s(key); w.i(len(rows)); w.raw(b''.join(rows))
    data = w.bytes()
    (OUT / 'Faces').mkdir(parents=True, exist_ok=True)
    (OUT / 'Faces' / (face_file + '.bytes')).write_bytes(data)
    print(f'{face_file}: {len(data) // 1024} KB')
    b.DESCS = had


def main():
    b.use_ep2_packs()
    src = (Path(__file__).resolve().parents[2] / 'GPhys/Types/Choreo/SourceTables.cs').read_text(encoding='utf-8-sig')
    block = re.search(r'public static readonly string\[\] Descs\s*=\s*\{(.*?)\};', src, re.S).group(1)
    b.CANON = re.findall(r'"([^"]+)"', re.sub(r'//.*', '', block))
    OUT.mkdir(parents=True, exist_ok=True)
    b.TEX.mkdir(parents=True, exist_ok=True)
    includes = ['models/vortigaunt_anims.mdl', 'models/Vortigaunt_Gestures.mdl', 'models/Vortigaunt_Postures.mdl']
    b.bake_anims('Vortigaunt', 'models/vortigaunt.mdl', includes, 'VortigauntAnims')
    bake_face('models/vortigaunt.mdl', 'vortigaunt', 'VortigauntFace', 0)
    print('textures:', len(b.tex_done), sorted(b.tex_done.values()))


if __name__ == '__main__':
    main()
