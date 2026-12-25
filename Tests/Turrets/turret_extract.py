# HL2 turret/camera .mdl -> neutral JSON + PNG + baked .anim clips (dev-time only, never shipped)
# floor_turret, ceiling_turret, ground_turret, combine_camera. HL2 (x,y,z) -> Unity (-y, z, x), HU = 0.019
# Run from the fixture project root: writes out/<npc>.json + out/<npc>/*.png and Assets/.../Animations/<npc>/*.anim
import io, json, math, os, re, struct, sys, uuid
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from srcmdl import Mdl, get, quat_mul
from srctools.vtf import VTF

U = os.path.abspath("Assets/BundledAssets/GPhys")
OUT = os.path.abspath("out")
HU = 0.019
M = np.array([[0, -1, 0], [0, 0, 1], [1, 0, 0]], float)

MODELS = {
    'FloorTurret': 'models/combine_turrets/floor_turret.mdl',
    'CeilingTurret': 'models/combine_turrets/ceiling_turret.mdl',
    'GroundTurret': 'models/combine_turrets/ground_turret.mdl',
    'CombineCamera': 'models/combine_camera/combine_camera.mdl',
}
EVENTS = {'AE_NPC_MUZZLEFLASH': 1024, 'AE_CL_PLAYSOUND': 1004}


def qmat(q):
    x, y, z, w = q
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                     [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                     [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])


def matq(m):
    t = m[0, 0]+m[1, 1]+m[2, 2]
    if t > 0:
        s = math.sqrt(t+1)*2; return ((m[2, 1]-m[1, 2])/s, (m[0, 2]-m[2, 0])/s, (m[1, 0]-m[0, 1])/s, s/4)
    if m[0, 0] > m[1, 1] and m[0, 0] > m[2, 2]:
        s = math.sqrt(1+m[0, 0]-m[1, 1]-m[2, 2])*2; return (s/4, (m[0, 1]+m[1, 0])/s, (m[0, 2]+m[2, 0])/s, (m[2, 1]-m[1, 2])/s)
    if m[1, 1] > m[2, 2]:
        s = math.sqrt(1+m[1, 1]-m[0, 0]-m[2, 2])*2; return ((m[0, 1]+m[1, 0])/s, s/4, (m[1, 2]+m[2, 1])/s, (m[0, 2]-m[2, 0])/s)
    s = math.sqrt(1+m[2, 2]-m[0, 0]-m[1, 1])*2; return ((m[0, 2]+m[2, 0])/s, (m[1, 2]+m[2, 1])/s, s/4, (m[1, 0]-m[0, 1])/s)


def cv_pos(p): return [float(x) for x in (M @ np.array(p, float))*HU]
def cv_rot(q): return [float(x) for x in matq(M @ qmat(q) @ M.T)]
def cv_dir(n): return [float(x) for x in M @ np.array(n, float)]
def mat34(d, o): return np.array(struct.unpack_from('<12f', d, o)).reshape(3, 4)


def vmt_params(text):
    out = {}
    for line in text.splitlines():
        line = line.split('//')[0]
        r = re.match(r'\s*"?(\$\w+)"?\s+"?([^"]*)"?', line)
        if r: out[r.group(1).lower()] = r.group(2).strip()
    return out


def vtf_image(path):
    data = get('materials/' + path.replace('\\', '/').lower() + '.vtf')
    if data is None: raise FileNotFoundError(path)
    v = VTF.read(io.BytesIO(data)); v.load()
    return v.get().to_PIL().convert('RGBA')


