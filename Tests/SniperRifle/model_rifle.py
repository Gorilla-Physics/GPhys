"""The player's sniper rifle: Valve's w_combine_sniper, vertex for vertex, with a few low poly moving parts added.

Valve's handguard becomes the pump. The guide rods, bolt, magazine, cartridges and the odd knob are new, and use the
same texture. Reads the EP2 VPK, writes rifle.json and the textures for ImportRifle.cs:  python model_rifle.py <out>"""
import io, json, struct, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from srctools.vpk import VPK
from srctools.vtf import VTF

OUT = Path(sys.argv[1]); OUT.mkdir(parents=True, exist_ok=True)
PACK = VPK(Path('C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2/ep2/ep2_pak_dir.vpk'))
get = lambda path: PACK[path].read()
HU = .019
ORIGIN = np.array([0., -2.7, -17.8])        # top of the pistol grip. everything here is (right, up, forward) in units.
SIZE = 1024                                 # valve's is 512


def valve():
    mdl, vvd, vtx = (get('models/weapons/w_combine_sniper' + e) for e in ('.mdl', '.vvd', '.dx90.vtx'))
    u = lambda d, o, f: struct.unpack_from('<' + f, d, o)
    i = lambda o, d=mdl: u(d, o, 'i')[0]
    rows = np.frombuffer(vvd, '<f4', count=i(16, vvd) * 12, offset=i(56, vvd)).reshape(-1, 12)
    body = i(32, vtx); vm = body + i(body + 4, vtx); lod = vm + i(vm + 4, vtx); mesh = lod + i(lod + 4, vtx)
    ids = []
    for k in range(i(mesh, vtx)):
        group = mesh + i(mesh + 4, vtx) + 25 * k
        n, vo, _, io_, strips, so = u(vtx, group, '6i')
        remap = [u(vtx, group + vo + 9 * x + 4, 'H')[0] for x in range(n)]
        for h in range(strips):
            size, start, _, _, _, _ = u(vtx, group + so + h * 27, '4ihB')
            ids += [remap[x] for x in u(vtx, group + io_ + start * 2, f'{size}H')]
    ids = np.array(ids).reshape(-1, 3)
    turn = lambda v: np.c_[v[:, 1], v[:, 2], -v[:, 0]]
    return turn(rows[:, 4:7]), turn(rows[:, 7:10]), np.c_[rows[:, 10], 1 - rows[:, 11]], ids


def islands(pos, tris):
    key = np.unique(np.round(pos, 4), axis=0, return_inverse=True)[1].reshape(-1)
    parent = list(range(key.max() + 1))
    def find(a):
        while parent[a] != a: parent[a] = parent[parent[a]]; a = parent[a]
        return a
    for t in key[tris]:
        a = find(t[0]); parent[find(t[1])] = a; parent[find(t[2])] = a
    return np.array([find(k) for k in key[tris[:, 0]]])


class Part:
    def __init__(self): self.v, self.i = [], []

    def tris(self, pos, nrm, uv, faces):
        base = len(self.v)
        self.v += [(*p, *n, *t) for p, n, t in zip(pos, nrm, uv)]
        for a, b, c in faces:
            facing = np.dot(np.cross(np.subtract(pos[b], pos[a]), np.subtract(pos[c], pos[a])), np.add(np.add(nrm[a], nrm[b]), nrm[c]))
            self.i += [base + a, base + b, base + c] if facing > 0 else [base + a, base + c, base + b]


parts = {n: Part() for n in ('Body', 'Pump', 'Bolt', 'Clip', 'Round', 'Case', 'Lens', 'Reticle')}
# bits of valve's sheet the new parts borrow, in his 512 pixels. the last three are painted into gaps.
SHEET = dict(dark=(105, 412, 265, 488), blue=(368, 160, 440, 200), black=(226, 104, 296, 190), barrel=(6, 200, 52, 420),
             grey=(103, 330, 122, 384), brass=None, tip=None, wire=None)
