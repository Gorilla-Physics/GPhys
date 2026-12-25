# barnacle.mdl -> neutral JSON + PNG + baked .anim clips (dev-time only, never shipped)
# HL2 (x,y,z) -> Unity (-y, z, x), scale HU = 0.019
import struct, math, json, os, sys, uuid
import numpy as np

from hc_anim import Model, vpk, cstr
from srctools.vpk import VPK
from srctools.vtf import VTF
from srctools.mdl import Model as SModel
from srctools.filesys import VPKFileSystem

HL2 = r"C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2"
U = os.path.abspath("Assets/BundledAssets/GPhys")
OUT = os.path.abspath("out")
HU = 0.019
M = np.array([[0, -1, 0], [0, 0, 1], [1, 0, 0]], float)
MDL = 'models/barnacle.mdl'
ROOT = 'barnacle'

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

def cv_pos(p): return tuple(float(x) for x in (M @ np.array(p, float))*HU)
def cv_rot(q): return tuple(float(x) for x in matq(M @ qmat(q) @ M.T))
def cv_dir(n): return tuple(float(x) for x in M @ np.array(n, float))

def mat34(d, o):
    m = struct.unpack_from('<12f', d, o)
    return np.array([m[0:4], m[4:8], m[8:12]])

class _CI:
    def __init__(s, v): s.v = v
    def __getitem__(s, k): return s.v[k.lower()]
import hc_anim
hc_anim._vpk = _CI(VPK(HL2+r"\hl2\hl2_misc_dir.vpk"))

