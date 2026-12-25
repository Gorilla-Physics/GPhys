"""Bakes the Combine Advisor out of the installed Episode Two: body, arms, clips, textures and sounds.

The animation file only has cutscenes in it, hours of the grub floating across White Forest. This cuts the useful
bits out of them, pins the body where it is so the npc can do the flying, and ties the ends of the loops together.

python Tests/Advisor/bake_advisor.py <output folder>
"""
import io
import math
import re
import struct
import sys
import wave
import zlib
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'StoryNPCs'))
import bake_story as story
import srcmdl
from srcmdl import Mdl, angle_quat, quat_align, quat_blend, quat_mul, u_quat, u_vec
from srctools.vtf import VTF, ImageFormats

HU = 0.019
BODY, ANIMS = 'models/advisor.mdl', 'models/advisor_animations.mdl'
FPS, LOOPING, DELTA = 30.0, 1, 4

# name: (source clip, first frame, last frame, loop blend in frames, fade in)
CLIPS = {
    'idle': ('@idle', 0, 150, 0, .4),
    'fly': ('@dog_advisor', 57, 285, 24, .5),
    'search': ('@dog_advisor', 399, 770, 24, .5),
    'levitate': ('@SS_eli_advisor', 1254, 1360, 24, .35),
    'throw': ('@dog_advisor', 836, 936, 0, .12),
    'scream': ('@ss_advisor_start', 1318, 1396, 0, .2),
    'taste': ('@ss_advisor_start', 560, 722, 0, .3),
    'grab': ('@ss_advisor_start', 790, 900, 0, .25),
    'feed_start': ('@SS_eli_advisor', 1395, 1482, 0, .3),
    'feed': ('@SS_eli_advisor', 1482, 1960, 30, .2),
    'feed_end': ('@SS_eli_advisor', 2020, 2112, 0, .2),
    'stun': ('@dog_advisor', 1640, 1812, 24, .15),
    'wake': ('@wake', 140, 225, 0, .2),
    'pain': ('@combine_advisor_big_pain', 0, 77, 0, .1),
    'dash': ('@combine_advisor_escape', 120, 214, 0, .2),
    'flinch': ('a_flinch_gesture_one', 0, 25, 0, .05),
}

# the head voices and the blasts are in Audio/Advisor already.
SOUNDS = {f'npc/advisor/advisorscreenvx0{n}': f'advisor_screenvx0{n}' for n in range(1, 9)}
SOUNDS |= {
    'npc/advisor/advisor_speak01': 'advisor_speak01', 'npc/advisor/advisor_scream': 'advisor_scream',
    'npc/roller/mine/combine_mine_deploy1': 'advisor_shieldup', 'ambient/levels/citadel/stalk_poweroff_on_17_10': 'advisor_shielddown',
    'ambient/levels/citadel/zapper_warmup1': 'advisor_charge1', 'ambient/levels/citadel/zapper_warmup4': 'advisor_charge4',
}


def png(path, image):
    """no pillow needed for a plain rgb png."""
    h, w = image.shape[:2]
    rows = b''.join(b'\0' + image[y].tobytes() for y in range(h))
    chunk = lambda kind, data: struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) +
                     chunk(b'IDAT', zlib.compress(rows, 9)) + chunk(b'IEND', b''))


def texture(out, base):
    name = 'advisor_' + re.sub(r'[^a-z0-9]+', '_', base.split('/')[-1])
    path = out / 'Textures' / (name + '.png')
    if not path.exists():
        vtf = VTF.read(io.BytesIO(bytes(srcmdl.get('materials/' + base + '.vtf'))))
        frame = vtf.get(); frame.load()
        pixels = np.frombuffer(bytes(frame._data), np.uint8).reshape(vtf.height, vtf.width, 4)[:, :, :3]
        path.parent.mkdir(parents=True, exist_ok=True)
        png(path, pixels)
    return name


