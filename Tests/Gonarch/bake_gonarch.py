"""Black Mesa's Gonarch out of Lawrence's XEN NPC addon (workshop 1934774464).

python bake_gonarch.py <output folder>   (writes the layout of NPCs/Gonarch)
"""
import io, re, struct, subprocess, sys, wave
from pathlib import Path
import numpy as np
from PIL import Image
from srctools.vtf import VTF

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE.parents[1] / '.claude/skills/gmod-npc-port/scripts'), str(HERE.parents[1] / 'Tools/GModPlayer')]
import gma, srcmdl
from srcmdl import u_quat, u_vec

HU = .019
ADDON = '1934774464'
BODY = 'models/xenians/gonarch.mdl'
SKIN = 'materials/models/xenians/gonarch/'
GIBS = ('ball_gib_01', 'ball_gib_02', 'ball_gib_03', 'carapace_gib_01', 'leg_gib_01', 'leg_gib_02', 'leg_gib_05')
SOUNDS = {f'sound/npc/gonarch/gon_{n}.wav': f'gonarch_{n}' for n in (
    [f'attack{i}' for i in range(1, 6)] + [f'birth{i}' for i in range(1, 4)] + [f'breath{i}' for i in range(1, 5)] +
    [f'chat{i}' for i in range(1, 10)] + [f'moan{i}' for i in range(1, 7)] + [f'pain{i}' for i in range(1, 9)] +
    [f'step{i}' for i in range(1, 7)] + [f'roar_hiss{i}' for i in range(1, 4)] +
    'death explode fumer impact1 mortar1 roar_sing1 screech1 swish1 thump1 growl1 spit1 roar1'.split())}
SOUNDS['sound/npc/gonarch/explode3.wav'] = 'gonarch_bomb_explode'
SOUNDS['sound/vj_acid/acid_splat.wav'] = 'gonarch_acid_splat'
SOUNDS['sound/vj_acid/acid_idle1.wav'] = 'gonarch_acid_idle'
MUSIC = 'sound/npc/gonarch/xen-gl3.wav'

srcmdl._packs = [gma.Pack(ADDON)] + srcmdl.packs()
get = srcmdl.get


class W:
    def __init__(self): self.b = io.BytesIO()
    def i(self, *v): self.b.write(struct.pack(f'<{len(v)}i', *v))
    def f(self, *v): self.b.write(struct.pack(f'<{len(v)}f', *v))
    def h(self, *v): self.b.write(struct.pack(f'<{len(v)}h', *v))
    def B(self, *v): self.b.write(struct.pack(f'<{len(v)}B', *v))
    def raw(self, d): self.b.write(d)
    def s(self, t):
        e = t.encode('utf8'); self.i(len(e)); self.raw(e)
    def bytes(self): return self.b.getvalue()