DENSITY = 9.


def paint(region, a, b):
    """flat coordinates in units onto a piece of the sheet, shrunk only when they don't fit."""
    x0, y0, x1, y1 = SHEET[region]
    uv = np.c_[a, b]; uv = uv - uv.min(axis=0); size = np.maximum(uv.max(axis=0), 1e-6)
    if (size[0] > size[1]) != (x1 - x0 > y1 - y0): uv, size = uv[:, ::-1], size[::-1]
    k = min(DENSITY, (x1 - x0) / size[0], (y1 - y0) / size[1])
    px = np.array([x0, y0]) + uv * k + (np.array([x1 - x0, y1 - y0]) - size * k) * .35
    return np.c_[px[:, 0] / 512, 1 - px[:, 1] / 512]


def face(part, region, pts):
    pts = np.array(pts, float)
    n = np.cross(pts[1] - pts[0], pts[2] - pts[0]); n /= np.linalg.norm(n)
    return pts, n


def solid(part, region, faces, centre):
    for pts in faces:
        pts, n = face(part, region, pts)
        if np.dot(n, pts.mean(axis=0) - centre) < 0: n = -n
        axis = np.argmax(np.abs(n)); a, b = [k for k in (2, 1, 0) if k != axis]
        parts[part].tris(pts, [n] * len(pts), paint(region, pts[:, a], pts[:, b]), [(0, k, k + 1) for k in range(1, len(pts) - 1)])


def box(part, region, centre, size, chamfer=0., skip=()):
    c, h = np.array(centre, float), np.array(size, float) / 2
    faces = []
    for axis in range(3):
        a, b = [k for k in range(3) if k != axis]
        for s in (-1, 1):
            if (axis, s) in skip: continue
            quad = []
            for sa, sb in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                p = c.copy(); p[axis] += s * h[axis]; p[a] += sa * (h[a] - chamfer); p[b] += sb * (h[b] - chamfer); quad.append(p)
            faces.append(quad)
        if chamfer:
            for sa in (-1, 1):
                for sb in (-1, 1):
                    quad = []
                    for along, out in ((-1, 0), (1, 0), (1, 1), (-1, 1)):
                        p = c.copy(); p[axis] += along * (h[axis] - chamfer)
                        p[a] += sa * (h[a] - (chamfer if out else 0)); p[b] += sb * (h[b] - (0 if out else chamfer)); quad.append(p)
                    faces.append(quad)
    if chamfer:
        for s in np.array(np.meshgrid(*[[-1, 1]] * 3)).T.reshape(-1, 3):
            faces.append([c + s * (h - chamfer * (np.arange(3) != k)) for k in range(3)])
    solid(part, region, faces, c)


def prism(part, region, outline, x0, x1):
    """a side view outline [(forward, up)...], convex, between two sides."""
    left, right = ([(x, u, f) for f, u in outline] for x in (x0, x1))
    n = len(outline)
    c = np.mean(left + right, axis=0)
    solid(part, region, [left, right] + [[left[k], left[(k + 1) % n], right[(k + 1) % n], right[k]] for k in range(n)], c)