def meshes(m, path):
    vvd, vtx, i = srcmdl.get(path[:-4] + '.vvd'), srcmdl.get(path[:-4] + '.dx90.vtx'), m.i
    raw = np.frombuffer(vvd, '<f4', struct.unpack_from('<i', vvd, 16)[0] * 12, struct.unpack_from('<i', vvd, 56)[0]).reshape(-1, 12)
    fixes = struct.unpack_from('<i', vvd, 48)[0]
    if fixes:
        at = struct.unpack_from('<i', vvd, 52)[0]
        raw = np.concatenate([raw[s:s + c] for _, s, c in (struct.unpack_from('<3i', vvd, at + 12 * k) for k in range(fixes))])
    skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
    parts = struct.unpack_from('<i', vtx, 32)[0]
    for part in range(i(232)):
        bp = i(236) + 16 * part
        model, vb = bp + i(bp + 12), parts + 8 * part
        vm = vb + struct.unpack_from('<i', vtx, vb + 4)[0]
        lod = vm + struct.unpack_from('<i', vtx, vm + 4)[0]
        first = i(model + 84) // 48
        for j in range(i(model + 72)):
            a = model + i(model + 76) + 116 * j
            mat, _, count, base = struct.unpack_from('<4i', m.d, a)
            mesh, tri = lod + struct.unpack_from('<i', vtx, lod + 4)[0] + 9 * j, []
            for k in range(struct.unpack_from('<i', vtx, mesh)[0]):
                g = mesh + struct.unpack_from('<i', vtx, mesh + 4)[0] + 25 * k
                n, vo, _, io_, strips, so = struct.unpack_from('<6i', vtx, g)
                ids = [struct.unpack_from('<H', vtx, g + vo + 9 * x + 4)[0] for x in range(n)]
                for h in range(strips):
                    size, start, _, _, _, flag = struct.unpack_from('<4ihB', vtx, g + so + 27 * h)
                    assert flag == 1 and size % 3 == 0
                    tri += [ids[x] for x in struct.unpack_from(f'<{size}H', vtx, g + io_ + 2 * start)]
            yield skin[mat], raw[first + base:first + base + count], np.array(tri, np.int32).reshape(-1, 3)


def bake_model(out):
    m = Mdl(BODY); i = m.i
    tex = [m.s(i(208) + 64 * k + i(i(208) + 64 * k)) for k in range(i(204))]
    dirs = [m.s(i(i(216) + 4 * k)) for k in range(i(212))]
    w = story.W(); w.raw(b'GSMD'); w.i(1); w.s('advisor'); w.i(0); w.i(len(m.bones))
    T = np.zeros((4, 4)); T[0, 1] = -HU; T[1, 2] = HU; T[2, 0] = HU; T[3, 3] = 1
    for b in m.bones:
        P = np.eye(4); P[:3] = np.array(b['pose_to_bone']).reshape(3, 4)
        w.s(b['name']); w.i(b['parent']); w.f(*[c * HU for c in u_vec(b['pos'])], *u_quat(b['quat']))
        w.f(*(T @ P @ np.linalg.inv(T))[:3, :].T.flatten()); w.i(0)
    w.i(len(m.attachments))
    for a in m.attachments:
        L = np.eye(4); L[:3] = np.array(a['local']).reshape(3, 4); U = T @ L @ np.linalg.inv(T)
        w.s(a['name']); w.i(a['bone']); w.f(*U[:3, 3], *U[:3, :3].T.flatten())
    w.i(len(m.hitboxes))
    for h in m.hitboxes:
        a, b = np.array(u_vec(h['min'])) * HU, np.array(u_vec(h['max'])) * HU
        w.i(h['bone'], h['group']); w.f(*np.minimum(a, b), *np.maximum(a, b))
    w.i(0)
    parts = list(meshes(m, BODY)); w.i(len(parts)); triangles = 0
    for mat, v, ids in parts:
        _, vmt = story.material(tex[mat], dirs)
        w.s(tex[mat]); w.s(texture(out, story.vmt_value(vmt, 'basetexture'))); w.i(0)
        xyz, nrm = v[:, 4:7][ids], v[:, 7:10][ids].mean(1)
        if np.median((np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * nrm).sum(1)) > 0: ids = ids[:, ::-1]
        w.i(len(v)); links = v[:, 3:4].copy().view(np.uint8)
        for r, row in enumerate(v):
            n = links[r, 3]
            w.f(*[c * HU for c in u_vec(row[4:7])]); w.h(*[int(round(max(-1, min(1, c)) * 32767)) for c in u_vec(row[7:10])])
            w.f(row[10], 1 - row[11])
            q = [int(round(float(row[x]) * 255)) if x < n else 0 for x in range(3)]; q[0] += 255 - sum(q)
            w.B(*[int(links[r, x]) if x < n else 0 for x in range(3)], *q)
        w.i(ids.size); w.raw(ids.astype('<i4').tobytes()); w.i(0); triangles += len(ids)
    (out / 'Faces').mkdir(parents=True, exist_ok=True)
    (out / 'Faces' / 'AdvisorFace.bytes').write_bytes(w.bytes())
    print('body:', len(m.bones), 'bones', len(parts), 'meshes', triangles, 'triangles', len(m.hitboxes), 'hitboxes')


