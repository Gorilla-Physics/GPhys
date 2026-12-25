# Bakes the HL2 zombies (classic, poison, fast + their torso/legs gibs) into the gphys bundle.
# Dev-time only: reads the HL2 VPKs and writes .bytes/.png/.wav under GPhysUnity/Assets/BundledAssets/GPhys/NPCs/Zombie.
# Format is the same GSAL (anim library) / GSMD (studio face) pair the Monk/Alyx bakes write. Every bodypart's
# sub model gets baked as its own named mesh ("<bodypart>/<texture>") so the mod can flip bodygroups by name.
import io, re, struct, sys, subprocess, tempfile
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).parent.parent / 'Monk'))
sys.path.insert(0, str(Path(__file__).parent.parent / 'BarneyCalhoun'))
import srcmdl
from srcmdl import Mdl, get, u_vec, u_quat
from srctools.vtf import VTF
import bake_monk as monk

HU = 0.019
OUT = Path('C:/Users/Admin/GPhysUnity/Assets/BundledAssets/GPhys/NPCs/Zombie')
TEX = OUT / 'Textures'
AUDIO = OUT / 'Audio'
HL2 = Path('C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2')

MODELS = {
    'ZombieClassic': 'models/zombie/classic.mdl',
    'ZombieClassicTorso': 'models/zombie/classic_torso.mdl',
    'ZombieClassicLegs': 'models/zombie/classic_legs.mdl',
    'ZombiePoison': 'models/zombie/poison.mdl',
    'ZombieFast': 'models/zombie/fast.mdl',
    'ZombieFastTorso': 'models/zombie/fast_torso.mdl',
    'ZombieFastGibTorso': 'models/gibs/fast_zombie_torso.mdl',
    'ZombieFastGibLegs': 'models/gibs/fast_zombie_legs.mdl',
    'Zombine': 'models/zombie/zombie_soldier.mdl',
    'ZombineTorso': 'models/zombie/zombie_soldier_torso.mdl',
    'ZombineLegs': 'models/zombie/zombie_soldier_legs.mdl',
}

SOUNDS = [
    'E3_Phystown.Slicer', 'NPC_BaseZombie.PoundDoor', 'NPC_BaseZombie.Swat', 'AI_BaseNPC.BodyDrop_Heavy',
    'NPC_BaseZombie.Moan1', 'NPC_BaseZombie.Moan2', 'NPC_BaseZombie.Moan3', 'NPC_BaseZombie.Moan4',
    'Zombie.FootstepRight', 'Zombie.FootstepLeft', 'Zombie.ScuffRight', 'Zombie.ScuffLeft', 'Zombie.AttackHit',
    'Zombie.AttackMiss', 'Zombie.Pain', 'Zombie.Die', 'Zombie.Alert', 'Zombie.Idle', 'Zombie.Attack',
    'NPC_PoisonZombie.Die', 'NPC_PoisonZombie.ThrowWarn', 'NPC_PoisonZombie.Throw', 'NPC_PoisonZombie.Idle',
    'NPC_PoisonZombie.Pain', 'NPC_PoisonZombie.Alert', 'NPC_PoisonZombie.FootstepRight', 'NPC_PoisonZombie.FootstepLeft',
    'NPC_PoisonZombie.Attack', 'NPC_PoisonZombie.FastBreath', 'NPC_PoisonZombie.Moan1',
    'NPC_FastZombie.LeapAttack', 'NPC_FastZombie.FootstepRight', 'NPC_FastZombie.FootstepLeft', 'NPC_FastZombie.AttackHit',
    'NPC_FastZombie.AttackMiss', 'NPC_FastZombie.Attack', 'NPC_FastZombie.Idle', 'NPC_FastZombie.AlertFar',
    'NPC_FastZombie.AlertNear', 'NPC_FastZombie.GallopLeft', 'NPC_FastZombie.GallopRight', 'NPC_FastZombie.Scream',
    'NPC_FastZombie.RangeAttack', 'NPC_FastZombie.Frenzy', 'NPC_FastZombie.NoSound', 'NPC_FastZombie.Die',
    'NPC_FastZombie.Gurgle', 'NPC_FastZombie.Moan1',
    'Zombine.ScuffRight', 'Zombine.ScuffLeft', 'Zombine.Pain', 'Zombine.Die', 'Zombine.Alert', 'Zombine.Idle',
    'Zombine.ReadyGrenade', 'Zombine.Charge', 'ATV_engine_null',
    'NPC_CombineS.RunFootstepLeft', 'NPC_CombineS.RunFootstepRight',
]

