"""blender -b --factory-startup -P build_gun.py -- <smd folder> <texture folder> <output folder>
mends the viewmodel so it can be looked at from anywhere, keeps the gun's own bones and all of its animations.

gun space is the Base bone's: x is the gun's left, y up, z out of the barrel, in source units.
what valve left out because first person never sees it:
  - the inside of every shell, so open shells get a wall behind them
  - the back half of the left cable: the right one is whole, so it's mirrored across
  - everything under the rear pod: the tube and the handle, which the same game's w_portalgun does have"""
import bpy, sys, os, re, json
import numpy as np
from mathutils import Matrix, Vector

SMD, TEX, OUT = sys.argv[sys.argv.index('--') + 1:][:3]
HU = .02                                   # metres per source unit, this is the size it's held at
TO_BLENDER = np.array([[-1., 0, 0], [0, 0, 1], [0, 1, 0]])   # right, forward, up
ROOT = 'ValveBiped.Base'
SEQUENCES = ['idle', 'fire1', 'fizzle', 'draw', 'holster', 'idletolow', 'lowtoidle', 'lowidle', 'pickup', 'release']
LOOPS = {'idle', 'lowidle'}


def rot(r):
    (cx, cy, cz), (sx, sy, sz) = np.cos(r), np.sin(r)
    return np.array([[cy * cz, sx * sy * cz - cx * sz, cx * sy * cz + sx * sz],
                     [cy * sz, sx * sy * sz + cx * cz, cx * sy * sz - sx * cz], [-sy, sx * cy, cx * cy]])


def read(name):
    lines = open(f'{SMD}/{name}.smd').read().split('\n')
    k = lines.index('nodes') + 1
    nodes, frames, tris = [], [], []
    while lines[k] != 'end':
        a = lines[k].split(); nodes.append((a[1].strip('"'), int(a[2]))); k += 1
    k += 2
    while lines[k] != 'end':
        if lines[k].startswith('time'): frames.append([])
        else: frames[-1].append([float(x) for x in lines[k].split()[1:]])
        k += 1
    if 'triangles' in lines:
        k = lines.index('triangles') + 1
        while lines[k] != 'end':
            tris.append((lines[k], [[float(x) for x in lines[k + j].split()] for j in (1, 2, 3)])); k += 4
    return nodes, frames, tris


def world(nodes, pose):
    out = []
    for (_, parent), r in zip(nodes, pose):
        m = np.eye(4); m[:3, :3] = rot(np.array(r[3:])); m[:3, 3] = r[:3]
        out.append(m if parent < 0 else out[parent] @ m)
    return out


class Soup:
    """loose triangles: position, normal, uv and bone weights per corner"""
    def __init__(self, p, n, uv, w, mat): self.p, self.n, self.uv, self.w, self.mat = p, n, uv, w, mat
    def __len__(self): return len(self.p)
    def take(self, k): return Soup(self.p[k], self.n[k], self.uv[k], self.w[k], self.mat[k])
    def flip(self): return Soup(self.p[:, ::-1], self.n[:, ::-1], self.uv[:, ::-1], self.w[:, ::-1], self.mat)
    def __add__(self, o): return Soup(*(np.concatenate([getattr(self, f), getattr(o, f)]) for f in ('p', 'n', 'uv', 'w', 'mat')))


def soup(nodes, tris, inverse, bones, only):
    """bones: name -> column. a bone we don't keep hands its weight to Base."""
    keep = [t for t in tris if t[0] in only]
    v = [[c for c in t] for _, t in keep]
    p = np.array([[c[1:4] for c in t] for t in v]) @ inverse[:3, :3].T + inverse[:3, 3]
    n = np.array([[c[4:7] for c in t] for t in v]) @ inverse[:3, :3].T
    uv = np.array([[c[7:9] for c in t] for t in v])
    w = np.zeros((len(v), 3, len(bones)))
    for a, t in enumerate(v):
        for b, c in enumerate(t):
            for j in range(int(c[9])): w[a, b, bones.get(nodes[int(c[10 + 2 * j])][0], 0)] += c[11 + 2 * j]
    return Soup(p, n, uv, w / w.sum(-1, keepdims=True), np.array([only[m] for m, _ in keep]))


def welded(p):
    return np.unique(p.reshape(-1, 3).round(3), axis=0, return_inverse=True)[1].reshape(-1, 3)


def loose(p):
    k = welded(p); up = np.arange(k.max() + 1)
    def top(a):
        while up[a] != a: up[a] = up[up[a]]; a = up[a]
        return a
    for a, b, c in k: up[top(a)] = top(b); up[top(b)] = top(c)
    label = np.array([top(a) for a in k[:, 0]])
    return [np.flatnonzero(label == q) for q in np.unique(label)]