def materials(npc, m, d):
    nt, ot = struct.unpack_from('<2i', d, 204); ncd, ocd = struct.unpack_from('<2i', d, 212)
    texnames = [m.s(ot+i*64+m.i(ot+i*64)) for i in range(nt)]
    cds = [m.s(m.i(ocd+4*i)).replace('\\', '/') for i in range(ncd)]
    folder = os.path.join(OUT, npc); os.makedirs(folder, exist_ok=True)
    mats = []
    for t in texnames:
        vmt = next(get('materials/'+c+t+'.vmt') for c in cds if get('materials/'+c+t+'.vmt'))
        p = vmt_params(vmt.decode('latin1'))
        base = vtf_image(p['$basetexture'])
        name = t.lower()
        base.convert('RGB').save(os.path.join(folder, name+'.png'))
        entry = dict(name=t, base=name, bump='', mask='', emission='', phong=False,
                     phongboost=1.0, phongexponent=5.0, fresnel=[0, .5, 1], halflambert=False, translucent=False,
                     envmaptint=[float(x) for x in p.get('$envmaptint', '[0 0 0]').strip('[]').split()] if '$envmap' in p else [0, 0, 0],
                     selfillum='$selfillum' in p and p['$selfillum'] != '0')
        if '$envmapmask' in p:
            mk = vtf_image(p['$envmapmask']).convert('L')
            mk.save(os.path.join(folder, name+'_mask.png')); entry['mask'] = name+'_mask'
        elif p.get('$basealphaenvmapmask', '0') != '0':
            base.getchannel('A').save(os.path.join(folder, name+'_mask.png')); entry['mask'] = name+'_mask'
        if entry['selfillum']:
            a = np.asarray(base, float)
            glow = (a[:, :, :3] * (a[:, :, 3:4]/255.0)).astype(np.uint8)
            from PIL import Image
            Image.fromarray(glow, 'RGB').save(os.path.join(folder, name+'_selfillum.png')); entry['emission'] = name+'_selfillum'
        mats.append(entry)
    return texnames, mats


def geometry(mdl_path, m, d, texnames):
    vvd = get(mdl_path[:-4]+'.vvd'); vtx = get(mdl_path[:-4]+'.dx90.vtx')
    nlodv = struct.unpack_from('<8i', vvd, 16)
    nfix, ofix, overt, _ = struct.unpack_from('<4i', vvd, 48)
    raw = []
    for i in range(nlodv[0]):
        o = overt+i*48
        w = struct.unpack_from('<3f', vvd, o); bi = struct.unpack_from('<3b', vvd, o+12); n = vvd[o+15]
        raw.append((w, bi, n, struct.unpack_from('<3f', vvd, o+16), struct.unpack_from('<3f', vvd, o+28), struct.unpack_from('<2f', vvd, o+40)))
    if nfix:
        vs = []
        for f in range(nfix):
            lod, src, cnt = struct.unpack_from('<3i', vvd, ofix+f*12)
            if lod >= 0: vs.extend(raw[src:src+cnt])
        raw = vs
    _, obp_v = struct.unpack_from('<2i', vtx, 28)
    nbp, obp = struct.unpack_from('<2i', d, 232)
    verts, vmap, subs = [], {}, {}
    for bp in range(nbp):
        bpo = obp+bp*16; nmod, modi = m.i(bpo+4), m.i(bpo+12)
        vbp = obp_v+bp*8; _, vmo = struct.unpack_from('<2i', vtx, vbp)
        for mi in range(nmod):
            mo = bpo+modi+mi*148
            nmesh, meshi, _, verti = struct.unpack_from('<4i', d, mo+72)
            vmod = vbp+vmo+mi*8; _, lodo = struct.unpack_from('<2i', vtx, vmod)
            vlod = vmod+lodo; _, mesho = struct.unpack_from('<2i', vtx, vlod)
            for me in range(nmesh):
                mso = mo+meshi+me*116
                mat, _, _, mvo = struct.unpack_from('<4i', d, mso)
                vme = vlod+mesho+me*9; nsg, sgo = struct.unpack_from('<2i', vtx, vme)
                for sg in range(nsg):
                    so = vme+sgo+sg*25
                    nv, vo, ni, io_, _, _ = struct.unpack_from('<6i', vtx, so)
                    loc = []
                    for k in range(nv):
                        gi = verti//48+mvo+struct.unpack_from('<H', vtx, so+vo+k*9+4)[0]
                        if gi not in vmap: vmap[gi] = len(verts); verts.append(raw[gi])
                        loc.append(vmap[gi])
                    tri = subs.setdefault(mat, [])
                    tri += [loc[struct.unpack_from('<H', vtx, so+io_+k*2)[0]] for k in range(ni)]
    pos, nrm, uv, bwi, bww = [], [], [], [], []
    for w, bi, n, p, nn, t in verts:
        pos += cv_pos(p); nrm += cv_dir(nn); uv += [t[0], 1-t[1]]
        ids = [int(bi[k]) if k < n else 0 for k in range(4)]; ws = [float(w[k]) if k < n else 0.0 for k in range(4)]
        bwi += ids; bww += ws
    P = np.asarray(pos).reshape(-1, 3); Nn = np.asarray(nrm).reshape(-1, 3)
    out = []
    for mat in sorted(subs):
        idx = np.asarray(subs[mat]).reshape(-1, 3)
        a, b, c = P[idx.T]
        align = (np.cross(b-a, c-a)*Nn[idx].mean(axis=1)).sum(axis=1)
        if np.median(align) <= 0: raise ValueError('inverted faces on '+texnames[mat])
        out.append(dict(material=texnames[mat], tris=subs[mat]))
    return dict(pos=pos, nrm=nrm, uv=uv, bwIdx=bwi, bwW=bww, subs=out), len(verts)