def euler(q):
    x, y, z, w = q
    return (math.atan2(2 * (w * x + y * z), 1 - 2 * (x * x + y * y)), math.asin(max(-1, min(1, 2 * (w * y - z * x)))),
            math.atan2(2 * (w * z + x * y), 1 - 2 * (y * y + z * z)))


def cut(m, clip):
    """[frame][bone] of (pos, quat), body pinned to the middle and looking down +x."""
    source, first, last, blend, _ = CLIPS[clip]
    index = next(k for k, a in enumerate(m.anims) if a['name'] == source)
    frames = [m.frame(index, f)[0] for f in range(first, last + 1)]
    if m.anims[index]['flags'] & DELTA: return frames
    middle = np.mean([f[0][0] for f in frames], axis=0)
    # the body bone lies along the grub's side, so its x axis is his left.
    yaw = np.mean([srcmdl.quat_rot(f[0][1], (1, 0, 0)) for f in frames], axis=0)
    turn = angle_quat(0, 0, math.pi / 2 - math.atan2(yaw[1], yaw[0]))
    travel = clip == 'dash'
    for k, f in enumerate(frames):
        off = np.array(f[0][0]) - middle
        if not travel and np.linalg.norm(off) > 40: off *= 40 / np.linalg.norm(off)
        if travel: off = np.zeros(3)
        f[0] = (srcmdl.quat_rot(turn, tuple(off)), quat_mul(turn, f[0][1]))
    if blend:
        # the end of the loop slides into its start.
        size = len(frames) - blend
        for k in range(blend):
            t = (k + .5) / blend; t = t * t * (3 - 2 * t)
            frames[k] = [(tuple((1 - t) * a + t * b for a, b in zip(p1, p2)), quat_blend(q1, q2, t))
                         for (p1, q1), (p2, q2) in zip(frames[size + k], frames[k])]
        frames = frames[:size] + [frames[0]]
    return frames


def stream(values):
    """mstudioanimvalue_t runs. a value that never moves costs four bytes."""
    if len(set(values)) == 1:
        out, left = b'', len(values)
        while left > 0:
            n = min(left, 255); out += struct.pack('<BBh', 1, n, values[0]); left -= n
        return out
    out = b''
    for at in range(0, len(values), 255):
        part = values[at:at + 255]
        out += struct.pack(f'<BB{len(part)}h', len(part), len(part), *part)
    return out


