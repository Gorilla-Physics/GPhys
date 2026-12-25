"""Bakes Garry's Mod's default player model (models/player/kleiner.mdl) and its main animations for the Unity project.
Dev-time only. Writes <out>/kleiner.json for HL2ModelImporter plus <out>/Materials and <out>/Animations to drop into the bundle folder.
usage: python -I bake_player_model.py <out> [path to GarrysMod]"""
import sys, os, site
sys.path[:0] = [site.getusersitepackages(), os.path.dirname(os.path.abspath(__file__))]
import io, json, re, struct, uuid
from pathlib import Path
import numpy as np
from PIL import Image
from srctools.vpk import VPK
from srctools.vtf import VTF
import srcmdl

OUT = Path(sys.argv[1])
GMOD = Path(sys.argv[2] if len(sys.argv) > 2 else r'C:\Program Files (x86)\Steam\steamapps\common\GarrysMod')
NPC, NAME, MDL = 'GModPlayer', 'kleiner', 'models/player/kleiner.mdl'
HU = .019
M = np.array([[0, -1, 0], [0, 0, 1], [1, 0, 0]], float)
packs = [VPK(GMOD / p) for p in ('garrysmod/garrysmod_dir.vpk', 'sourceengine/hl2_textures_dir.vpk', 'sourceengine/hl2_misc_dir.vpk')]


def get(path):
    path = path.replace('\\', '/').lower().replace('//', '/')
    return next((v[path].read() for v in packs if path in v), None)


srcmdl.get = get
CLIPS = ['idle_all_01', 'walk_all', 'run_all_01', 'cidle_all', 'cwalk_all', 'jump_slam', 'swim_idle_all', 'swimming_all'] + \
        [f'{a}_{h}' for h in ('pistol', 'revolver', 'smg1', 'ar2', 'shotgun', 'rpg', 'physgun', 'crossbow', 'grenade', 'melee') for a in ('idle', 'run')]