def bone_paths(m, root):
    paths = []
    for b in m.bones:
        chain, x = [], b
        while True:
            chain.append(x['name'])
            if x['parent'] == -1: break
            x = m.bones[x['parent']]
        paths.append('/'.join(reversed(chain)))
    return paths


def f(x): return repr(float(round(x, 7)))
def vec(v, keys): return '{'+', '.join(f'{k}: {f(x)}' for k, x in zip(keys, v))+'}'
def key_yaml(t, v, sl, keys, ind):
    w = vec([0.33333334]*len(keys), keys)
    return (f"{ind}- serializedVersion: 3\n{ind}  time: {f(t)}\n{ind}  value: {vec(v,keys)}\n{ind}  inSlope: {vec(sl,keys)}\n{ind}  outSlope: {vec(sl,keys)}\n"
            f"{ind}  tangentMode: 0\n{ind}  weightedMode: 0\n{ind}  inWeight: {w}\n{ind}  outWeight: {w}\n")
def scalar_yaml(t, v, sl, ind):
    return (f"{ind}- serializedVersion: 3\n{ind}  time: {f(t)}\n{ind}  value: {f(v)}\n{ind}  inSlope: {f(sl)}\n{ind}  outSlope: {f(sl)}\n"
            f"{ind}  tangentMode: 0\n{ind}  weightedMode: 0\n{ind}  inWeight: 0.33333334\n{ind}  outWeight: 0.33333334\n")
def curves(samples, dt):
    n = len(samples); out = []
    for i, v in enumerate(samples):
        a = samples[i-1] if i > 0 else v; b = samples[i+1] if i < n-1 else v
        da = dt if i > 0 else 1; db = dt if i < n-1 else 1
        out.append((i*dt, v, [((b[k]-v[k])/db+(v[k]-a[k])/da)/2 if n > 1 else 0 for k in range(len(v))]))
    return out