def open_edges(p):
    k = welded(p); seen = {}
    for t in range(len(k)):
        for a in range(3):
            seen.setdefault(tuple(sorted((k[t, a], k[t, (a + 1) % 3]))), []).append((t, a))
    return [v[0] for v in seen.values() if len(v) == 1]


def thicken(s, depth):
    """back faces set in by depth, and a rim joining them wherever the sheet just stops"""
    k = welded(s.p); smooth = np.zeros((k.max() + 1, 3))
    np.add.at(smooth, k.reshape(-1), s.n.reshape(-1, 3))
    smooth /= np.maximum(1e-6, np.linalg.norm(smooth, axis=1, keepdims=True))
    back = Soup(s.p - smooth[k] * depth, -s.n, s.uv, s.w, s.mat)
    rim = []
    for t, a in open_edges(s.p):
        b = (a + 1) % 3
        quad = [(s, t, a), (back, t, a), (back, t, b), (s, t, b)]
        p = np.array([q.p[i, j] for q, i, j in quad])
        n = np.cross(p[1] - p[0], p[2] - p[0]); n = n / max(1e-6, np.linalg.norm(n))
        for tri in ((0, 1, 2), (0, 2, 3)):
            rim.append((p[list(tri)], [n] * 3, [quad[i][0].uv[quad[i][1], quad[i][2]] for i in tri], [quad[i][0].w[quad[i][1], quad[i][2]] for i in tri], s.mat[t]))
    edge = Soup(*(np.array([r[f] for r in rim]) for f in range(5)))
    return s + back.flip() + edge


nodes, frames, tris = read('portalgun_reference')
ref = world(nodes, frames[0]); base = [n for n, _ in nodes].index(ROOT)
kept = [k for k in range(len(nodes)) if k == base or re.search(r'Front_Cover|\.Arm\d|\.Wire\d', nodes[k][0])]
kept.sort(key=lambda k: (k != base, k))
column = {nodes[k][0]: c for c, k in enumerate(kept)}
into = np.linalg.inv(ref[base])
gun = soup(nodes, tris, into, column, {'v_portalgun': 0, 'v_portalgun_glass': 1})     # the hands stay behind
glass, metal = gun.take(gun.mat == 1), gun.take(gun.mat == 0)

parts = [metal.take(p) for p in loose(metal.p)]
low, high = lambda s: s.p.min((0, 1)), lambda s: s.p.max((0, 1))
tube = next(s for s in parts if len(s) == 419)
middle = (low(tube)[0] + high(tube)[0]) / 2
print('centre line at x =', round(float(middle), 3))

# the left cable stops short. the right one doesn't, so it does both sides.
cables = [s for s in parts if len(s) == 416]
short = next(s for s in cables if high(s)[0] < 0 and low(s)[1] < 0)
whole = next(s for s in cables if low(s)[0] > 0)
swap = np.arange(len(kept))
for name, c in column.items():
    for a, b in (('Wire2', 'Wire3'), ('Arm2', 'Arm3')):
        if a in name: other = column[name.replace(a, b)]; swap[c], swap[other] = other, c
other_side = Soup(whole.p * [-1, 1, 1] + [2 * middle, 0, 0], whole.n * [-1, 1, 1], whole.uv, whole.w[:, :, swap], whole.mat).flip()
gap = np.linalg.norm(short.p[:, :, None].reshape(-1, 1, 3)[::7] - other_side.p.reshape(1, -1, 3), axis=-1).min(1)
print('mirrored cable against the old one: median gap %.3f, back end %.2f -> %.2f' % (np.median(gap), low(short)[2], low(other_side)[2]))
parts = [other_side if s is short else s for s in parts]

# whatever is a sheet rather than a solid gets an inside.
pod = next(s for s in parts if len(s) == 958)
done = []
for s in parts:
    holes = len(open_edges(s.p))
    if holes <= 16: done.append(s); continue
    done.append(thicken(s, .12 if len(s) in (958, 458) else .05))
    print('walled', len(s), 'tris with', holes, 'open edges')
body = done[0]
for s in done[1:]: body = body + s