def main():
    os.makedirs(OUT, exist_ok=True)
    m = Model(MDL); d = m.d
    bones = []
    for b in m.bones:
        bones.append(dict(name=b['name'], parent=b['parent'], pos=cv_pos(b['pos']), rot=cv_rot(b['quat'])))
    nb, ob = struct.unpack_from('<2i', d, 156)
    world = []
    for i in range(nb):
        p2b = mat34(d, ob+i*216+96)
        R = p2b[:, :3]; t = p2b[:, 3]
        Rw = R.T; tw = -R.T @ t
        world.append(dict(pos=cv_pos(tw), rot=cv_rot(matq(Rw))))
    for b, w in zip(bones, world): b['bindWorldPos'] = w['pos']; b['bindWorldRot'] = w['rot']

    natt, oatt = struct.unpack_from('<2i', d, 240)
    atts = []
    for i in range(natt):
        o = oatt+i*92
        nm = cstr(d, o+struct.unpack_from('<i', d, o)[0]); bone = struct.unpack_from('<2i', d, o+4)[1]
        mt = mat34(d, o+12)
        atts.append(dict(name=nm, bone=bone, pos=cv_pos(mt[:, 3]), rot=cv_rot(matq(mt[:, :3]))))

    nhs, ohs = struct.unpack_from('<2i', d, 172)
    hbs = []
    o = ohs; nbx, obx = struct.unpack_from('<2i', d, o+4)
    for i in range(nbx):
        b = o+obx+i*68; bone, grp = struct.unpack_from('<2i', d, b)
        mn = np.array(struct.unpack_from('<3f', d, b+8)); mx = np.array(struct.unpack_from('<3f', d, b+20))
        c = cv_pos((mn+mx)/2); sz = np.abs(M @ (mx-mn))*HU
        hbs.append(dict(bone=bone, group=grp, center=c, size=[float(x) for x in sz]))

    vvd = vpk()['models/barnacle.vvd'].read()
    _, ver, _, nlods = struct.unpack_from('<4i', vvd, 0)
    nlodv = struct.unpack_from('<8i', vvd, 16)
    nfix, ofix, overt, otan = struct.unpack_from('<4i', vvd, 48)
    raw = []
    for i in range(nlodv[0]):
        o = overt+i*48
        w = struct.unpack_from('<3f', vvd, o); bi = struct.unpack_from('<3b', vvd, o+12); n = vvd[o+15]
        p = struct.unpack_from('<3f', vvd, o+16); nn = struct.unpack_from('<3f', vvd, o+28); uv = struct.unpack_from('<2f', vvd, o+40)
        raw.append((w, bi, n, p, nn, uv))
    if nfix:
        vs = []
        for f in range(nfix):
            lod, src, cnt = struct.unpack_from('<3i', vvd, ofix+f*12)
            if lod >= 0: vs.extend(raw[src:src+cnt])
        raw = vs
    vtx = vpk()['models/barnacle.dx90.vtx'].read()
    nbp_v, obp_v = struct.unpack_from('<2i', vtx, 28)
    nbp, obp = struct.unpack_from('<2i', d, 232)
    nt, ot = struct.unpack_from('<2i', d, 204)
    texnames = [cstr(d, ot+i*64+struct.unpack_from('<i', d, ot+i*64)[0]) for i in range(nt)]
    verts = []; vmap = {}; subs = {}
    for bp in range(nbp):
        bpo = obp+bp*16; nmod, modi = struct.unpack_from('<i', d, bpo+4)[0], struct.unpack_from('<i', d, bpo+12)[0]
        vbp = obp_v+bp*8; vnm, vmo = struct.unpack_from('<2i', vtx, vbp)
        for mi in range(nmod):
            mo = bpo+modi+mi*148
            nmesh, meshi, nverts, verti = struct.unpack_from('<4i', d, mo+72)
            vmod = vbp+vmo+mi*8; nlod, lodo = struct.unpack_from('<2i', vtx, vmod)
            vlod = vmod+lodo; nm2, mesho = struct.unpack_from('<2i', vtx, vlod)
            for me in range(nmesh):
                mso = mo+meshi+me*116
                mat, _, mnv, mvo = struct.unpack_from('<4i', d, mso)
                vme = vlod+mesho+me*9; nsg, sgo = struct.unpack_from('<2i', vtx, vme)
                for sg in range(nsg):
                    so = vme+sgo+sg*25
                    nv, vo, ni, io, ns, sto = struct.unpack_from('<6i', vtx, so)
                    loc = []
                    for k in range(nv):
                        orig = struct.unpack_from('<H', vtx, so+vo+k*9+4)[0]
                        gi = verti//48+mvo+orig
                        if gi not in vmap: vmap[gi] = len(verts); verts.append(raw[gi])
                        loc.append(vmap[gi])
                    idx = [loc[struct.unpack_from('<H', vtx, so+io+k*2)[0]] for k in range(ni)]
                    tri = subs.setdefault(mat, [])
                    for k in range(0, len(idx), 3):
                        tri += idx[k:k+3]
    mesh = dict(pos=[], nrm=[], uv=[], bw=[], sub=[])
    for w, bi, n, p, nn, uv in verts:
        mesh['pos'].append(cv_pos(p)); mesh['nrm'].append(cv_dir(nn)); mesh['uv'].append((uv[0], 1-uv[1]))
        ww = [(int(bi[k]), float(w[k])) for k in range(n)]
        mesh['bw'].append(ww)
    for mat in sorted(subs):
        indices = np.asarray(subs[mat]).reshape(-1, 3)
        a, b, c = np.asarray(mesh['pos'])[indices.T]
        normals = np.asarray(mesh['nrm'])[indices].mean(axis=1)
        alignment = (np.cross(b - a, c - a) * normals).sum(axis=1)
        if np.median(alignment) <= 0:
            raise ValueError('Inverted or degenerate faces on ' + texnames[mat])
        mesh['sub'].append(dict(material=texnames[mat], tris=subs[mat]))

    tex = VPK(HL2+r"\hl2\hl2_textures_dir.vpk")
    mats = {}
    for t in texnames:
        vmt = vpk()['materials/models/barnacle/'+t+'.vmt'].read().decode('latin1').lower()
        def val(k, dflt=None):
            import re
            r = re.search(r'"\$'+k+r'"\s+"?([^"\n]+)"?', vmt)
            return r.group(1).strip() if r and not vmt[max(0, r.start()-2):r.start()].strip().endswith('//') else dflt
        base = val('basetexture').replace('\\', '/').split('/')[-1]; bump = val('bumpmap', '').split('/')[-1]
        for tn in filter(None, (base, bump)):
            png = os.path.join(OUT, tn+'.png')
            if not os.path.exists(png):
                data = tex['materials/models/barnacle/'+tn+'.vtf'].read()
                import io
                v = VTF.read(io.BytesIO(data)); v.load(); v.get().to_PIL().save(png)
        mats[t] = dict(base=base, bump=bump, phongboost=float(val('phongboost', '1')), phongexponent=float(val('phongexponent', '5')),
                       fresnel=val('phongfresnelranges', '[0 .5 1]'), halflambert=val('halflambert', '0') == '1',
                       translucent=val('translucent', '0') == '1')

    sm = SModel(VPKFileSystem(HL2+r"\hl2\hl2_misc_dir.vpk"), VPKFileSystem(HL2+r"\hl2\hl2_misc_dir.vpk")[MDL])
    EV = {'AE_BARNACLE_PUKEGIB': 2, 'AE_BARNACLE_BITE': 3, 'AE_BARNACLE_SPIT': 4}
    seqs = []
    for s in sm.sequences:
        ai = m.seq_anim(s.label); a = m.animdesc(ai)
        evs = []
        for e in s.events:
            nm = e.type if isinstance(e.type, str) else e.type.name
            evs.append(dict(name=nm, id=EV.get(nm, (e.type.value if hasattr(e.type, "value") else 0)), cycle=float(e.cycle), options=e.options))
        seqs.append(dict(label=s.label, act=s.act_name, weight=s.act_weight, fps=a['fps'], frames=a['numframes'], loop=bool(s.flags & 1), events=evs))
        bake(m, ai, a, s.label, bool(s.flags & 1), evs)
    json.dump(dict(bones=bones, attachments=atts, hitboxes=hbs, mesh=mesh, materials=mats, sequences=seqs,
                   eye=cv_pos(struct.unpack_from('<3f', d, 80))), open(os.path.join(OUT, 'barnacle.json'), 'w'))
    print('verts', len(verts), 'subs', [(s['material'], len(s['tris'])//3) for s in mesh['sub']])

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
        sl = [((b[k]-v[k])/db+(v[k]-a[k])/da)/2 if n > 1 else 0 for k in range(len(v))]
        out.append((i*dt, v, sl))
    return out

def bake(m, ai, a, label, loop, evs):
    fps = a['fps']; nf = a['numframes']; dt = 1/fps
    paths = []
    for b in m.bones:
        chain = []; x = b
        while True:
            chain.append(x['name'])
            if x['parent'] == -1: break
            x = m.bones[x['parent']]
        paths.append('/'.join(reversed(chain)))
    rot = [[] for _ in m.bones]; pos = [[] for _ in m.bones]
    for fr in range(nf):
        pose = m.frame_pose(ai, fr)
        for bi in range(len(m.bones)):
            q = cv_rot(pose[bi][1])
            if rot[bi] and sum(x*y for x, y in zip(q, rot[bi][-1])) < 0: q = tuple(-x for x in q)
            rot[bi].append(q); pos[bi].append(cv_pos(pose[bi][0]))
    if nf == 1:
        for l in rot+pos: l.append(l[0])
        nf = 2
    stop = (nf-1)*dt
    clip = 'barnacle_'+label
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
            vals = [(v[k],) for v in samples]
            s.append("  - serializedVersion: 2\n    curve:\n      serializedVersion: 2\n      m_Curve:\n")
            for t, v, sl in curves(vals, dt): s.append(scalar_yaml(t, v[0], sl[0], '      '))
            s.append(f"      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n    attribute: {attr}.{c}\n    path: {path}\n    classID: 4\n    script: {{fileID: 0}}\n    flags: 0\n")
    for bi in range(len(m.bones)):
        ed(rot[bi], 'xyzw', 'm_LocalRotation', paths[bi]); ed(pos[bi], 'xyz', 'm_LocalPosition', paths[bi])
    s.append("  m_EulerEditorCurves: []\n  m_HasGenericRootTransform: 0\n  m_HasMotionFloatCurves: 0\n")
    if evs:
        s.append("  m_Events:\n")
        for e in evs:
            s.append(f"  - time: {f(e['cycle']*stop)}\n    functionName: HandleAnimEvent\n    data: {e['options'] or e['name']}\n    objectReferenceParameter: {{fileID: 0}}\n    floatParameter: 0\n    intParameter: {e['id']}\n    messageOptions: 1\n")
    else:
        s.append("  m_Events: []\n")
    dd = os.path.join(U, 'Animations', 'Barnacle'); os.makedirs(dd, exist_ok=True)
    p = os.path.join(dd, clip+'.anim'); open(p, 'w', encoding='utf8', newline='\n').write(''.join(s))
    g = uuid.uuid5(uuid.NAMESPACE_URL, 'gphys/anim/Barnacle/'+clip).hex
    open(p+'.meta', 'w', newline='\n').write(f"fileFormatVersion: 2\nguid: {g}\nNativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: 7400000\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n")

if __name__ == '__main__':
    main()