def bake_clip(npc, m, paths, ai, clip, loop, evs):
    a = m.anims[ai]; fps = a['fps']; nf = a['numframes']; dt = 1/fps
    rot = [[] for _ in m.bones]; pos = [[] for _ in m.bones]
    for fr in range(nf):
        pose, _ = m.frame(ai, fr)
        for bi in range(len(m.bones)):
            q = cv_rot(pose[bi][1])
            if rot[bi] and sum(x*y for x, y in zip(q, rot[bi][-1])) < 0: q = [-x for x in q]
            rot[bi].append(q); pos[bi].append(cv_pos(pose[bi][0]))
    if nf == 1:
        for l in rot+pos: l.append(l[0])
        nf = 2
    stop = (nf-1)*dt
    s = [f"%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n--- !u!74 &7400000\nAnimationClip:\n  m_ObjectHideFlags: 0\n  m_CorrespondingSourceObject: {{fileID: 0}}\n  m_PrefabInstance: {{fileID: 0}}\n  m_PrefabAsset: {{fileID: 0}}\n  m_Name: {clip}\n  serializedVersion: 7\n  m_Legacy: 0\n  m_Compressed: 0\n  m_UseHighQualityCurve: 1\n  m_RotationCurves:\n"]
    for bi in range(len(m.bones)):
        s.append("  - curve:\n      serializedVersion: 2\n      m_Curve:\n")
        for t, v, sl in curves(rot[bi], dt): s.append(key_yaml(t, v, sl, 'xyzw', '      '))
        s.append(f"      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    path: {paths[bi]}\n")
    s.append("  m_CompressedRotationCurves: []\n  m_EulerCurves: []\n  m_PositionCurves:\n")
    for bi in range(len(m.bones)):
        s.append("  - curve:\n      serializedVersion: 2\n      m_Curve:\n")
        for t, v, sl in curves(pos[bi], dt): s.append(key_yaml(t, v, sl, 'xyz', '      '))
        s.append(f"      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    path: {paths[bi]}\n")
    s.append(f"  m_ScaleCurves: []\n  m_FloatCurves: []\n  m_PPtrCurves: []\n  m_SampleRate: {int(fps)}\n  m_WrapMode: 0\n  m_Bounds:\n    m_Center: {{x: 0, y: 0, z: 0}}\n    m_Extent: {{x: 0, y: 0, z: 0}}\n"
             "  m_ClipBindingConstant:\n    genericBindings: []\n    pptrCurveMapping: []\n"
             f"  m_AnimationClipSettings:\n    serializedVersion: 2\n    m_AdditiveReferencePoseClip: {{fileID: 0}}\n    m_AdditiveReferencePoseTime: 0\n    m_StartTime: 0\n    m_StopTime: {f(stop)}\n    m_OrientationOffsetY: 0\n    m_Level: 0\n    m_CycleOffset: 0\n    m_HasAdditiveReferencePose: 0\n    m_LoopTime: {1 if loop else 0}\n    m_LoopBlend: 0\n    m_LoopBlendOrientation: 0\n    m_LoopBlendPositionY: 0\n    m_LoopBlendPositionXZ: 0\n    m_KeepOriginalOrientation: 0\n    m_KeepOriginalPositionY: 1\n    m_KeepOriginalPositionXZ: 0\n    m_HeightFromFeet: 0\n    m_Mirror: 0\n")
    s.append("  m_EditorCurves:\n")
    def ed(samples, comps, attr, path):
        for k, c in enumerate(comps):
            s.append("  - serializedVersion: 2\n    curve:\n      serializedVersion: 2\n      m_Curve:\n")
            for t, v, sl in curves([(v[k],) for v in samples], dt): s.append(scalar_yaml(t, v[0], sl[0], '      '))
            s.append(f"      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    attribute: {attr}.{c}\n    path: {path}\n    classID: 4\n    script: {{fileID: 0}}\n    flags: 0\n")
    for bi in range(len(m.bones)):
        ed(rot[bi], 'xyzw', 'm_LocalRotation', paths[bi]); ed(pos[bi], 'xyz', 'm_LocalPosition', paths[bi])
    s.append("  m_EulerEditorCurves: []\n  m_HasGenericRootTransform: 0\n  m_HasMotionFloatCurves: 0\n")
    if evs:
        s.append("  m_Events:\n")
        for e in evs:
            s.append(f"  - time: {f(e['cycle']*stop)}\n    functionName: HandleAnimEvent\n    data: {e['options']}\n    objectReferenceParameter: {{fileID: 0}}\n    floatParameter: 0\n    intParameter: {e['id']}\n    messageOptions: 1\n")
    else:
        s.append("  m_Events: []\n")
    dd = os.path.join(U, 'Animations', npc); os.makedirs(dd, exist_ok=True)
    p = os.path.join(dd, clip+'.anim'); open(p, 'w', encoding='utf8', newline='\n').write(''.join(s))
    g = uuid.uuid5(uuid.NAMESPACE_URL, f'gphys/anim/{npc}/{clip}').hex
    open(p+'.meta', 'w', newline='\n').write(f"fileFormatVersion: 2\nguid: {g}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 7400000\n  userData: \n  assetBundleName: gphys\n  assetBundleVariant: \n")
    return dict(clip=clip, fps=fps, frames=a['numframes'], length=stop)