def qmat(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def matq(m):
    k = np.array([[m[0, 0] - m[1, 1] - m[2, 2], 0, 0, 0], [m[0, 1] + m[1, 0], m[1, 1] - m[0, 0] - m[2, 2], 0, 0],
                  [m[0, 2] + m[2, 0], m[1, 2] + m[2, 1], m[2, 2] - m[0, 0] - m[1, 1], 0],
                  [m[2, 1] - m[1, 2], m[0, 2] - m[2, 0], m[1, 0] - m[0, 1], np.trace(m)]]) / 3
    return np.linalg.eigh(k)[1][:, -1]


fl = lambda a: [round(float(x), 7) for x in a]
P = lambda p: fl(M @ np.asarray(p, float) * HU)
D = lambda n: fl(M @ np.asarray(n, float))
Q = lambda q: fl(srcmdl.u_quat(q))       # the same basis change as M, on a quaternion
R = lambda m: fl(matq(M @ m @ M.T))
cs = lambda d, o: d[o:d.index(b'\0', o)].decode('latin1')

d = get(MDL)
s = srcmdl.Mdl(MDL)
nb, ob = struct.unpack_from('<2i', d, 156)
bones, world = [], []
for i, b in enumerate(s.bones):
    p2b = np.array(struct.unpack_from('<12f', d, ob + i * 216 + 96)).reshape(3, 4)
    rot, pos = p2b[:, :3].T, -p2b[:, :3].T @ p2b[:, 3]
    world.append((rot, pos))
    par = b['parent']
    lr, lp = (rot, pos) if par < 0 else (world[par][0].T @ rot, world[par][0].T @ (pos - world[par][1]))
    bones.append(dict(name=b['name'], parent=par, pos=P(lp), rot=R(lr), bindPos=P(pos), bindRot=R(rot)))

atts = []
na, oa = struct.unpack_from('<2i', d, 240)
for i in range(na):
    o = oa + i * 92
    m = np.array(struct.unpack_from('<12f', d, o + 12)).reshape(3, 4)
    atts.append(dict(name=cs(d, o + struct.unpack_from('<i', d, o)[0]), bone=struct.unpack_from('<i', d, o + 8)[0], pos=P(m[:, 3]), rot=R(m[:, :3])))
hits = []
o = struct.unpack_from('<i', d, 176)[0]
nh, oh = struct.unpack_from('<2i', d, o + 4)
for i in range(nh):
    b = o + oh + i * 68
    bone, group = struct.unpack_from('<2i', d, b)
    lo, hi = np.array(struct.unpack_from('<3f', d, b + 8)), np.array(struct.unpack_from('<3f', d, b + 20))
    hits.append(dict(bone=bone, group=group, center=P((lo + hi) / 2), size=fl(abs(M @ (hi - lo)) * HU)))

vvd, vtx = get(MDL[:-4] + '.vvd'), get(MDL[:-4] + '.dx90.vtx')
nlod = struct.unpack_from('<i', vvd, 16)[0]
nfix, ofix, overt = struct.unpack_from('<3i', vvd, 48)
raw = [struct.unpack_from('<3f3bB3f3f2f', vvd, overt + i * 48) for i in range(nlod)]
if nfix:
    raw = [v for f in range(nfix) for lod, src, cnt in [struct.unpack_from('<3i', vvd, ofix + f * 12)] for v in raw[src:src + cnt]]
nt, ot = struct.unpack_from('<2i', d, 204)
tex = [cs(d, ot + i * 64 + struct.unpack_from('<i', d, ot + i * 64)[0]).lower() for i in range(nt)]
verts, vmap, subs, eyes = [], {}, {}, {}
nbp, obp = struct.unpack_from('<2i', d, 232)
obv = struct.unpack_from('<i', vtx, 32)[0]
for bp in range(nbp):
    bpo, vbp = obp + bp * 16, obv + bp * 8
    nmod, modi = struct.unpack_from('<i', d, bpo + 4)[0], struct.unpack_from('<i', d, bpo + 12)[0]
    vmo = struct.unpack_from('<i', vtx, vbp + 4)[0]
    for mi in range(nmod):
        mo, vm = bpo + modi + mi * 148, vbp + vmo + mi * 8
        nmesh, meshi, _, verti = struct.unpack_from('<4i', d, mo + 72)
        neye, oeye = struct.unpack_from('<2i', d, mo + 100)
        balls = []
        for e in range(neye):
            eo = mo + oeye + e * 172
            bone = struct.unpack_from('<i', d, eo + 4)[0]
            f = struct.unpack_from('<10f', d, eo + 8)
            org, up = np.array(f[:3]), np.array(f[5:8])
            fwd = np.array(struct.unpack_from('<3f', d, eo + 40))
            br, bp_ = world[bone]
            balls.append(dict(org=br @ org + bp_, up=br @ up, fwd=br @ fwd, radius=f[4], iris=struct.unpack_from('<f', d, eo + 60)[0]))
        vlod = vm + struct.unpack_from('<i', vtx, vm + 4)[0]
        mesho = struct.unpack_from('<i', vtx, vlod + 4)[0]
        for me in range(nmesh):
            mat, _, _, mvo = struct.unpack_from('<4i', d, mo + meshi + me * 116)
            kind, ball = struct.unpack_from('<2i', d, mo + meshi + me * 116 + 24)
            if kind == 1: eyes[mat] = balls[ball]
            vme = vlod + mesho + me * 9
            nsg, sgo = struct.unpack_from('<2i', vtx, vme)
            for sg in range(nsg):
                so = vme + sgo + sg * 25
                nv, vo, ni, io_ = struct.unpack_from('<4i', vtx, so)
                loc = []
                for k in range(nv):
                    gi = (mat, verti // 48 + mvo + struct.unpack_from('<H', vtx, so + vo + k * 9 + 4)[0])
                    if gi not in vmap:
                        vmap[gi] = len(verts)
                        verts.append((gi[0], raw[gi[1]]))
                    loc.append(vmap[gi])
                idx = [loc[j] for j in struct.unpack_from(f'<{ni}H', vtx, so + io_)]
                out = subs.setdefault(mat, [])
                for k in range(0, ni, 3): out += idx[k:k + 3]
print('eyes', {tex[k]: (fl(v['org']), fl(v['fwd']), round(v['radius'], 3), round(v['iris'], 3)) for k, v in eyes.items()})
pos, nrm, uv, bwW, bwI = [], [], [], [], []
for mat, v in verts:
    w, bi, n, p, nn, t = v[0:3], v[3:6], v[6], v[7:10], v[10:13], v[13:15]
    if mat in eyes:
        # source projects the iris onto the eyeball every frame. looking straight ahead, that's just a flat map.
        e = eyes[mat]
        off = np.array(p) - e['org']
        t = (.5 - off @ np.cross(e['fwd'], e['up']) * -1 / (2.4 * e['radius']), .5 - off @ e['up'] / (2.4 * e['radius']))
    pos += P(p); nrm += D(nn); uv += [t[0], 1 - t[1]]
    bwW += [float(w[k]) if k < n else 0. for k in range(3)] + [0.]
    bwI += [int(bi[k]) if k < n else 0 for k in range(3)] + [0]

# the lenses are a purely additive glint. as an opaque body material they'd just be sunglasses.
for i in [i for i in subs if '$additive' in (get(f'materials/models/kleiner/{tex[i]}.vmt') or b'').decode('latin1').lower()]: del subs[i]

mdir = OUT / 'Materials'; adir = OUT / 'Animations'
mdir.mkdir(parents=True, exist_ok=True); adir.mkdir(exist_ok=True)
def image(path):
    data = get('materials/' + path + '.vtf')
    v = VTF.read(io.BytesIO(data)); v.load()
    return v.get().to_PIL()
mats = []
for i in sorted(subs):
    t = tex[i]
    vmt = (get(f'materials/models/kleiner/{t}.vmt') or get(f'materials/models/humans/male/{t}.vmt')).decode('latin1')
    vmt = re.sub(r'//.*', '', vmt).lower()
    val = lambda k, dv='': (re.search(r'"?\$' + k + r'"?\s+(?:"([^"]*)"|(\S+))', vmt) or [0, dv, None])[1] or dv
    base = val('basetexture').replace('\\', '/')
    bump = val('bumpmap').replace('\\', '/')
    im = image(base)
    if i in eyes:
        e, n = eyes[i], 256
        iris = image(val('iris').replace('\\', '/')).convert('RGBA')
        size = max(8, round(n * abs(e['iris']) / (2.4 * e['radius'])))
        white = im.convert('RGB').resize((n, n))
        iris = iris.resize((size, size), Image.LANCZOS)
        im = white.copy(); im.paste(iris.convert('RGB'), ((n - size) // 2,) * 2, iris.getchannel('A'))
    im.convert('RGBA' if 'translucent' in vmt else 'RGB').save(mdir / f'{NAME}_{t}.png')
    if bump: image(bump).convert('RGB').save(mdir / f'{NAME}_{t}_normal.png')
    mats.append(dict(name=t, base=f'{NAME}_{t}', bump=f'{NAME}_{t}_normal' if bump else '', phongboost=float(val('phongboost', '0' if '$phong"' not in vmt else '1')),
                     phongexponent=float(val('phongexponent', '5')), fresnel=[float(x) for x in re.findall(r'[\d.]+', val('phongfresnelranges', '[0 .5 1]'))],
                     halflambert=True, translucent='translucent' in vmt))

# ---- clips. animated bones come from m_anm by name, exactly like source's virtual models.
a = srcmdl.Mdl('models/m_anm.mdl')
at = {b['name']: i for i, b in enumerate(a.bones)}
paths = []
for i, b in enumerate(bones):
    paths.append(b['name'] if b['parent'] < 0 else paths[b['parent']] + '/' + b['name'])
seqs = []
g = lambda x: repr(round(float(x), 6))
def curve(rows, keys, dt):
    out = []
    n = len(rows)
    for i, v in enumerate(rows):
        l, r = rows[max(0, i - 1)], rows[min(n - 1, i + 1)]
        span = max(1, min(n - 1, i + 1) - max(0, i - 1)) * dt
        vec = lambda f: '{' + ', '.join(f'{k}: {f(j)}' for j, k in enumerate(keys)) + '}'
        slope = vec(lambda j: g((r[j] - l[j]) / span)); third = vec(lambda j: '0.33333334')
        out.append(f'      - serializedVersion: 3\n        time: {g(i * dt)}\n        value: {vec(lambda j: g(v[j]))}\n        inSlope: {slope}\n        outSlope: {slope}\n'
                   f'        tangentMode: 0\n        weightedMode: 0\n        inWeight: {third}\n        outWeight: {third}\n')
    return ''.join(out)
for label in CLIPS:
    sq = next((q for q in a.seqs if q['name'] == label), None)
    if not sq: print('no sequence', label); continue
    gx, gy = sq['groupsize']
    def cell(axis, count):
        p = sq['paramindex'][axis]
        if p < 0 or count == 1: return 0
        keys = sq['posekeys'][axis] if sq['posekeys'] else np.linspace(sq['paramstart'][axis], sq['paramend'][axis], count)
        want = 1. if a.pose_params[p]['name'] == 'move_x' else 0.
        return int(np.argmin([abs(k - want) for k in keys[:count]]))
    ix, iy = cell(0, gx), cell(1, gy)
    ai = sq['anims'][iy][ix]
    an = a.anims[ai]
    n, dt = an['numframes'], 1 / an['fps']
    rot, tr = [[] for _ in bones], [[] for _ in bones]
    for f in range(n):
        pose, _ = a.frame(ai, f)
        for i, b in enumerate(bones):
            j = at.get(b['name'])
            if j is None: rot[i].append(b['rot']); tr[i].append(b['pos']); continue
            p_, q_ = pose[j]
            q_ = Q(q_)
            if rot[i] and np.dot(q_, rot[i][-1]) < 0: q_ = [-x for x in q_]
            rot[i].append(q_); tr[i].append(P(p_) if b['parent'] < 0 or j < 0 else P(p_))
    if n == 1:
        for l in rot + tr: l.append(l[0])
        n = 2
    clip = f'{NAME}_{label}'
    loop = sq['flags'] & 1
    y = [f'%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!74 &7400000\nAnimationClip:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n'
         f'  m_PrefabAsset: {{fileID: 0}}\n  m_Name: {clip}\n  serializedVersion: 7\n  m_Legacy: 0\n  m_Compressed: 0\n  m_UseHighQualityCurve: 1\n  m_RotationCurves:\n']
    def block(rows, keys):
        for i in range(len(bones)):
            r = rows[i] if any(np.abs(np.array(v) - rows[i][0]).max() > 1e-5 for v in rows[i]) else [rows[i][0], rows[i][0]]
            step = dt if len(r) == n else (n - 1) * dt
            y.append(f'  - curve:\n      serializedVersion: 2\n      m_Curve:\n{curve(r, keys, step)}      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    path: {paths[i]}\n')
    block(rot, 'xyzw')
    y.append('  m_CompressedRotationCurves: []\n  m_EulerCurves: []\n  m_PositionCurves:\n')
    block(tr, 'xyz')
    y.append(f'  m_ScaleCurves: []\n  m_FloatCurves: []\n  m_PPtrCurves: []\n  m_SampleRate: {round(an["fps"])}\n  m_WrapMode: 0\n  m_Bounds:\n    m_Center: {{x: 0, y: 0, z: 0}}\n    m_Extent: {{x: 0, y: 0, z: 0}}\n'
             '  m_ClipBindingConstant:\n    genericBindings: []\n    pptrCurveMapping: []\n  m_AnimationClipSettings:\n    serializedVersion: 2\n    m_AdditiveReferencePoseClip: {fileID: 0}\n'
             f'    m_AdditiveReferencePoseTime: 0\n    m_StartTime: 0\n    m_StopTime: {g((n - 1) * dt)}\n    m_LoopTime: {int(bool(loop))}\n    m_KeepOriginalPositionY: 1\n  m_EditorCurves: []\n'
             '  m_EulerEditorCurves: []\n  m_HasGenericRootTransform: 0\n  m_HasMotionFloatCurves: 0\n  m_Events: []\n')
    (adir / f'{clip}.anim').write_text(''.join(y), encoding='utf8', newline='\n')
    (adir / f'{clip}.anim.meta').write_text(f'fileFormatVersion: 2\nguid: {uuid.uuid5(uuid.NAMESPACE_URL, "gphys/anim/" + NPC + "/" + clip).hex}\nNativeFormatImporter:\n  externalObjects: {{}}\n'
                                            '  mainObjectFileID: 7400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n', newline='\n')
    seqs.append(dict(label=label, act=sq['activity'], weight=sq['actweight'], loop=bool(loop)))
json.dump(dict(name=NAME, bones=bones, attachments=atts, hitboxes=hits, pos=pos, nrm=nrm, uv=uv, bwW=bwW, bwIdx=bwI, subs=[dict(material=tex[i], tris=subs[i]) for i in sorted(subs)],
               materials=mats, sequences=seqs), open(OUT / f'{NAME}.json', 'w'))
print(len(verts), 'verts', len(bones), 'bones', len(seqs), 'clips', [(m['name'], m['bump'] != '', m['phongboost']) for m in mats], 'missing from m_anm', [b['name'] for b in bones if b['name'] not in at][:20])