def mesh_data(m, path):
    """(material index, vertices, ids) per mesh; vertices are the raw 12-float vvd rows."""
    i = m.i
    vvd, vtx = get(path[:-4] + '.vvd'), get(path[:-4] + '.dx90.vtx')
    assert m.i(8) == struct.unpack_from('<i', vvd, 8)[0], path + ' checksum'
    raw = np.frombuffer(vvd, '<f4', struct.unpack_from('<i', vvd, 16)[0] * 12, struct.unpack_from('<i', vvd, 56)[0]).reshape(-1, 12)
    nfix = struct.unpack_from('<i', vvd, 48)[0]
    if nfix:
        fo = struct.unpack_from('<i', vvd, 52)[0]
        raw = np.concatenate([raw[s:s + c] for _, s, c in (struct.unpack_from('<3i', vvd, fo + 12 * k) for k in range(nfix))])
    skin = [struct.unpack_from('<h', m.d, i(228) + 2 * r)[0] for r in range(i(220))]
    out, vbody = [], struct.unpack_from('<i', vtx, 32)[0]
    for bodypart in range(i(232)):
        bp = i(236) + 16 * bodypart
        model, vb = bp + i(bp + 12), vbody + 8 * bodypart
        vm = vb + struct.unpack_from('<i', vtx, vb + 4)[0]
        lod = vm + struct.unpack_from('<i', vtx, vm + 4)[0]
        first = i(model + 84) // 48
        for j in range(i(model + 72)):
            a = model + i(model + 76) + 116 * j
            mat, _, nv, vbase = struct.unpack_from('<4i', m.d, a)
            mesh = lod + struct.unpack_from('<i', vtx, lod + 4)[0] + 9 * j
            tri = []
            for k in range(struct.unpack_from('<i', vtx, mesh)[0]):
                g = mesh + struct.unpack_from('<i', vtx, mesh + 4)[0] + 25 * k
                n, vo, ni, io_, ns, so = struct.unpack_from('<6i', vtx, g)
                ids = [struct.unpack_from('<H', vtx, g + vo + 9 * x + 4)[0] for x in range(n)]
                for h in range(ns):
                    count, start, _, _, _, flag = struct.unpack_from('<4ihB', vtx, g + so + 27 * h)
                    assert flag == 1 and count % 3 == 0
                    tri += [ids[x] for x in struct.unpack_from(f'<{count}H', vtx, g + io_ + 2 * start)]
            out.append((skin[mat], raw[first + vbase:first + vbase + nv], np.array(tri, np.int32).reshape(-1, 3)))
    return out