def lathe(part, regions, centre, profile, n=10, axis=2, caps=(True, True)):
    """profile = [(along, radius)...]. hard edges between rings, smooth round the outside, like valve's barrel."""
    a, b = [k for k in range(3) if k != axis]
    if isinstance(regions, str): regions = [regions] * (len(profile) - 1)
    ang = np.arange(n + 1) * 2 * np.pi / n + np.pi / n
    def ring(y, r):
        p = np.tile(np.array(centre, float), (n + 1, 1)); p[:, axis] += y; p[:, a] += r * np.cos(ang); p[:, b] += r * np.sin(ang); return p
    for (y0, r0), (y1, r1), region in zip(profile, profile[1:], regions):
        slope = np.array([y1 - y0, r0 - r1]); slope /= np.linalg.norm(slope)
        nrm = np.zeros((n + 1, 3)); nrm[:, a] = np.cos(ang) * slope[0]; nrm[:, b] = np.sin(ang) * slope[0]; nrm[:, axis] = slope[1]
        if y1 < y0: nrm = -nrm
        length = max(np.hypot(y1 - y0, r0 - r1), .05); wrap = np.linspace(0, 2 * np.pi * max(r0, r1), n + 1)
        uv = paint(region, np.r_[wrap, wrap], np.r_[np.zeros(n + 1), np.full(n + 1, length)])
        parts[part].tris(np.r_[ring(y0, r0), ring(y1, r1)], np.r_[nrm, nrm], uv,
                         [t for k in range(n) for t in ((k, k + 1, n + 2 + k), (k, n + 2 + k, n + 1 + k))])
    for on, (y, r), s, region in ((caps[0], profile[0], -1, regions[0]), (caps[1], profile[-1], 1, regions[-1])):
        if not on or r < 1e-3: continue
        s *= np.sign(profile[-1][0] - profile[0][0]) or 1
        p = ring(y, r)[:n]; nrm = np.zeros((n, 3)); nrm[:, axis] = s
        parts[part].tris(p, nrm, paint(region, p[:, a], p[:, b]), [(0, k, k + 1) for k in range(1, n - 1)])