def main():
    os.makedirs(OUT, exist_ok=True)
    for npc, path in MODELS.items():
        m = Mdl(path); d = m.d
        root = os.path.basename(path)[:-4]
        bones = []
        for b in m.bones:
            p2b = np.array(b['pose_to_bone']).reshape(3, 4)
            R = p2b[:, :3]; t = p2b[:, 3]
            bones.append(dict(name=b['name'], parent=b['parent'], pos=cv_pos(b['pos']), rot=cv_rot(b['quat']),
                              bindPos=cv_pos(-R.T @ t), bindRot=cv_rot(matq(R.T))))
        atts = []
        for a in m.attachments:
            mt = np.array(a['local']).reshape(3, 4)
            atts.append(dict(name=a['name'], bone=a['bone'], pos=cv_pos(mt[:, 3]), rot=cv_rot(matq(mt[:, :3]))))
        hbs = [dict(bone=h['bone'], group=h['group'], center=cv_pos((np.array(h['min'])+np.array(h['max']))/2),
                    size=[float(x) for x in np.abs(M @ (np.array(h['max'])-np.array(h['min'])))*HU]) for h in m.hitboxes]
        texnames, mats = materials(npc, m, d)
        mesh, nverts = geometry(path, m, d, texnames)
        paths = bone_paths(m, root)
        seqs = []
        for s in m.seqs:
            evs = [dict(name=e['name'], id=EVENTS.get(e['name'], e['event']), cycle=e['cycle'], options=e['options']) for e in s['events']]
            entry = dict(label=s['name'], act=s['activity'], loop=bool(s['flags'] & 1), delta=bool(s['flags'] & 4),
                         autoplay=bool(s['flags'] & 8), events=evs, param=s['paramindex'][0], paramstart=s['paramstart'][0],
                         paramend=s['paramend'][0], grid=s['anims'][0])
            if s['groupsize'] == (1, 1) and not entry['delta']:
                entry.update(bake_clip(npc, m, paths, s['anims'][0][0], root+'_'+s['name'], entry['loop'], evs))
            seqs.append(entry)
        deltas = {}
        for s in seqs:
            if not s['delta']: continue
            for ai in s['grid']:
                pose, _ = m.frame(ai, 0)
                deltas[m.anims[ai]['name']] = [dict(bone=bi, rot=cv_rot(q), pos=cv_pos(p)) for bi, (p, q) in enumerate(pose)
                                                 if abs(q[3]) < 0.999999 or any(abs(x) > 1e-5 for x in p)]
        poses = [dict(name=p['name'], start=p['start'], end=p['end'], loop=p['loop']) for p in m.pose_params]
        json.dump(dict(name=root, bones=bones, attachments=atts, hitboxes=hbs, materials=mats, sequences=seqs, poses=poses,
                       deltas=[dict(anim=k, bones=v) for k, v in deltas.items()], eye=cv_pos(m.eye_position),
                       hullMin=cv_pos(m.hull[0]), hullMax=cv_pos(m.hull[1]), **mesh),
                  open(os.path.join(OUT, npc+'.json'), 'w'))
        print(npc, 'verts', nverts, 'bones', len(bones), 'seqs', len(seqs), 'subs', [(x['material'], len(x['tris'])//3) for x in mesh['subs']])


GIBS = ['models/combine_turrets/floor_turret_gib%d.mdl' % i for i in range(1, 6)] + ['models/gibs/metal_gib%d.mdl' % i for i in range(1, 6)]
SOUNDS = {
    'FloorTurret': ['npc/turret_floor/detonate.wav', 'npc/roller/code2.wav', 'weapons/shotgun/shotgun_empty.wav']
                   + ['ambient/energy/newspark%02d.wav' % i for i in range(1, 12)],
    'CombineCamera': ['npc/roller/remote_yes.wav'],
}
FFMPEG = r'C:\OctoPrint\ffmpeg.exe'


def gibs():
    folder = os.path.join(U, 'Models', 'HL2Props', 'Gibs'); os.makedirs(folder, exist_ok=True)
    textures = {}
    for path in GIBS:
        m = Mdl(path); d = m.d
        nt, ot = struct.unpack_from('<2i', d, 204); ncd, ocd = struct.unpack_from('<2i', d, 212)
        texnames = [m.s(ot+i*64+m.i(ot+i*64)) for i in range(nt)]
        cds = [m.s(m.i(ocd+4*i)).replace('\\', '/') for i in range(ncd)]
        mesh, _ = geometry(path, m, d, texnames)
        name = os.path.basename(path)[:-4]
        P = np.asarray(mesh['pos']).reshape(-1, 3)/HU; N = np.asarray(mesh['nrm']).reshape(-1, 3); T = np.asarray(mesh['uv']).reshape(-1, 2)
        o = [f"# {path} (Half-Life 2), Source units; import at globalScale 0.019", f"mtllib {name}.mtl"]
        o += [f"v {-p[0]:.5f} {p[1]:.5f} {p[2]:.5f}" for p in P]
        o += [f"vt {t[0]:.5f} {t[1]:.5f}" for t in T]
        o += [f"vn {-n[0]:.5f} {n[1]:.5f} {n[2]:.5f}" for n in N]
        mtl = []
        for sub in mesh['subs']:
            mat = sub['material'].lower()
            o.append(f"usemtl {mat}"); mtl.append(f"newmtl {mat}\nKd 1 1 1\n")
            idx = sub['tris']
            for k in range(0, len(idx), 3):
                a, b, c = (i+1 for i in idx[k:k+3])
                o.append(f"f {a}/{a}/{a} {c}/{c}/{c} {b}/{b}/{b}")
            textures[mat] = cds
        open(os.path.join(folder, name+'.obj'), 'w', newline='\n').write('\n'.join(o)+'\n')
        open(os.path.join(folder, name+'.mtl'), 'w', newline='\n').write('\n'.join(mtl))
    mats = []
    for t, cds in textures.items():
        vmt = next(get('materials/'+c+t+'.vmt') for c in cds if get('materials/'+c+t+'.vmt'))
        p = vmt_params(vmt.decode('latin1'))
        base = vtf_image(p['$basetexture'])
        base.convert('RGB').save(os.path.join(folder, t+'.png'))
        entry = dict(name=t, base=t, mask='', emission='', selfillum=p.get('$selfillum', '0') != '0',
                     envmaptint=[float(x) for x in p.get('$envmaptint', '[0 0 0]').strip('[]').split()] if '$envmap' in p else [0, 0, 0])
        if '$envmapmask' in p:
            vtf_image(p['$envmapmask']).convert('L').save(os.path.join(folder, t+'_mask.png')); entry['mask'] = t+'_mask'
        if entry['selfillum']:
            a = np.asarray(base, float)
            from PIL import Image
            Image.fromarray((a[:, :, :3]*(a[:, :, 3:4]/255.0)).astype(np.uint8), 'RGB').save(os.path.join(folder, t+'_selfillum.png'))
            entry['emission'] = t+'_selfillum'
        mats.append(entry)
    json.dump(dict(materials=mats, models=[os.path.basename(p)[:-4] for p in GIBS]), open(os.path.join(OUT, 'gibs.json'), 'w'))
    print('gibs', [os.path.basename(p)[:-4] for p in GIBS], list(textures))


def sounds():
    import subprocess, tempfile
    for npc, waves in SOUNDS.items():
        folder = os.path.join(U, 'Audio', npc); os.makedirs(folder, exist_ok=True)
        for w in waves:
            data = get('sound/'+w)
            if data is None: raise FileNotFoundError(w)
            dst = os.path.join(folder, os.path.basename(w))
            with tempfile.TemporaryDirectory() as tmp:
                src = os.path.join(tmp, 'src.wav'); open(src, 'wb').write(data)
                subprocess.run([FFMPEG, '-y', '-loglevel', 'error', '-i', src, '-c:a', 'pcm_s16le', dst], check=True)
        print('sounds', npc, len(waves))


if __name__ == '__main__':
    main()
    gibs()
    sounds()