def bake_anims(out, m):
    w = W(); w.raw(b'GSAL'); w.i(2); w.i(len(m.bones))
    for b in m.bones:
        w.s(b['name']); w.i(b['parent']); w.f(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); w.i(b['flags'])
    w.i(len(m.pose_params))
    for p in m.pose_params:
        w.s(p['name']); w.f(p['start'], p['end'], p['loop'])
    w.i(len(m.attachments))
    for a in m.attachments:
        w.s(a['name']); w.i(a['bone']); w.f(*a['local'])
    w.i(len(m.ikchains))
    for c in m.ikchains:
        w.s(c['name']); w.i(len(c['links']), *c['links'])
    w.i(1)
    for b in m.bones: w.f(*b['posscale'], *b['rotscale'])
    blob = io.BytesIO()
    w.i(len(m.anims))
    for k, a in enumerate(m.anims):
        nf, sf = a['numframes'], a['sectionframes']
        w.s(a['name']); w.f(a['fps']); w.i(a['flags'], nf, sf, 0)
        sections = [(a['animblock'], a['animindex'], nf)]
        if sf:
            at = [a['offset'] + a['sectionindex'] + 8 * s for s in range(nf // sf + (2 if nf > sf else 1))]
            sections = [(m.i(o), m.i(o + 4), sf + 1) for o in at]
        w.i(len(sections))
        for block, index, frames in sections:
            d, o = m.anim_block(block, index, a)
            assert d is not None, a['name']
            st, en = srcmdl.chain_extent(d, o, frames)
            w.i(blob.tell()); blob.write(d[st:en])
            while blob.tell() % 4: blob.write(b'\0')
        w.i(len(a['movements']))
        for mv in a['movements']:
            w.i(mv['endframe'], mv['flags']); w.f(mv['v0'], mv['v1'], mv['angle'], *mv['vector'], *mv['position'])
        rules = m.ikrules(k)
        w.i(len(rules))
        for r in rules:
            w.i(r['type'], r['chain'], r['bone'], r['slot'])
            w.f(r['height'], r['radius'], r['floor'], r['start'], r['peak'], r['tail'], r['end'], r['contact'], r['drop'], r['top'])
    w.i(len(m.seqs))
    for k, s in enumerate(m.seqs):
        o = m.i(192) + 212 * k
        w.s(s['name']); w.s(s['activity']); w.i(s['actweight'], s['flags']); w.f(s['fadein'], s['fadeout'])
        gx, gy = s['groupsize']
        w.i(gx, gy, *s['paramindex'][:2]); w.f(*s['paramstart'], *s['paramend'])
        w.i(1 if s['posekeys'] else 0)
        if s['posekeys']: w.f(*[s['posekeys'][p][x] for p in range(2) for x in range(gx)])
        w.i(*[s['anims'][y][x] for y in range(gy) for x in range(gx)])
        w.f(*s['weights']); w.i(s['nextseq'] if s['nextseq'] > 0 else -1)
        w.i(len(s['events']))
        for e in s['events']:
            w.f(e['cycle']); w.i(e['event'], e['type']); w.s(e['options']); w.s(e['name'])
        w.i(len(s['autolayers']))
        for al in s['autolayers']:
            w.i(al['seq'], al['pose'], al['flags']); w.f(al['start'], al['peak'], al['tail'], al['end'])
        w.s(s['keyvalues'])
        n = m.i(o + 164); w.i(n)
        for l in range(n):
            q = o + m.i(o + 168) + 32 * l
            w.i(m.i(q)); w.f(m.f(q + 4), m.f(q + 8)); w.i(m.i(q + 12))
        w.i(m.i(o + 180)); w.f(*struct.unpack_from('<6f', m.d, o + 32))
    data = blob.getvalue(); w.i(len(data)); w.raw(data)
    (out / 'GonarchAnims.bytes').write_bytes(w.bytes())
    print('anims', len(m.anims), 'sequences', len(m.seqs), len(w.bytes()) // 1024, 'KB')


def material(name, dirs):
    for d in dirs:
        vmt = get(('materials/' + d + name + '.vmt').replace('\\', '/').lower())
        if vmt is not None: return vmt.decode('latin1')
    raise FileNotFoundError(name + ' ' + str(dirs))


def bake_model(out, path, key, file):
    m = srcmdl.Mdl(path); i = m.i
    tex = [m.s(i(208) + 64 * k + i(i(208) + 64 * k)) for k in range(i(204))]
    dirs = [m.s(i(i(216) + 4 * k)) for k in range(i(212))]
    w = W(); w.raw(b'GSMD'); w.i(1); w.s(key); w.i(0); w.i(len(m.bones))
    T = np.zeros((4, 4)); T[0, 1] = -HU; T[1, 2] = HU; T[2, 0] = HU; T[3, 3] = 1

    def bone(name, parent, pos, quat, P):
        w.s(name); w.i(parent); w.f(*[c * HU for c in u_vec(pos)], *u_quat(quat))
        w.f(*(T @ P @ np.linalg.inv(T))[:3, :].T.flatten()); w.i(0)
    for b in m.bones:
        P = np.eye(4); P[:3] = np.array(b['pose_to_bone']).reshape(3, 4)
        bone(b['name'], b['parent'], b['pos'], b['quat'], P)
    w.i(len(m.attachments))
    for a in m.attachments:
        L = np.eye(4); L[:3] = np.array(a['local']).reshape(3, 4); U = T @ L @ np.linalg.inv(T)
        w.s(a['name']); w.i(a['bone']); w.f(*U[:3, 3], *U[:3, :3].T.flatten())
    w.i(len(m.hitboxes))
    for h in m.hitboxes:
        a, b = np.array(u_vec(h['min'])) * HU, np.array(u_vec(h['max'])) * HU
        w.i(h['bone'], h['group']); w.f(*np.minimum(a, b), *np.maximum(a, b))
    w.i(0)
    meshes = mesh_data(m, path); w.i(len(meshes)); tris = 0
    for mat, v, ids in meshes:
        vmt = material(tex[mat], dirs)
        base = re.search(r'\$basetexture"?\s+"?([^"\r\n]+)', vmt, re.I)[1].strip().replace('\\', '/').lower()
        png = 'gonarch_' + re.sub(r'[^a-z0-9]+', '_', base.split('/')[-1])
        (out / 'Textures').mkdir(parents=True, exist_ok=True)
        image('materials/' + base + '.vtf').convert('RGB').save(out / 'Textures' / (png + '.png'))
        w.s(tex[mat]); w.s(png); w.i(0)
        xyz, nrm = v[:, 4:7][ids], v[:, 7:10][ids].mean(1)
        if np.median((np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * nrm).sum(1)) > 0: ids = ids[:, ::-1]
        w.i(len(v)); bi = v[:, 3:4].copy().view(np.uint8)
        for r, row in enumerate(v):
            w.f(*[c * HU for c in u_vec(row[4:7])]); w.h(*[int(round(max(-1, min(1, c)) * 32767)) for c in u_vec(row[7:10])])
            w.f(row[10], 1 - row[11]); n = bi[r, 3]
            q = [int(round(float(row[x]) * 255)) if x < n else 0 for x in range(3)]; q[0] += 255 - sum(q)
            w.B(*[int(bi[r, x]) if x < n else 0 for x in range(3)], *q)
        w.i(ids.size); w.raw(ids.astype('<i4').tobytes()); w.i(0); tris += len(ids)
    file = out / file; file.parent.mkdir(parents=True, exist_ok=True); file.write_bytes(w.bytes())
    print(key, 'bones', len(m.bones), 'meshes', len(meshes), 'tris', tris, sorted({t for t in tex}))
    return m


def bake_audio(out):
    (out / 'Audio').mkdir(parents=True, exist_ok=True)
    for src, name in SOUNDS.items():
        data = get(src)
        if data is None: raise FileNotFoundError(src)
        with wave.open(io.BytesIO(data)) as r:
            p, frames = r.getparams(), r.readframes(r.getnframes())
        if p.sampwidth == 1:
            frames = ((np.frombuffer(frames, np.uint8).astype(np.int16) - 128) * 256).astype('<i2').tobytes()
        else: assert p.sampwidth == 2, src
        with wave.open(str(out / 'Audio' / (name + '.wav')), 'wb') as o:
            o.setnchannels(p.nchannels); o.setsampwidth(2); o.setframerate(p.framerate); o.writeframes(frames)
    print('sounds', len(SOUNDS))


def image(path):
    return VTF.read(io.BytesIO(bytes(get(path)))).get().to_PIL()


def bake_music(out):
    """thirty megabytes of wav is a lot for one tune."""
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y', '-i', '-', '-c:a', 'libvorbis', '-q:a', '5', str(out / 'Audio/gonarch_music.ogg')],
                   input=bytes(get(MUSIC)), check=True)
    print('music', (out / 'Audio/gonarch_music.ogg').stat().st_size // 1024, 'KB')


def main():
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
    m = bake_model(out, BODY, 'gonarch', 'Faces/GonarchFace.bytes')
    bake_model(out, 'models/props_xen/gonarch_bomb.mdl', 'gonarch_bomb', 'Gibs/Gonarch_bomb.bytes')
    for g in GIBS: bake_model(out, f'models/gibs/gonarch/{g}.mdl', 'gonarch_' + g, f'Gibs/Gonarch_{g}.bytes')
    image(SKIN + 'gonarch_dmg1_d.vtf').convert('RGB').save(out / 'Textures/gonarch_gonarch_dmg1_d.png')
    for n in ('gonarch_n', 'gonarch_dmg1_n'):
        # source keeps green pointing down, unity wants it up.
        r, g, b, a = image(SKIN + n + '.vtf').convert('RGBA').resize((1024, 1024), Image.LANCZOS).split()
        a.save(out / 'Textures' / f'gonarch_{n[:-1]}mask.png')  # the alpha says where she shines
        Image.merge('RGB', (r, g.point(lambda v: 255 - v), b)).save(out / 'Textures' / f'gonarch_{n}.png')
    bake_anims(out, m); bake_audio(out); bake_music(out)
    (out / 'gonarch_icon.png').write_bytes(bytes(get('materials/entities/npc_vj_xen_gonarch.png')))


main()