# the underside, off the world model. it's a little shorter and pitched, so it's lined up by its own tube first.
wnodes, wframes, wtris = read('w_portalgun_reference')
fit = np.array([[.026, -1., -.013], [-1., -.026, -.007], [.007, .013, -1.]])
u, _, vt = np.linalg.svd(fit); fit = u @ vt
place = np.eye(4); place[:3, :3] = fit; place[:3, 3] = [-.417, 1.23, 3.891]
under = soup(wnodes, wtris, place, column, {wtris[0][0]: 2})
wparts = [under.take(p) for p in loose(under.p)]
wtube, wpod = (next(s for s in wparts if len(s) == n) for n in (92, 402))
handle = min((s for s in wparts if len(s) == 60), key=lambda s: np.ptp(s.p[..., 0]))   # the other one's a disc
q = wtube.p.reshape(-1, 3); ends = [q[q[:, 2] > high(wtube)[2] - .6], q[q[:, 2] < low(wtube)[2] + .6]]
axis = np.subtract(*((e.min(0) + e.max(0)) / 2 for e in ends)); axis /= np.linalg.norm(axis)
print('world model is pitched', round(float(np.degrees(np.arccos(axis[2]))), 2), 'degrees')
turn = np.array(Vector(axis).rotation_difference(Vector((0, 0, 1))).to_matrix())
pivot = (low(wtube) + high(wtube)) / 2
centre = np.array([middle, (low(tube)[1] + high(tube)[1]) / 2, 0])
stretch = (high(pod)[2] - low(pod)[2]) / (high(wpod)[2] - low(wpod)[2])
for s in (wtube, handle):
    q = (s.p - pivot) @ turn.T
    q[..., :2] += centre[:2]
    q[..., 2] = high(pod)[2] - (high(wpod)[2] - (q[..., 2] + pivot[2])) * stretch
    s.p, s.n = q, s.n @ turn.T
    # the viewmodel's pod is flatter at the back than the world model's, so keep the corners under it
    roof = pod.p.reshape(-1, 3); q = s.p.reshape(-1, 3)
    for v in q:
        near = roof[(np.abs(roof[:, 0] - v[0]) < 1) & (np.abs(roof[:, 2] - v[2]) < 1.2) & (roof[:, 1] > 2.5)]
        if v[1] > 2.5 and len(near): v[1] = min(v[1], near[:, 1].min() - .4)
    s.p = q.reshape(-1, 3, 3)
    s.w[:] = 0; s.w[:, :, 0] = 1
    print('from the world model', len(s), 'tris', low(s).round(2), high(s).round(2))
    if len(open_edges(s.p)) > 0: s = thicken(s, .05)
    body = body + s
body = body + glass

# ---- blender from here
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene; scene.render.fps = 30
C = np.eye(4); C[:3, :3] = TO_BLENDER * HU
unit = np.eye(4); unit[:3, :3] = TO_BLENDER


def bone_matrix(m):
    """gun space bone -> blender, rotation left alone so nothing gets re-rolled"""
    out = unit @ m; out[:3, 3] *= HU
    return Matrix(out.tolist())


arm = bpy.data.armatures.new('PortalGun'); rig = bpy.data.objects.new('PortalGun', arm)
scene.collection.objects.link(rig); bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
short_name = lambda n: n.replace('ValveBiped.', '')
rest = {}
for k in kept:
    b = arm.edit_bones.new(short_name(nodes[k][0])); b.head = (0, 0, 0); b.tail = (0, .02, 0)
    rest[k] = bone_matrix(into @ ref[k]); b.matrix = rest[k]
    if nodes[k][1] in rest: b.parent = arm.edit_bones[short_name(nodes[nodes[k][1]][0])]
bpy.ops.object.mode_set(mode='OBJECT')