def encode(m, frames, delta, scales):
    chain, live = [], []
    for b, bone in enumerate(m.bones):
        base_pos, base_rot = ((0, 0, 0), (0, 0, 0)) if delta else (bone['pos'], bone['rot'])
        spots = np.array([f[b][0] for f in frames]) - base_pos
        turns = np.array([euler(f[b][1]) for f in frames]) - base_rot
        turns = (turns + math.pi) % (2 * math.pi) - math.pi
        pos_scale, rot_scale = scales[b]
        values = [np.clip(np.round(turns[:, k] / rot_scale), -32767, 32767).astype(int).tolist() for k in range(3)] + \
                 [np.clip(np.round(spots[:, k] / pos_scale), -32767, 32767).astype(int).tolist() for k in range(3)]
        body, heads = b'', []
        for k, run in enumerate(values):
            origin = 0 if k < 3 else 6
            heads.append(0 if not any(run) else 12 - origin + len(body))
            if any(run): body += stream(run)
        chain.append((b, 4 | 8 | (16 if delta else 0), struct.pack('<6h', *heads) + body))
    out = b''
    for k, (b, flags, data) in enumerate(chain):
        size = 4 + len(data)
        assert size < 32767
        out += struct.pack('<BBh', b, flags, 0 if k == len(chain) - 1 else size) + data
    return out


def bake_anims(out):
    base, m = Mdl(BODY), Mdl(ANIMS)
    assert [b['name'] for b in m.bones] == [b['name'] for b in base.bones]
    scales = [(300 / 32767, math.pi / 32767)] * len(m.bones)
    w = story.W(); w.raw(b'GSAL'); w.i(2); w.i(len(m.bones))
    for b in m.bones:
        w.s(b['name']); w.i(b['parent']); w.f(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); w.i(b['flags'])
    w.i(0)
    w.i(len(base.attachments))
    for a in base.attachments: w.s(a['name']); w.i(a['bone']); w.f(*a['local'])
    w.i(0); w.i(1)
    for p, r in scales: w.f(p, p, p, r, r, r)
    blob = io.BytesIO(); w.i(len(CLIPS))
    worst = 0
    for name in CLIPS:
        frames, delta = cut(m, name), name == 'flinch'
        fps = 35.0 if delta else FPS
        w.s('@' + name); w.f(fps); w.i(DELTA if delta else 0, len(frames), 0, 0, 1, blob.tell())
        data = encode(m, frames, delta, scales)
        blob.write(data)
        while blob.tell() % 4: blob.write(b'\0')
        w.i(0, 0)
        print(f'  {name}: {len(frames)} frames, {len(data) // 1024} KB')
    w.i(len(CLIPS))
    source = next(s for s in m.seqs if s['name'].lower() == 'flinchone')
    for k, (name, clip) in enumerate(CLIPS.items()):
        w.s(name); w.s(''); w.i(1, source['flags'] if name == 'flinch' else LOOPING if clip[3] or name == 'idle' else 0); w.f(clip[4], .2)
        w.i(1, 1, -1, -1); w.f(0, 0, 0, 0); w.i(0, k)
        w.f(*(source['weights'] if name == 'flinch' else [1.0] * len(m.bones))); w.i(-1, 0, 0); w.s(''); w.i(0, -1)
        w.f(-130, -130, -90, 130, 130, 90)
    data = blob.getvalue(); w.i(len(data)); w.raw(data)
    (out / 'AdvisorAnims.bytes').write_bytes(w.bytes())
    print('clips:', len(CLIPS), len(w.bytes()) // 1024, 'KB')


def bake_audio(out):
    (out / 'Audio').mkdir(parents=True, exist_ok=True)
    for source, name in SOUNDS.items():
        data = srcmdl.get('sound/' + source + '.wav')
        if data is None: raise FileNotFoundError(source)
        with wave.open(io.BytesIO(bytes(data))) as r:
            p, frames = r.getparams(), r.readframes(r.getnframes())
        if p.sampwidth == 1: frames = ((np.frombuffer(frames, np.uint8).astype(np.int16) - 128) * 256).astype('<i2').tobytes()
        with wave.open(str(out / 'Audio' / (name + '.wav')), 'wb') as o:
            o.setnchannels(p.nchannels); o.setsampwidth(2); o.setframerate(p.framerate); o.writeframes(frames)
    print('sounds:', len(SOUNDS))


if __name__ == '__main__':
    story.use_ep2_packs()
    target = Path(sys.argv[1]); target.mkdir(parents=True, exist_ok=True)
    bake_model(target); bake_anims(target); bake_audio(target)