ANIM_SOURCE = {'Zombine': 'models/zombie/zombie_soldier_animations.mdl'}


def bake_library(key, path):
    body = Mdl(path)
    m = Mdl(ANIM_SOURCE[key]) if key in ANIM_SOURCE else body
    assert [b['name'] for b in m.bones] == [b['name'] for b in body.bones], key
    w = monk.W()
    bones = m.bones
    w.raw(b'GSAL'); w.i(2)
    w.i(len(bones))
    for b in bones:
        w.s(b['name']); w.i(b['parent'])
        w.f(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); w.i(b['flags'])
    w.i(len(m.pose_params))
    for p in m.pose_params:
        w.s(p['name']); w.f(p['start'], p['end'], p['loop'])
    w.i(len(body.attachments))
    for a in body.attachments:
        w.s(a['name']); w.i(a['bone']); w.f(*a['local'])
    w.i(len(m.ikchains))
    for c in m.ikchains:
        w.s(c['name']); w.i(len(c['links']), *c['links'])
    w.i(1)
    for b in bones:
        w.f(*b['posscale'], *b['rotscale'])
    blob = io.BytesIO()
    w.i(len(m.anims))
    for ai, a in enumerate(m.anims):
        w.s(a['name']); w.f(a['fps']); w.i(a['flags'], a['numframes'], a['sectionframes'], 0)
        nf, sf = a['numframes'], a['sectionframes']
        sections = []
        if sf:
            for s in range(nf // sf + (2 if nf > sf else 1)):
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
        rules = m.ikrules(ai)
        w.i(len(rules))
        for r in rules:
            w.i(r['type'], r['chain'], r['bone'], r['slot'])
            w.f(r['height'], r['radius'], r['floor'], r['start'], r['peak'], r['tail'], r['end'], r['contact'], r['drop'], r['top'])
    w.i(len(m.seqs))
    gp = lambda local: local if 0 <= local < len(m.pose_params) else -1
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
                w.i(sq['anims'][y][x])
        w.f(*sq['weights'])
        w.i(sq['nextseq'] if sq['nextseq'] > 0 else -1)
        w.i(len(sq['events']))
        for e in sq['events']:
            w.f(e['cycle']); w.i(e['event'], e['type']); w.s(e['options']); w.s(e['name'])
        w.i(len(sq['autolayers']))
        for al in sq['autolayers']:
            w.i(al['seq'], gp(al['pose']), al['flags']); w.f(al['start'], al['peak'], al['tail'], al['end'])
        w.s(sq['keyvalues'])
        nlocks = m.i(so + 164)
        w.i(nlocks)
        for l in range(nlocks):
            lo = so + m.i(so + 168) + 32 * l
            w.i(m.i(lo)); w.f(m.f(lo + 4), m.f(lo + 8)); w.i(m.i(lo + 12))
        w.i(gp(m.i(so + 180)))
        w.f(*monk.sq_bounds(m, so))
    data = blob.getvalue()
    w.i(len(data)); w.raw(data)
    out = w.bytes()
    (OUT / (key + 'Anims.bytes')).write_bytes(out)
    print(key, 'anims', len(out) // 1024, 'KB', len(m.anims), 'anims', len(m.seqs), 'seqs')


def tex_key(path):
    return 'zombie_' + re.sub(r'[^a-z0-9]+', '_', path.replace('materials/models/', '')[:-4])


def bake_face(key, path):
    m = Mdl(path)
    i = m.i
    vvd = get(path[:-4] + '.vvd'); vtx = get(path[:-4] + '.dx90.vtx')
    tex = [m.s(i(208) + k * 64 + i(i(208) + k * 64)) for k in range(i(204))]
    dirs = [m.s(i(i(216) + k * 4)) for k in range(i(212))]
    skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
    w = monk.W()
    w.raw(b'GSMD'); w.i(1)
    w.s(key); w.i(0)
    w.i(len(m.bones))
    for k, b in enumerate(m.bones):
        o = i(160) + 216 * k
        w.s(b['name']); w.i(b['parent'])
        w.f(*[c * HU for c in u_vec(b['pos'])], *u_quat(b['quat']))
        P = np.eye(4); P[:3, :] = np.array(b['pose_to_bone']).reshape(3, 4)
        T = np.zeros((4, 4)); T[0, 1] = -HU; T[1, 2] = HU; T[2, 0] = HU; T[3, 3] = 1
        B = T @ P @ np.linalg.inv(T)
        w.f(*B[:3, :].T.flatten())
        w.i(0)
    w.i(len(m.attachments))
    C = np.array([[0, -1, 0], [0, 0, 1], [1, 0, 0]], float)
    for a in m.attachments:
        L = np.array(a['local']).reshape(3, 4)
        w.s(a['name']); w.i(a['bone']); w.f(*(C @ L[:, 3] * HU), *(C @ L[:, :3] @ C.T).T.flatten())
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
    subs = []
    vtx_body = struct.unpack_from('<i', vtx, 32)[0]
    for bpi in range(i(232)):
        bp = i(236) + 16 * bpi
        name = m.s(bp + i(bp))
        nmodels = i(bp + 4)
        mi = 0 if bpi == 0 else 1
        if mi >= nmodels:
            continue
        model = bp + i(bp + 12) + 148 * mi
        vbp = vtx_body + 8 * bpi
        vm = vbp + struct.unpack_from('<i', vtx, vbp + 4)[0] + 8 * mi
        lodo = vm + struct.unpack_from('<i', vtx, vm + 4)[0]
        subs.append((name, model, lodo))
    meshes = []
    for name, model, lodo in subs:
        vbase0 = i(model + 84) // 48
        for j in range(i(model + 72)):
            a = model + i(model + 76) + 116 * j
            mat, _, nv, vbase = struct.unpack_from('<4i', m.d, a)
            meshes.append((name, a, mat, nv, vbase0 + vbase, lodo, j))
    w.i(len(meshes))
    for name, a, mat, nv, vbase, lodo, j in meshes:
        texname = tex[skin[mat]]
        mpath, vmt = monk.material(texname, dirs)
        basetex = monk.vmt_value(vmt, 'basetexture')
        base_key = monk.vtf_png('materials/' + basetex + '.vtf', tex_key('materials/' + basetex + '.vtf'))
        w.s(name + '/' + texname); w.s(base_key)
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
        ids = np.array(tri, dtype=np.int32).reshape(-1, 3)
        xyz = v[:, 4:7][ids]
        align = (np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * v[:, 7:10][ids].mean(axis=1)).sum(axis=1)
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
            q8 = [int(round(float(bw[r, q]) * 255)) if q < nb else 0 for q in range(3)]
            q8[0] += 255 - sum(q8) if nb else 0
            w.B(*bs, *q8)
        w.i(ids.size); w.raw(ids.astype('<i4').tobytes())
        w.i(0)
    data = w.bytes()
    (OUT / 'Faces').mkdir(parents=True, exist_ok=True)
    (OUT / 'Faces' / (key + 'Face.bytes')).write_bytes(data)
    print(key, 'face', len(data) // 1024, 'KB', [mm[0] for mm in meshes])


def parse_scripts():
    texts = []
    for d in (HL2 / 'hl2' / 'scripts', HL2 / 'episodic' / 'scripts', HL2 / 'ep2' / 'scripts'):
        if d.exists():
            for f in sorted(d.glob('*.txt')):
                texts.append(f.read_text('latin1'))
    for name in ('scripts/npc_sounds_zombine.txt',):
        data = get(name)
        if data is None: raise FileNotFoundError(name)
        texts.append(data.decode('latin1'))
    tok = re.compile(r'"([^"]*)"|([{}])|(//[^\n]*)|([^\s{}"]+)')
    db = {}
    for t in texts:
        stack, key, pending = [], None, None
        for mt in tok.finditer(t):
            s, br, cm, bare = mt.groups()
            if cm: continue
            if br == '{':
                stack.append(pending if pending is not None else '')
                if len(stack) == 1: db.setdefault(pending, {'wave': []}); key = pending
                pending = None; continue
            if br == '}':
                stack.pop(); pending = None; continue
            val = s if s is not None else bare
            if pending is None:
                pending = val
            else:
                if key is not None and len(stack) >= 1:
                    if pending.lower() == 'wave': db[key]['wave'].append(val)
                    else: db[key][pending.lower()] = val
                pending = None
    return db


SNDLVL = {'SNDLVL_NONE': 0, 'SNDLVL_IDLE': 60, 'SNDLVL_TALKING': 60, 'SNDLVL_STATIC': 66, 'SNDLVL_NORM': 75,
          'SNDLVL_GUNFIRE': 140, 'SNDLVL_STATIC': 66}
PITCH = {'PITCH_NORM': 100, 'PITCH_LOW': 95, 'PITCH_HIGH': 120}


def level(s):
    s = s.strip()
    if s in SNDLVL: return SNDLVL[s]
    m = re.match(r'SNDLVL_(\d+)', s, re.I)
    return int(m[1]) if m else float(s)


def rng(s, table):
    a = [x.strip() for x in s.split(',')]
    v = [table.get(x.upper(), None) if not re.match(r'^[\d.]+$', x) else float(x) for x in a]
    v = [100 if x is None else x for x in v]
    return (v[0], v[-1])


def convert(src_bytes, dst):
    loop = b'cue ' in src_bytes or b'smpl' in src_bytes
    tmp = Path(tempfile.gettempdir()) / 'gphys-port' / 'zombie' / 'src.wav'
    tmp.write_bytes(src_bytes)
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', str(tmp), '-acodec', 'pcm_s16le', str(dst)], check=True)
    return loop


def bake_audio():
    db = parse_scripts()
    lines = []
    for name in SOUNDS:
        e = db.get(name)
        if e is None:
            raise KeyError(name)
        waves = []
        loops = False
        for wv in e['wave']:
            rel = wv.lstrip('*#@)^<>(}$!?').replace('\\', '/').lower()
            data = get('sound/' + rel)
            if data is None:
                raise FileNotFoundError(rel)
            dst = AUDIO / rel
            dst.parent.mkdir(parents=True, exist_ok=True)
            loops |= convert(data, dst)
            waves.append(rel)
        chan = e.get('channel', 'CHAN_AUTO')
        vol = rng(e.get('volume', '1'), {'VOL_NORM': 1.0})
        pit = rng(e.get('pitch', 'PITCH_NORM'), PITCH)
        lvl = level(e.get('soundlevel', 'SNDLVL_NORM'))
        lines.append('|'.join([name, chan, f'{vol[0]:g}', f'{vol[1]:g}', f'{pit[0]:g}', f'{pit[1]:g}', f'{lvl:g}', '1' if loops else '0', ','.join(waves)]))
        print(name, chan, vol, pit, lvl, 'loop' if loops else '', waves)
    (OUT / 'ZombieSounds.bytes').write_text('\n'.join(lines), 'utf8')


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    monk.TEX = TEX
    monk.tex_key = tex_key
    what = sys.argv[1:] or ['models', 'audio']
    if 'models' in what:
        for key, path in MODELS.items():
            bake_library(key, path)
            bake_face(key, path)
    if 'audio' in what:
        bake_audio()


if __name__ == '__main__':
    main()