def textures(pos, uv, tris):
    folder = 'materials/models/weapons/w_sniper/'
    sheet, bump, phong = (VTF.read(io.BytesIO(get(folder + n + '.vtf'))).get().to_PIL() for n in ('w_sniper', 'w_sniper_normal', 'w_sniper_phong'))
    used = Image.new('L', (512, 512)); d = ImageDraw.Draw(used)
    for t in tris: d.polygon([(uv[k][0] * 512, (1 - uv[k][1]) * 512) for k in t], fill=255, outline=255)
    used = np.array(used.filter(ImageFilter.MaxFilter(5))) > 0
    def gap(w, h):
        full = np.pad(used.astype(int).cumsum(0).cumsum(1), ((1, 0), (1, 0)))
        free = full[h:, w:] - full[:-h, w:] - full[h:, :-w] + full[:-h, :-w] == 0
        y, x = np.argwhere(free)[0]
        used[y:y + h, x:x + w] = True
        return int(x), int(y)
    def grain(shape, amount, seed): return np.random.default_rng(seed).normal(0, amount, shape)
    # twice the size, a touch sharper, and just enough grit that it isn't a blur up close.
    big = np.array(sheet.convert('RGB').resize((SIZE, SIZE), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.6, 55, 1)), float)
    fine = grain((SIZE, SIZE), 1., 1)
    soft = np.array(Image.fromarray(np.uint8(np.clip(128 + 60 * grain((SIZE // 3, SIZE // 3), 1., 2), 0, 255))).resize((SIZE, SIZE), Image.BICUBIC), float) / 60 - 128 / 60
    big *= (1 + .035 * fine + .035 * soft)[..., None]
    normal = np.array(bump.convert('RGB').resize((SIZE, SIZE), Image.LANCZOS), float)
    normal[..., 1] = 255 - normal[..., 1]      # source counts green downwards
    gloss = np.array(phong.convert('RGB').getchannel('R').resize((SIZE, SIZE), Image.LANCZOS), float)
    glow = np.zeros((SIZE, SIZE, 3))
    k = SIZE // 512
    for name, w, h, rgb in (('brass', 30, 18, (118, 86, 44)), ('tip', 10, 10, (46, 92, 118)), ('wire', 6, 6, (6, 6, 7))):
        x, y = gap(w + 4, h + 4)
        SHEET[name] = (x + 2, y + 2, x + 2 + w, y + 2 + h)
        s = np.s_[y * k:(y + h + 4) * k, x * k:(x + w + 4) * k]
        shape = big[s].shape[:2]
        streak = np.repeat(grain((shape[0], 1), 1., 3), shape[1], axis=1)
        dirt = .86 + .05 * streak + .05 * grain(shape, 1., 4) + .08 * np.array(Image.fromarray(np.uint8(np.clip(128 + 50 * grain((6, 8), 1., 5), 0, 255))).resize(shape[::-1], Image.BICUBIC), float) / 128
        big[s] = np.array(rgb) * (dirt[..., None] if name != 'wire' else 1)
        normal[s] = (128, 128, 255); gloss[s] = 90 if name == 'brass' else 30
        if name == 'tip': glow[s] = (10, 60, 95)
    save = lambda a, name, mode='RGB': Image.fromarray(np.uint8(np.clip(a, 0, 255)), mode).save(OUT / name)
    save(big, 'color.png'); save(normal, 'normal.png'); save(glow, 'glow.png')
    print('gloss range', gloss.min(), gloss.max(), gloss.mean())
    metal = np.zeros((SIZE, SIZE, 4)); metal[..., :3] = 70; metal[..., 3] = 40 + gloss * .42
    save(metal, 'metal.png', 'RGBA')


pos, nrm, uv, tris = valve()
textures(pos, uv, tris)
piece = islands(pos, tris)
pump = np.zeros(len(tris), bool)
for p in np.unique(piece):
    q = pos[tris[piece == p]].reshape(-1, 3)
    lo, hi = q.min(axis=0), q.max(axis=0)
    # the handguard and the five studs on top of it.
    if hi[1] < .75 and lo[1] > -3.2 and hi[2] < -.1 and lo[2] > -14.1: pump |= piece == p
for name, pick in (('Body', ~pump), ('Pump', pump)):
    ids, back = np.unique(tris[pick], return_inverse=True)
    parts[name].tris(pos[ids], nrm[ids], uv[ids], back.reshape(-1, 3))
original = len(tris)

# ---- new. the pump runs on two rods and works the bolt through a bar on each side.
for x in (-.62, .62): lathe('Body', 'grey', (x, -1.15, 0), [(-14.4, .22), (.6, .22)], 8, caps=(False, False))
for z in (-11.4, -9.4, -7.4, -5.4, -3.4):
    for x in (-1.4, 1.4): box('Pump', 'black', (x, -1.7, z), (.3, 1.4, .9), skip=((0, -np.sign(x)),))
for x in (-1.5, 1.5): box('Pump', 'grey', (x, -.42, -12.2), (.16, .42, 6.2))
# port and bolt, over valve's slot on the right.
for z in (-19.2, -15.3): box('Body', 'dark', (1.52, .95, z), (.34, 1.7, .3))
for y in (.18, 1.72): box('Body', 'dark', (1.52, y, -17.25), (.34, .22, 3.8))
box('Bolt', 'grey', (1.45, .95, -16.55), (.26, 1.1, 2.0))
lathe('Bolt', 'dark', (1.5, .95, -16.05), [(0, .24), (.75, .24), (.75, .42), (1.35, .42), (1.5, .28)], 8, axis=0)
# magazine, level with the barrel, out of the left.
for z in (-19.35, -15.55): box('Body', 'dark', (-1.85, 1.0, z), (.9, 1.7, .32))
for y in (.32, 1.68): box('Body', 'dark', (-1.85, y, -17.45), (.9, .3, 3.5))
box('Clip', 'blue', (-2.95, 1.0, -17.45), (3.3, .98, 3.3), .12)
box('Clip', 'black', (-4.72, 1.0, -17.45), (.42, 1.25, 3.6), .14)
for z in (-18.3, -17.45, -16.6): box('Clip', 'dark', (-3.3, 1.0, z), (1.9, 1.1, .26), skip=((0, 1),))


def cartridge(part, x, y, z, case=False, n=7):
    shell = [(0, .29), (1.75, .25), (1.98, .17), (2.12, .17)]
    if case: lathe(part, 'brass', (x, y, z), shell, n)
    else: lathe(part, ['brass'] * 3 + ['tip', 'tip'], (x, y, z), shell + [(2.62, .11), (2.86, .03)], n)
cartridge('Clip', -1.42, 1.0, -18.85)
cartridge('Round', 0, 0, 0); cartridge('Case', 0, 0, 0, True)
# trigger, scope knob, and a brake on the end of the barrel.
prism('Body', 'grey', [(-15.4, -2.2), (-14.9, -2.2), (-14.95, -3.0), (-15.25, -3.65), (-15.45, -3.6), (-15.3, -3.0)], -.12, .12)
lathe('Body', 'dark', (0, 6.35, -13.2), [(0, .62), (.5, .62), (.5, .48), (.95, .48)], 10, axis=1, caps=(False, True))
lathe('Body', 'dark', (0, 1.3, 0), [(28.4, .6), (28.7, 1.0), (31.5, 1.0), (31.5, .45), (30.6, .45)], 10, caps=(False, True))
for z in (29.5, 30.6): box('Body', 'black', (0, 1.3, z), (2.06, .5, .4))

# lens, just behind valve's eyepiece, and wires in front of it that only show while the scope is on.
eye = pos[tris[piece == max(np.unique(piece), key=lambda p: pos[tris[piece == p]][:, :, 1].min() * ((piece == p).sum() > 300))]].reshape(-1, 3)
rim = eye[eye[:, 2] < eye[:, 2].min() + .02]
EYE = np.array([0, (rim[:, 1].min() + rim[:, 1].max()) / 2, rim[:, 2].min()]); R = np.ptp(rim[:, 1]) / 2
print('eyepiece', EYE, 'radius', R)
LENS = R * .84
ang = np.arange(20) * 2 * np.pi / 20
disc = np.c_[np.cos(ang) * LENS, EYE[1] + np.sin(ang) * LENS, np.full(20, EYE[2] - .03)]
parts['Lens'].tris(disc, [(0, 0, -1)] * 20, np.c_[.5 + np.cos(ang) / 2, .5 + np.sin(ang) / 2], [(0, k, k + 1) for k in range(1, 19)])
for a, w in ((np.array([1., 0]), 1), (np.array([-1., 0]), 1), (np.array([0, -1.]), 1), (np.array([0, 1.]), 0)):
    side = np.array([a[1], a[0]])
    for near, far, half in (((.06, .4, .006), (.4, .98, .022)) if w else ((.06, .98, .006),)):
        q = [a * near - side * half, a * far - side * half, a * far + side * half, a * near + side * half]
        p = [(x * LENS, EYE[1] + y * LENS, EYE[2] - .05) for x, y in q]
        parts['Reticle'].tris(p, [(0, 0, -1)] * 4, paint('wire', np.array(q)[:, 0], np.array(q)[:, 1]), [(0, 1, 2), (0, 2, 3)])

made = {}
for name, part in parts.items():
    v = np.array(part.v)
    if name not in ('Round', 'Case'): v[:, :3] -= ORIGIN
    v[:, :3] *= HU
    made[name] = dict(name=name, v=np.round(v, 6).ravel().tolist(), i=[int(x) for x in part.i])
point = lambda *p: [round(float(x), 6) for x in (np.array(p) - ORIGIN) * HU]
json.dump(dict(parts=list(made.values()), points=dict(muzzle=point(0, 1.3, 31.8), foregrip=point(0, -1.75, -7.3), reloadpoint=point(-2.95, 1.0, -17.45),
          eject=point(1.7, .95, -17.6), breech=point(1.2, .95, -18.7), laser=point(0, 2.9, 2.6), eye=point(0, EYE[1], EYE[2]))), open(OUT / 'rifle.json', 'w'))
total = sum(len(p.i) for p in parts.values()) // 3
print('valve', original, 'added', total - original, 'total', total, {k: len(p.i) // 3 for k, p in parts.items()})