p = body.p.reshape(-1, 3) @ TO_BLENDER.T * HU; n = body.n.reshape(-1, 3) @ TO_BLENDER.T
key = np.concatenate([p.round(5), n.round(3), body.uv.reshape(-1, 2).round(5), body.w.reshape(-1, len(kept)).round(3)], 1)
_, first, inverse = np.unique(key, axis=0, return_index=True, return_inverse=True)
faces = inverse.reshape(-1, 3); good = np.array([len(set(f)) == 3 for f in faces])
mesh = bpy.data.meshes.new('PortalGun'); mesh.from_pydata(p[first].tolist(), [], faces[good].tolist())
layer = mesh.uv_layers.new(name='UVMap'); uv = body.uv.reshape(-1, 2)[first]
loops = np.array([l.vertex_index for l in mesh.loops]); layer.data.foreach_set('uv', uv[loops].reshape(-1))
mesh.polygons.foreach_set('material_index', body.mat[good].astype(int)); mesh.polygons.foreach_set('use_smooth', [True] * len(mesh.polygons))
nn = n[first]; mesh.normals_split_custom_set_from_vertices((nn / np.maximum(1e-6, np.linalg.norm(nn, axis=1, keepdims=True))).tolist())
for name, image in (('portalgun', 'v_portalgun'), ('portalgun_glass', 'v_portalgun_glass'), ('portalgun_under', 'w_portalgun')):
    mat = bpy.data.materials.new(name); mat.use_nodes = True; tree = mat.node_tree
    t = tree.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{TEX}/{image}.png'); tree.nodes.active = t
    tree.links.new(t.outputs[0], next(x for x in tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    mat.use_backface_culling = True; mesh.materials.append(mat)
mesh.validate(clean_customdata=False)
skin = bpy.data.objects.new('Body', mesh); scene.collection.objects.link(skin); skin.parent = rig
weights = body.w.reshape(-1, len(kept))[first]
for name, c in column.items():
    group = skin.vertex_groups.new(name=short_name(name))
    for v in np.flatnonzero(weights[:, c] > .001): group.add([int(v)], float(weights[v, c]), 'REPLACE')
skin.modifiers.new('rig', 'ARMATURE').object = rig

points = {'muzzle': ('ValveBiped.Front_Cover', [0, 2.2, 2.8]), 'light': (ROOT, [.25, 5.45, 10.5])}
for a, tip in (('Arm1', [-1.25, .1, 1.06]), ('Arm2', [.1, -1.25, 1.]), ('Arm3', [-.1, -1.25, 1.05])): points[f'claw{a[-1]}'] = (f'ValveBiped.{a}_C', tip)

# every sequence becomes an action. Base is measured from where it idles, so the sway is still in there for whoever wants it.
names = [n for n, _ in nodes]; cover = names.index('ValveBiped.Front_Cover'); claw = {a: names.index(f'ValveBiped.Arm{a}_C') for a in (1, 2, 3)}
home = np.linalg.inv(world(nodes, read('idle')[1][0])[base])
rig.animation_data_create(); start = 1; report = {}
for name in SEQUENCES:
    seq = read(name)[1]; action = bpy.data.actions.new(name); action.use_fake_user = True
    rig.animation_data.action = action
    last = {}; tips = []
    for f, pose in enumerate(seq):
        w = world(nodes, pose); now = {}
        for k in kept:
            now[k] = bone_matrix(home @ w[k]); b = rig.pose.bones[short_name(nodes[k][0])]; b.rotation_mode = 'QUATERNION'
            up = nodes[k][1]
            local = now[k] if up not in now else now[up].inverted() @ now[k]
            bind = rest[k] if up not in rest else rest[up].inverted() @ rest[k]
            b.matrix_basis = bind.inverted() @ local
            if k in last and last[k].dot(b.rotation_quaternion) < 0: b.rotation_quaternion.negate()
            last[k] = b.rotation_quaternion.copy()
            for path in ('location', 'rotation_quaternion'): b.keyframe_insert(path, frame=f)
        tips.append([np.linalg.norm((np.linalg.inv(w[cover]) @ w[claw[a]] @ [*points[f'claw{a}'][1], 1])[:2] - [0, 2.2]) for a in (1, 2, 3)])
    if len(seq) == 1:
        for k in kept:
            for path in ('location', 'rotation_quaternion'): rig.pose.bones[short_name(nodes[k][0])].keyframe_insert(path, frame=1)
    action.use_cyclic = name in LOOPS
    tips = np.array(tips); report[name] = tips
    print(f'{name:10} {len(seq):3} frames, claw spread {tips[0].round(2)} -> {tips[-1].round(2)}, widest {tips.max(0).round(2)} tightest {tips.min(0).round(2)}')
rig.animation_data.action = None
for name in SEQUENCES:
    track = rig.animation_data.nla_tracks.new(); track.name = name
    strip = track.strips.new(name, 0, bpy.data.actions[name]); strip.name = name; track.mute = True
for b in rig.pose.bones: b.matrix_basis = Matrix()

os.makedirs(OUT, exist_ok=True)
def flat(m): return [float(x) for x in m]
json.dump({k: {'bone': short_name(b), 'gun': flat(((into @ ref[[x[0] for x in nodes].index(b)]) @ [*v, 1])[:3])} for k, (b, v) in points.items()}, open(f'{OUT}/points.json', 'w'))
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/portalgun.blend')
for t in rig.animation_data.nla_tracks: t.mute = False
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=f'{OUT}/PortalGun.fbx', use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False, mesh_smooth_type='OFF',
    bake_anim=True, bake_anim_use_nla_strips=True, bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0, axis_forward='-Z', axis_up='Y', path_mode='STRIP')
print('BUILT', len(mesh.vertices), 'verts', len(mesh.polygons), 'tris', len(arm.bones), 'bones', len(bpy.data.actions), 'actions, open edges left', len(open_edges(body.p)))
