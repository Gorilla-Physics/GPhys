# GPhys - Gorilla Physics
# Basically Garry's Mod in Gorilla Tag
#
# Copyright (C) 2024-2026  Rhosyn Celyn
# Lambda Reclamation / GPhys Team
# https://github.com/Gorilla-Physics
#
# This file is part of GPhys and is licensed under the GPhys License.
#
# You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
# wherever this code or assets are used, distributed, or modified.
#
# THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
# See the GPhys License for details.

# Builds the chainsaw monster's body in Blender, headless: a low-poly mesh on the gorilla rig's proportions, made of
# lofted body, head and arm shapes, with the faceplate and chest plate laid onto the surface and the eye sockets, nose
# and mouth cut with booleans. Skinned to the gorilla's bones by explicit per-part weights.
#
#   blender -b --factory-startup --python build_monster.py -- [--live DIR] [--preview DIR] [--out DIR] [--no-bake]
#
# Everything is built in the game's own numbers (x right, y up, z forward, metres, the gorilla body mesh's space), so
# nothing is converted on export; Blender is right-handed, so its renders come out mirrored unless the model is.

import argparse
import json
import math
import os
import sys
import time

import bmesh
import bpy
from mathutils import Matrix, Vector, noise
from mathutils.bvhtree import BVHTree


def parse_args():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--live', help='folder the live viewer watches')
    ap.add_argument('--preview', help='folder for preview renders')
    ap.add_argument('--out', help='folder for the exported model')
    ap.add_argument('--size', type=int, default=2048)
    ap.add_argument('--no-bake', action='store_true')
    ap.add_argument('--blend', help='save the finished scene here')
    ap.add_argument('--gorilla', default='C:/Users/Admin/GPhysUnity/Assets/GorillaTag/Ripped',
                    help='the ripped Gorilla Tag project folder (read only, for fitting and preview)')
    ap.add_argument('--step-pause', type=float, default=1.6, help='seconds to hold each step for the live viewer')
    return ap.parse_args(argv)


ARGS = parse_args()
STARTED = time.time()


def log(*a):
    print(f'[{time.time() - STARTED:6.1f}s]', *a, flush=True)



def V(x, y, z):
    return Vector((x, y, z))


def clamp01(t):
    return 0.0 if t < 0.0 else 1.0 if t > 1.0 else t


def smoothstep(a, b, x):
    if a == b:
        return 1.0 if x >= b else 0.0
    t = clamp01((x - a) / (b - a))
    return t * t * (3.0 - 2.0 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def smin(a, b, k):
    h = clamp01(.5 + .5 * (b - a) / k)
    return lerp(b, a, h) - k * h * (1.0 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def circle2(x, y, cx, cy, r):
    return math.hypot(x - cx, y - cy) - r


def ellipse2(x, y, cx, cy, rx, ry):
    return (math.hypot((x - cx) / rx, (y - cy) / ry) - 1.0) * min(rx, ry)


def pchip(xs, ys, x):
    """Monotone cubic through (xs, ys): smooth, and never overshoots the table."""
    n = len(xs)
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    h = [xs[i + 1] - xs[i] for i in range(n - 1)]
    d = [(ys[i + 1] - ys[i]) / h[i] for i in range(n - 1)]
    m = [0.0] * n
    m[0], m[-1] = d[0], d[-1]
    for i in range(1, n - 1):
        if d[i - 1] * d[i] <= 0:
            m[i] = 0.0
        else:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / d[i - 1] + w2 / d[i])
    i = 0
    while xs[i + 1] < x:
        i += 1
    t = (x - xs[i]) / h[i]
    t2, t3 = t * t, t * t * t
    return ((2 * t3 - 3 * t2 + 1) * ys[i] + (t3 - 2 * t2 + t) * h[i] * m[i] + (-2 * t3 + 3 * t2) * ys[i + 1]
            + (t3 - t2) * h[i] * m[i + 1])


def frame_from(ax, ay, az, c):
    m = Matrix.Identity(4)
    for r in range(3):
        m[r][0], m[r][1], m[r][2], m[r][3] = ax[r], ay[r], az[r], c[r]
    return m



JOINTS_L = {
    'body': (0.0, -.2224, -.0059), 'head': (0.0, .1750, -.0114),
    'shoulder.L': (-.0183, .1219, .0684), 'upper_arm.L': (-.1299, .1407, -.0267), 'forearm.L': (-.2336, -.2471, -.0885),
    'hand.L': (-.2714, -.6229, -.0336), 'palm.01.L': (-.2849, -.6761, -.0163),
    'f_index.01.L': (-.2937, -.7257, -.0096), 'f_index.02.L': (-.3021, -.7735, -.0092), 'f_index.03.L': (-.2989, -.8060, -.0093),
    'thumb.01.L': (-.2530, -.6695, .0183), 'thumb.02.L': (-.2528, -.6795, .0378), 'thumb.03.L': (-.2510, -.6860, .0512),
    'palm.02.L': (-.2869, -.6764, -.0362),
    'f_middle.01.L': (-.2911, -.7258, -.0504), 'f_middle.02.L': (-.2931, -.7667, -.0507), 'f_middle.03.L': (-.2921, -.8010, -.0505),
}

BONES = ['body', 'head', 'shoulder.L', 'upper_arm.L', 'forearm.L', 'hand.L', 'palm.01.L', 'f_index.01.L', 'f_index.02.L',
         'f_index.03.L', 'thumb.01.L', 'thumb.02.L', 'thumb.03.L', 'palm.02.L', 'f_middle.01.L', 'f_middle.02.L', 'f_middle.03.L',
         'shoulder.R', 'upper_arm.R', 'forearm.R', 'hand.R', 'palm.01.R', 'f_index.01.R', 'f_index.02.R', 'f_index.03.R',
         'thumb.01.R', 'thumb.02.R', 'thumb.03.R', 'palm.02.R', 'f_middle.01.R', 'f_middle.02.R', 'f_middle.03.R']


def J(name):
    if name in JOINTS_L:
        return V(*JOINTS_L[name])
    x, y, z = JOINTS_L[name[:-2] + '.L']
    return V(-x, y, z)



REGIONS = ['Plate', 'Socket', 'Lens', 'Metal', 'Chrome', 'Hose', 'Flesh', 'Blood', 'GT body', 'GT face', 'Shell', 'Bar', 'Glass',
           'Chain']
PREVIEW = {
    'Plate': (.86, .85, .82), 'Socket': (.02, .02, .022), 'Lens': (1.0, .1, .05), 'Metal': (.22, .22, .24),
    'Chrome': (.62, .62, .65), 'Hose': (.05, .05, .055), 'Flesh': (.32, .04, .035), 'Blood': (.36, .02, .02),
    'Shell': (.84, .83, .8), 'Bar': (.45, .46, .49), 'Glass': (.05, .07, .09), 'Chain': (.3, .3, .32),
}
MATS = {}


def material(name, colour, rough=.7, metal=0.0, emit=0.0, image=None):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (colour[0], colour[1], colour[2], 1.0)
    m.roughness, m.metallic = rough, metal
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (colour[0], colour[1], colour[2], 1.0)
    bsdf.inputs['Roughness'].default_value = rough
    bsdf.inputs['Metallic'].default_value = metal
    if emit:
        bsdf.inputs['Emission Color'].default_value = (colour[0], colour[1], colour[2], 1.0)
        bsdf.inputs['Emission Strength'].default_value = emit
    if image:
        tex = nt.nodes.new('ShaderNodeTexImage')
        tex.image = image
        tex.interpolation = 'Closest'
        nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
        nt.links.new(tex.outputs['Alpha'], bsdf.inputs['Alpha'])
        m.surface_render_method = 'DITHERED'
        m.use_backface_culling = False
    return m


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for r in PREVIEW:
        c = PREVIEW[r]
        MATS[r] = material('M_' + r, c, .35 if r in ('Chrome', 'Lens') else .65, .8 if r in ('Chrome', 'Metal', 'Bar') else 0.0,
                           6.0 if r == 'Lens' else 0.0)
    for name, c in GT_COLOURS.items():
        MATS[name] = material(name, c, .85)
    atlas = os.path.join(ARGS.gorilla, 'Texture2D', 'gorillachestface_lipflap_atlas.png')
    image = bpy.data.images.load(atlas) if os.path.exists(atlas) else None
    if image:
        image.pack()
    MATS['GT face sheet'] = material('GT face sheet', (1, 1, 1), .8, image=image)
    scene = bpy.context.scene
    for name in ('Monster', 'Cutters'):
        c = bpy.data.collections.new(name)
        scene.collection.children.link(c)
    bpy.data.collections['Cutters'].hide_render = True


def collection(name):
    return bpy.data.collections[name]


class Part:
    """One piece of the model: an object, and how its vertices are weighted to the bones."""

    def __init__(self, obj, weights, sharp=math.radians(42)):
        self.obj = obj
        self.weights = weights
        self.sharp = sharp
        self.vertex_weights = None


PARTS = []


def add_part(obj, weights, sharp=math.radians(42)):
    PARTS.append(Part(obj, weights, sharp))
    return obj


def new_object(name, mesh, region, cutter=False):
    obj = bpy.data.objects.new(name, mesh)
    collection('Cutters' if cutter else 'Monster').objects.link(obj)
    mesh.materials.clear()
    mesh.materials.append(MATS[region])
    return obj


def mesh_from(name, verts, faces):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.validate()
    me.update()
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    return me


def mesh_from_bm(name, bm):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return me


def apply_modifiers(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    ev = obj.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
    old = obj.data
    obj.modifiers.clear()
    obj.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)


def boolean(target, cutter, op='DIFFERENCE'):
    m = target.modifiers.new('bool', 'BOOLEAN')
    m.operation = op
    m.object = cutter
    m.solver = 'EXACT'
    m.material_mode = 'TRANSFER'
    m.use_self = False
    m.use_hole_tolerant = False
    apply_modifiers(target)


def duplicate(obj, name, cutter=True):
    o = obj.copy()
    o.data = obj.data.copy()
    o.name = name
    o.modifiers.clear()
    collection('Cutters' if cutter else 'Monster').objects.link(o)
    return o


def remove(obj):
    me = obj.data
    bpy.data.objects.remove(obj, do_unlink=True)
    if me and me.users == 0:
        bpy.data.meshes.remove(me)


def checkpoint(label, play=None):
    """Saves a snapshot for the live viewer: only the Monster collection is shown there. play: (first, last frame) of
    a timeline for it to loop."""
    log('step:', label)
    if not ARGS.live:
        return
    time.sleep(ARGS.step_pause)
    os.makedirs(ARGS.live, exist_ok=True)
    tmp = os.path.join(ARGS.live, 'live_tmp.blend')
    dst = os.path.join(ARGS.live, 'live.blend')
    bpy.ops.wm.save_as_mainfile(filepath=tmp, copy=True, compress=False, check_existing=False)
    for _ in range(40):
        try:
            os.replace(tmp, dst)
            break
        except PermissionError:
            time.sleep(.1)
    status(label, play=play)


def status(label, shading='MATERIAL', play=None):
    if not ARGS.live:
        return
    os.makedirs(ARGS.live, exist_ok=True)
    tmp = os.path.join(ARGS.live, 'status_tmp.json')
    with open(tmp, 'w', encoding='utf-8') as f:
        json.dump({'label': label, 'shading': shading, 'time': time.strftime('%H:%M:%S'), 'play': play, 'fps': SAW_FPS}, f)
    for _ in range(40):
        try:
            os.replace(tmp, os.path.join(ARGS.live, 'status.json'))
            break
        except PermissionError:
            time.sleep(.1)



def tube_rings(pts, rs, n, flat=1.0, up=None, cap0=True, cap1=True, capsegs=5, twist_ref=None):
    """A loft round a path: rings of n vertices, closed with round caps. Returns verts, faces."""
    count = len(pts)
    tans = []
    for i in range(count):
        a = pts[max(i - 1, 0)]
        b = pts[min(i + 1, count - 1)]
        tans.append((b - a).normalized())
    hint = up if up is not None else V(0, 0, 1)
    if abs(hint.dot(tans[0])) > .9:
        hint = V(1, 0, 0)
    nrm = (hint - tans[0] * hint.dot(tans[0])).normalized()
    frames = []
    for i in range(count):
        t = tans[i]
        nrm = (nrm - t * nrm.dot(t)).normalized()
        frames.append((nrm.copy(), t.cross(nrm).normalized()))
    verts, rings = [], []

    def ring(c, r, nv, bv):
        start = len(verts)
        for k in range(n):
            a = 2 * math.pi * k / n
            verts.append(c + nv * (math.cos(a) * r) + bv * (math.sin(a) * r * flat))
        rings.append(start)

    pole0 = pole1 = None
    if cap0:
        t0, (n0, b0), r0 = tans[0], frames[0], rs[0]
        pole0 = len(verts)
        verts.append(pts[0] - t0 * r0)
        for k in range(capsegs - 1, 0, -1):
            phi = k / capsegs * math.pi / 2
            ring(pts[0] - t0 * (r0 * math.sin(phi)), r0 * math.cos(phi), n0, b0)
    for i in range(count):
        ring(pts[i], rs[i], *frames[i])
    if cap1:
        t1, (n1, b1), r1 = tans[-1], frames[-1], rs[-1]
        for k in range(1, capsegs):
            phi = k / capsegs * math.pi / 2
            ring(pts[-1] + t1 * (r1 * math.sin(phi)), r1 * math.cos(phi), n1, b1)
        pole1 = len(verts)
        verts.append(pts[-1] + t1 * r1)
    faces = []
    for j in range(len(rings) - 1):
        a, b = rings[j], rings[j + 1]
        for k in range(n):
            k2 = (k + 1) % n
            faces.append((a + k, a + k2, b + k2, b + k))
    if pole0 is not None:
        a = rings[0]
        for k in range(n):
            faces.append((pole0, a + (k + 1) % n, a + k))
    else:
        faces.append(tuple(rings[0] + k for k in range(n)))
    if pole1 is not None:
        a = rings[-1]
        for k in range(n):
            faces.append((a + k, a + (k + 1) % n, pole1))
    else:
        faces.append(tuple(rings[-1] + k for k in range(n)))
    return verts, faces


def resample(path, step):
    """Even points along a polyline, with the fractional index of each in the original path."""
    seg = [(path[i + 1] - path[i]).length for i in range(len(path) - 1)]
    total = sum(seg)
    count = max(2, int(total / step) + 1)
    out, us = [], []
    for s in range(count):
        d = total * s / (count - 1)
        i = 0
        while i < len(seg) - 1 and d > seg[i]:
            d -= seg[i]
            i += 1
        t = clamp01(d / seg[i]) if seg[i] > 0 else 0.0
        out.append(path[i].lerp(path[i + 1], t))
        us.append(i + t)
    return out, us


def chaikin(path, iterations=2):
    for _ in range(iterations):
        new = [path[0]]
        for i in range(len(path) - 1):
            a, b = path[i], path[i + 1]
            new.append(a.lerp(b, .25))
            new.append(a.lerp(b, .75))
        new.append(path[-1])
        path = new
    return path


def polyline_u(p, pts):
    """Where p projects onto a polyline, as a fractional index (segment i at u = i .. i + 1)."""
    best, bu = 1e9, 0.0
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        ab = b - a
        t = clamp01((p - a).dot(ab) / max(ab.length_squared, 1e-12))
        d = (a + ab * t - p).length
        if d < best:
            best, bu = d, i + t
    return bu


def chain_weights(u, bones, blend=.15):
    """Weights along a chain of bones joined at u = 1, 2, ...: each bone owns its span, blending at the joints."""
    s = [1.0] + [smoothstep(k - blend, k + blend, u) for k in range(1, len(bones))] + [0.0]
    out = {}
    for k, bone in enumerate(bones):
        w = s[k] - s[k + 1]
        if w > 1e-4:
            out[bone] = out.get(bone, 0.0) + w
    return out


def prism(name, poly, z0, z1, region, cutter=True):
    """A 2D outline in xy, extruded along z from z0 to z1."""
    n = len(poly)
    verts = [V(x, y, z0) for x, y in poly] + [V(x, y, z1) for x, y in poly]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    for k in range(n):
        k2 = (k + 1) % n
        faces.append((k, k2, n + k2, n + k))
    return new_object(name, mesh_from(name, verts, faces), region, cutter)


def star_outline(sdf, cx, cy, n=200, rmax=.35):
    """The outline of a 2D shape (sdf < 0 inside) that every ray from (cx, cy) leaves once."""
    pts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        dx, dy = math.cos(a), math.sin(a)
        lo, hi = 0.0, rmax
        for _ in range(32):
            mid = (lo + hi) * .5
            if sdf(cx + dx * mid, cy + dy * mid) < 0:
                lo = mid
            else:
                hi = mid
        pts.append((cx + dx * lo, cy + dy * lo))
    return pts


def ellipse_outline(cx, cy, rx, ry, n=48):
    return [(cx + rx * math.cos(2 * math.pi * k / n), cy + ry * math.sin(2 * math.pi * k / n)) for k in range(n)]


def box(name, c, half, region, axes=None, bevel=0.0, segments=2, cutter=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    for v in bm.verts:
        v.co = V(v.co.x * half[0], v.co.y * half[1], v.co.z * half[2])
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type='OFFSET', segments=segments, profile=.5,
                        affect='EDGES', clamp_overlap=True)
    ax, ay, az = axes if axes else (V(1, 0, 0), V(0, 1, 0), V(0, 0, 1))
    bmesh.ops.transform(bm, matrix=frame_from(ax, ay, az, c), verts=bm.verts)
    return new_object(name, mesh_from_bm(name, bm), region, cutter)


def cylinder(name, a, b, r, region, r2=None, n=16, bevel=0.0, cutter=False):
    d = b - a
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=n, radius1=r, radius2=r if r2 is None else r2,
                          depth=d.length)
    if bevel > 0:
        rims = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 1.0]
        bmesh.ops.bevel(bm, geom=rims, offset=bevel, offset_type='OFFSET', segments=2, profile=.5, affect='EDGES',
                        clamp_overlap=True)
    rot = V(0, 0, 1).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((a + b) * .5) @ rot, verts=bm.verts)
    return new_object(name, mesh_from_bm(name, bm), region, cutter)


def ellipsoid(name, c, size, region, axes=None, u=24, v=14, cutter=False):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=1.0)
    for vert in bm.verts:
        vert.co = V(vert.co.x * size[0], vert.co.y * size[1], vert.co.z * size[2])
    ax, ay, az = axes if axes else (V(1, 0, 0), V(0, 1, 0), V(0, 0, 1))
    bmesh.ops.transform(bm, matrix=frame_from(ax, ay, az, c), verts=bm.verts)
    return new_object(name, mesh_from_bm(name, bm), region, cutter)


def torus(name, c, axis, big, small, region, n=32, m=10):
    axis = axis.normalized()
    hint = V(0, 0, 1) if abs(axis.z) < .9 else V(1, 0, 0)
    e1 = axis.cross(hint).normalized()
    e2 = axis.cross(e1).normalized()
    verts, faces = [], []
    for i in range(n):
        a = 2 * math.pi * i / n
        radial = e1 * math.cos(a) + e2 * math.sin(a)
        for j in range(m):
            b = 2 * math.pi * j / m
            verts.append(c + radial * (big + small * math.cos(b)) + axis * (small * math.sin(b)))
    for i in range(n):
        for j in range(m):
            i2, j2 = (i + 1) % n, (j + 1) % m
            faces.append((i * m + j, i2 * m + j, i2 * m + j2, i * m + j2))
    return new_object(name, mesh_from(name, verts, faces), region)


def tube(name, path, radii, region, n=16, step=.008, flat=1.0, up=None, cap0=True, cap1=True, smooth=0):
    """A tube along control points, radius interpolated by control index."""
    if smooth:
        path = chaikin(path, smooth)
    pts, us = resample(path, step)
    xs = list(range(len(radii)))
    scale = (len(radii) - 1) / max(len(path) - 1, 1)
    rs = [pchip(xs, radii, u * scale) for u in us]
    verts, faces = tube_rings(pts, rs, n, flat, up, cap0, cap1)
    return new_object(name, mesh_from(name, verts, faces), region)


def ray_z(bvh, x, y, z_from=.6):
    hit = bvh.ray_cast(V(x, y, z_from), V(0, 0, -1))
    return hit[0].z if hit[0] is not None else None


def object_bvh(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    return bvh



def w_trunk(p):
    h = smoothstep(.1, .165, p.y)
    return {'head': h, 'body': 1.0 - h}


def w_rigid(bone):
    return lambda p: {bone: 1.0}


def w_arm(side):
    u_, f_, h_ = J('upper_arm.' + side), J('forearm.' + side), J('hand.' + side)
    chain = [u_, f_, h_, h_ + (h_ - f_).normalized() * .2]
    bones = ['upper_arm.' + side, 'forearm.' + side, 'hand.' + side]
    return lambda p: chain_weights(polyline_u(p, chain), bones, .12)


def w_chain(points, bones, blend=.2):
    return lambda p: chain_weights(polyline_u(p, points), bones, blend)





GT = {}
SAW_SIDE_GONE = {'forearm.R', 'hand.R', 'palm.01.R', 'palm.02.R', 'f_index.01.R', 'f_index.02.R', 'f_index.03.R', 'thumb.01.R',
                 'thumb.02.R', 'thumb.03.R', 'f_middle.01.R', 'f_middle.02.R', 'f_middle.03.R'}
ARM_CHILD = {'upper_arm.L': 'forearm.L', 'forearm.L': 'hand.L', 'upper_arm.R': 'forearm.R', 'forearm.R': 'hand.R'}
BODY_SLIM, TORSO_Z = .85, -.046
CUT_WEIGHT = .5
GT_COLOURS = {'GT body': (.1, .1, .115), 'GT chest': (.4, .4, .42), 'GT face': (.42, .42, .44)}


def load_gorilla():
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import unity_mesh
    body = unity_mesh.load(os.path.join(ARGS.gorilla, 'Mesh', 'gorilla_3.asset'))
    face = unity_mesh.load(os.path.join(ARGS.gorilla, 'Mesh', 'gorillaface_new.asset'))
    if len(body.bindposes) != len(BONES):
        raise RuntimeError(f'the gorilla mesh has {len(body.bindposes)} bones, not {len(BONES)}')
    for i, b in enumerate(body.bindposes):
        t = Matrix(b).inverted().translation
        JOINTS_L[BONES[i]] = (t.x, t.y, t.z)
    GT.update(body=body, face=face)
    log(f'gorilla: {len(body.positions)} vertices, {sum(len(s) for s in body.submeshes)} triangles')


def slim_point(p, bone):
    """How the monster's body narrows the gorilla: the torso towards its middle, each arm bone towards its own axis."""
    if bone == 'body':
        return V(p.x * BODY_SLIM, p.y, TORSO_Z + (p.z - TORSO_Z) * BODY_SLIM)
    if bone in ARM_CHILD:
        a = J(bone)
        d = J(ARM_CHILD[bone]) - a
        c = a + d * ((p - a).dot(d) / d.length_squared)
        return c + (p - c) * BODY_SLIM
    return p.copy()


def slim_normal(n, p, bone):
    if bone == 'body':
        return V(n.x / BODY_SLIM, n.y, n.z / BODY_SLIM)
    if bone in ARM_CHILD:
        d = (J(ARM_CHILD[bone]) - J(bone)).normalized()
        along = d * n.dot(d)
        return along + (n - along) / BODY_SLIM
    return n.copy()


def head_weight(i):
    body = GT['body']
    return sum(w for b, w in zip(body.bone_indices[i], body.bone_weights[i]) if b == 1)


def cut_triangle(t):
    """Whether a gorilla triangle is taken off for the torn half-face. MonsterBody (C#) decides exactly the same way."""
    pos = GT['body'].positions
    if any(head_weight(i) < CUT_HEAD_WEIGHT or pos[i][2] < CUT_MIN_Z for i in t):
        return False
    return tri_hits_poly([(pos[i][0], pos[i][1]) for i in t], OUTLINE)


def build_gorilla(slim, drop_forearm, cut_face=False):
    """The gorilla as the game draws it (preview only): body, the lighter chest and face patches, and its face."""
    body = GT['body']
    verts, normals = [], []
    for i, pos in enumerate(body.positions):
        p, n = V(*pos), V(*body.normals[i])
        if slim:
            ws = body.bone_weights[i]
            total = sum(ws) or 1.0
            q, m = V(0, 0, 0), V(0, 0, 0)
            for b, w in zip(body.bone_indices[i], ws):
                if w > 0:
                    q += slim_point(p, BONES[b]) * (w / total)
                    m += slim_normal(n, p, BONES[b]) * (w / total)
            p, n = q, m
        verts.append(p)
        normals.append(n.normalized())

    def gone(i):
        return sum(w for b, w in zip(body.bone_indices[i], body.bone_weights[i]) if BONES[b] in SAW_SIDE_GONE)

    faces, mats = [], []
    for s, tris in enumerate(body.submeshes):
        for t in tris:
            if drop_forearm and (gone(t[0]) + gone(t[1]) + gone(t[2])) / 3 > CUT_WEIGHT:
                continue
            if cut_face and cut_triangle(t):
                continue
            faces.append(t)
            mats.append(min(s, 2))
    me = bpy.data.meshes.new('Gorilla (game mesh, preview only)')
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    for i, poly in enumerate(me.polygons):
        poly.material_index = mats[i]
        poly.use_smooth = True
    uv = me.uv_layers.new(name='UV')
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv.data[li].uv = body.uvs[me.loops[li].vertex_index]
    me.normals_split_custom_set_from_vertices([tuple(n) for n in normals])
    obj = bpy.data.objects.new(me.name, me)
    collection('Monster').objects.link(obj)
    for name in ('GT body', 'GT chest', 'GT face'):
        me.materials.append(MATS[name])
    GT['mesh'] = obj

    face = GT['face']
    fverts = [V(x, z - 1.483, -y) for x, y, z in face.positions]
    ftris = []
    for t in face.submeshes[0]:
        if cut_face:
            cx = sum(fverts[i].x for i in t) / 3
            cy = sum(fverts[i].y for i in t) / 3
            if point_in_poly(cx, cy, OUTLINE):
                continue
        ftris.append(t)
    fme = bpy.data.meshes.new('Gorilla face (game mesh, preview only)')
    fme.from_pydata([tuple(v) for v in fverts], [], ftris)
    fme.update()
    fuv = fme.uv_layers.new(name='UV')
    for poly in fme.polygons:
        poly.use_smooth = True
        for li in poly.loop_indices:
            fuv.data[li].uv = face.uvs[fme.loops[li].vertex_index]
    fobj = bpy.data.objects.new(fme.name, fme)
    collection('Monster').objects.link(fobj)
    fme.materials.append(MATS['GT face sheet'])
    GT['face_obj'] = fobj
    return obj


def replace_gorilla(slim, drop_forearm, cut_face=False):
    for key in ('mesh', 'face_obj'):
        if key in GT:
            remove(GT.pop(key))
    return build_gorilla(slim, drop_forearm, cut_face)


def head_bvh():
    """The gorilla's head as it is before anything is cut from it (the head is not slimmed)."""
    body = GT['body']
    tris = [t for s in body.submeshes for t in s]
    return BVHTree.FromPolygons([V(*p) for p in body.positions], tris)


def surface(bvh, x, y):
    """The gorilla's surface straight behind (x, y), seen from the front: point and normal."""
    hit, normal, _, _ = bvh.ray_cast(V(x, y, .6), V(0, 0, -1))
    if hit is None:
        return None, None
    return hit, normal



EYE_L = (-.045, .288)
SOCKET_R = (.024, .026)
RING_R = (.034, .036)
INDENT = .013
RING_RAISE = .0045
SOCKET_DEEP = .011
HEAD_C = V(0.0, .27, -.01)
CUT_HEAD_WEIGHT, CUT_MIN_Z = .99, .03
OUTLINE = []


def plate_mask(x, y):
    ex, ey = EYE_L
    m = smin(circle2(x, y, ex, ey, .058), ellipse2(x, y, -.047, .338, .058, .052), .026)
    m = smin(m, ellipse2(x, y, -.074, .25, .03, .045), .02)
    m = smax(m, x - broken_edge(y), .0015)
    m = smax(m, y - .376, .01)
    m = smax(m, -.098 - x + max(0.0, y - .33) * .5, .008)
    bottom = .222 + .04 * smoothstep(-.07, -.02, x)
    return smax(m, bottom - y, .004)


def broken_edge(y):
    """Where the skin tore near the middle: a ragged, splintered line."""
    t = (y - .15) / .026
    saw = abs((t % 2.0) - 1.0) * 2.0 - 1.0
    return .004 + saw * .006 + noise.noise(V(1.3, y * 60, .4)) * .004


def point_in_poly(x, y, poly):
    inside = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            inside = not inside
        j = i
    return inside


def _cross(o, a, b):
    return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])


def segments_cross(p1, p2, q1, q2):
    d1, d2 = _cross(q1, q2, p1), _cross(q1, q2, p2)
    d3, d4 = _cross(p1, p2, q1), _cross(p1, p2, q2)
    return (d1 > 0) != (d2 > 0) and (d3 > 0) != (d4 > 0)


def point_in_tri(p, a, b, c):
    d1, d2, d3 = _cross(a, b, p), _cross(b, c, p), _cross(c, a, p)
    return not ((d1 < 0 or d2 < 0 or d3 < 0) and (d1 > 0 or d2 > 0 or d3 > 0))


def tri_hits_poly(tri, poly):
    a, b, c = tri
    if any(point_in_poly(x, y, poly) for x, y in tri):
        return True
    if any(point_in_tri(p, a, b, c) for p in poly):
        return True
    n = len(poly)
    for e1, e2 in ((a, b), (b, c), (c, a)):
        for k in range(n):
            if segments_cross(e1, e2, poly[k], poly[(k + 1) % n]):
                return True
    return False


def poly_distance(x, y, poly):
    """Signed distance to the outline: negative inside."""
    best = 1e9
    n = len(poly)
    for k in range(n):
        ax, ay = poly[k]
        bx, by = poly[(k + 1) % n]
        dx, dy = bx - ax, by - ay
        t = clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy + 1e-12))
        best = min(best, math.hypot(ax + dx * t - x, ay + dy * t - y))
    return -best if point_in_poly(x, y, poly) else best


def make_outline():
    ex, ey = EYE_L
    OUTLINE[:] = [(round(x, 5), round(y, 5)) for x, y in star_outline(plate_mask, ex - .01, ey, 64, .3)]


def radial(p):
    return (p - HEAD_C).normalized()


def build_skin_patch():
    """The gorilla's own skin round the tear: its cut triangles again, clipped to the torn edge, drawn in-game with the
    gorilla's own materials (their UVs carried over), so the skin meets the rest of the face without a seam."""
    from mathutils.geometry import delaunay_2d_cdt
    body = GT['body']
    cut = []
    for s, tris in enumerate(body.submeshes):
        for t in tris:
            if cut_triangle(t):
                cut.append((s, t))
    pts, edges, key = [], [], {}

    def add(x, y):
        k = (round(x, 6), round(y, 6))
        if k not in key:
            key[k] = len(pts)
            pts.append(Vector((x, y)))
        return key[k]

    for s, t in cut:
        ids = [add(body.positions[i][0], body.positions[i][1]) for i in t]
        edges += [(ids[0], ids[1]), (ids[1], ids[2]), (ids[2], ids[0])]
    o = [add(x, y) for x, y in OUTLINE]
    edges += [(o[k], o[(k + 1) % len(o)]) for k in range(len(o))]
    out = delaunay_2d_cdt(pts, edges, [], 0, 1e-7)
    cverts, ctris = out[0], out[2]

    tri2d = [[(body.positions[i][0], body.positions[i][1]) for i in t] for s, t in cut]
    verts, faces, corner_uv, mats = [], [], [], []
    for ct in ctris:
        cx = sum(cverts[i].x for i in ct) / 3
        cy = sum(cverts[i].y for i in ct) / 3
        if point_in_poly(cx, cy, OUTLINE):
            continue
        src = next((k for k, tr in enumerate(tri2d) if point_in_tri((cx, cy), *tr)), None)
        if src is None:
            continue
        s, t = cut[src]
        (ax, ay), (bx, by), (qx, qy) = tri2d[src]
        det = (by - qy) * (ax - qx) + (qx - bx) * (ay - qy)
        face = []
        for i in ct:
            x, y = cverts[i].x, cverts[i].y
            l1 = ((by - qy) * (x - qx) + (qx - bx) * (y - qy)) / det
            l2 = ((qy - ay) * (x - qx) + (ax - qx) * (y - qy)) / det
            l3 = 1 - l1 - l2
            P = [V(*body.positions[j]) for j in t]
            U = [Vector(body.uvs[j]) for j in t]
            face.append(len(verts))
            verts.append(P[0] * l1 + P[1] * l2 + P[2] * l3)
            corner_uv.append(U[0] * l1 + U[1] * l2 + U[2] * l3)
        faces.append(tuple(face))
        mats.append(0 if s == 0 else 1)
    me = bpy.data.meshes.new('Skin round the tear')
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    for poly in me.polygons:
        if poly.normal.dot(radial(poly.center)) < 0:
            poly.flip()
    me.update()
    uv = me.uv_layers.new(name='UV')
    for poly in me.polygons:
        poly.material_index = mats[poly.index]
        poly.use_smooth = False
        for li in poly.loop_indices:
            uv.data[li].uv = corner_uv[me.loops[li].vertex_index]
    obj = bpy.data.objects.new(me.name, me)
    collection('Monster').objects.link(obj)
    me.materials.append(MATS['GT body'])
    me.materials.append(MATS['GT face'])
    add_part(obj, w_rigid('head'), math.radians(1))
    log(f'skin patch: {len(cut)} gorilla triangles taken off, {len(faces)} put back round the tear')

    bverts = [v + radial(v) * .0007 for v in verts]
    bme = bpy.data.meshes.new('Blood round the tear')
    bme.from_pydata([tuple(v) for v in bverts], [], faces)
    bme.update()
    for poly in bme.polygons:
        if poly.normal.dot(radial(poly.center)) < 0:
            poly.flip()
    xs, ys = [v.x for v in verts], [v.y for v in verts]
    GT['blood_box'] = (min(xs), min(ys), max(xs), max(ys))
    buv = bme.uv_layers.new(name='UV')
    for poly in bme.polygons:
        for li in poly.loop_indices:
            co = bme.vertices[bme.loops[li].vertex_index].co
            buv.data[li].uv = blood_uv(co.x, co.y)
    bobj = bpy.data.objects.new(bme.name, bme)
    collection('Monster').objects.link(bobj)
    bme.materials.append(MATS['Blood'])
    add_part(bobj, w_rigid('head'), math.radians(1))


def blood_uv(x, y):
    x0, y0, x1, y1 = GT['blood_box']
    tx, ty, tw, th = TILES['Blood']
    s = max(x1 - x0, y1 - y0)
    return ((tx + 1 + (x - x0) / s * (tw - 2)) / ATLAS, (ty + 1 + (y - y0) / s * (th - 2)) / ATLAS)


def build_half_face():
    from mathutils.geometry import delaunay_2d_cdt
    bvh = head_bvh()
    ex, ey = EYE_L
    outline = OUTLINE
    for x, y in outline:
        if surface(bvh, x, y)[0] is None:
            raise RuntimeError(f'the torn edge leaves the gorilla\'s face at ({x:.3f}, {y:.3f})')
    socket = ellipse_outline(ex, ey, SOCKET_R[0], SOCKET_R[1], 14)
    ring = ellipse_outline(ex, ey, RING_R[0], RING_R[1], 14)
    inner = []
    step = .016
    xs, ys = [p[0] for p in outline], [p[1] for p in outline]
    y = min(ys) + step * .5
    while y < max(ys):
        x = min(xs) + step * .5
        while x < max(xs):
            ok = point_in_poly(x, y, outline) and poly_distance(x, y, outline) < -.006
            ok = ok and math.hypot((x - ex) / (RING_R[0] + .007), (y - ey) / (RING_R[1] + .007)) > 1.0
            if ok:
                inner.append((x, y))
            x += step
        y += step * .87
    pts = list(outline) + socket + ring + inner
    n0, n1 = len(outline), len(outline) + len(socket)
    edges = [(n0 + k, n0 + (k + 1) % len(socket)) for k in range(len(socket))]
    edges += [(n1 + k, n1 + (k + 1) % len(ring)) for k in range(len(ring))]
    out = delaunay_2d_cdt([Vector(p) for p in pts], edges, [list(range(n0))], 1, 1e-7)
    cverts, ctris = out[0], out[2]
    tris = []
    for t in ctris:
        cx = sum(cverts[i].x for i in t) / 3
        cy = sum(cverts[i].y for i in t) / 3
        if math.hypot((cx - ex) / SOCKET_R[0], (cy - ey) / SOCKET_R[1]) < 1.0:
            continue
        tris.append(tuple(t))

    def depth(x, y):
        e = math.hypot((x - ex) / RING_R[0], (y - ey) / RING_R[1])
        return INDENT - RING_RAISE * smoothstep(1.2, 1.0, e)

    def sunk(x, y, d):
        hit, _ = surface(bvh, x, y)
        if hit is None:
            hit = V(x, y, .1)
        return hit - radial(hit) * d

    verts, faces = [], []
    index = {}
    for i, c in enumerate(cverts):
        index[i] = len(verts)
        verts.append(sunk(c.x, c.y, depth(c.x, c.y)))
    faces += [tuple(index[i] for i in t) for t in tris]

    def near(x, y):
        return index[min(range(len(cverts)), key=lambda i: (cverts[i].x - x) ** 2 + (cverts[i].y - y) ** 2)]

    top = []
    for x, y in outline:
        top.append(len(verts))
        verts.append(sunk(x, y, -.0003))
    flesh_faces = []
    for k in range(len(outline)):
        k2 = (k + 1) % len(outline)
        a, b = near(*outline[k]), near(*outline[k2])
        flesh_faces.append(len(faces))
        faces.append((top[k], top[k2], b, a))
    floor = []
    for x, y in socket:
        floor.append(len(verts))
        verts.append(sunk(x, y, INDENT + SOCKET_DEEP))
    socket_faces = []
    for k in range(len(socket)):
        k2 = (k + 1) % len(socket)
        a, b = near(*socket[k]), near(*socket[k2])
        socket_faces.append(len(faces))
        faces.append((a, b, floor[k2], floor[k]))
    socket_faces.append(len(faces))
    faces.append(tuple(floor))

    hme = bpy.data.meshes.new('Robotic half-face')
    hme.from_pydata([tuple(v) for v in verts], [], faces)
    hme.validate()
    hme.update()
    obj = new_object('Robotic half-face', hme, 'Plate')
    me = obj.data
    me.materials.append(MATS['Socket'])
    me.materials.append(MATS['Flesh'])
    for poly in me.polygons:
        c = poly.center
        e = max(math.hypot((me.vertices[i].co.x - ex) / RING_R[0], (me.vertices[i].co.y - ey) / RING_R[1]) for i in poly.vertices)
        if e < 1.03:
            poly.material_index = 1
        elif any(i >= len(cverts) and i < len(cverts) + len(outline) for i in poly.vertices):
            poly.material_index = 2
    for poly in me.polygons:
        c, n = poly.center, poly.normal
        wall = poly.material_index == 2 or (poly.material_index == 1 and abs(n.dot(radial(c))) < .5)
        want = (n.x * (ex - c.x) + n.y * (ey - c.y)) > 0 if wall else n.dot(radial(c)) > 0
        if not want:
            poly.flip()
    me.update()
    add_part(obj, w_rigid('head'), math.radians(35))

    floor_c = sum((verts[i] for i in floor), V(0, 0, 0)) / len(floor)
    pupil = floor_c + V(.004, -.003, 0) + radial(floor_c) * .0045
    GT['pupil'] = pupil
    add_part(ellipsoid('Red pupil', pupil, (.0072, .0072, .005), 'Lens', u=10, v=6), w_rigid('head'))
    for i, (x, y) in enumerate([(-.09, .3), (-.07, .372), (-.075, .245), (-.016, .36)]):
        if poly_distance(x, y, outline) > -.008:
            continue
        base = sunk(x, y, INDENT + .0005)
        n = radial(base)
        add_part(cylinder(f'Rivet {i}', base, base + n * .0032, .0042, 'Chrome', r2=.0034, n=6), w_rigid('head'))
    return obj



def upper_arm_end_radius(side):
    """How thick the slimmed upper arm is where the forearm used to start: the cuff fits it."""
    body, obj = GT['body'], GT['mesh']
    u_, f_ = J('upper_arm.' + side), J('forearm.' + side)
    d = (f_ - u_).normalized()
    up = BONES.index('upper_arm.' + side)
    rs = []
    for i, v in enumerate(obj.data.vertices):
        bi, ws = body.bone_indices[i], body.bone_weights[i]
        w = sum(wt for b, wt in zip(bi, ws) if b == up)
        if w < .6:
            continue
        p = v.co
        t = (p - u_).dot(d)
        if (f_ - u_).length - .09 < t < (f_ - u_).length - .02:
            c = u_ + d * t
            rs.append((p - c).length)
    return (sum(rs) / len(rs)) if rs else .06


def build_hydraulics():
    u_, f, h = J('upper_arm.R'), J('forearm.R'), J('hand.R')
    up_dir = (f - u_).normalized()
    r_end = upper_arm_end_radius('R')
    log(f'upper arm end radius {r_end:.3f}')
    add_part(torus('Elbow cuff', f - up_dir * .03, up_dir, r_end + .002, .0085, 'Metal', n=12, m=6), w_rigid('upper_arm.R'))
    add_part(cylinder('Elbow sleeve', f - up_dir * .045, f - up_dir * .012, r_end * .97, 'Metal', r2=r_end * .86, n=12, bevel=.002),
             w_rigid('upper_arm.R'))

    d = (h - f).normalized()
    outward = V(1, 0, 0)
    outward = (outward - d * outward.dot(d)).normalized()
    back = d.cross(outward)
    if back.z > 0:
        back = -back
    length = (h - f).length
    fore, hand = 'forearm.R', 'hand.R'
    A = (outward, d, back)
    add_part(ellipsoid('Elbow ball', f, (.052, .052, .052), 'Chrome', u=12, v=8), w_rigid(fore))
    add_part(box('Elbow block', f + d * .08, (.056, .034, .05), 'Metal', axes=A, bevel=.008, segments=1), w_rigid(fore))
    add_part(box('Wrist block', h - d * .052, (.05, .028, .044), 'Metal', axes=A, bevel=.007, segments=1), w_rigid(hand))
    for s in (-1, 1):
        off = outward * (s * .034) + back * .006
        add_part(cylinder(f'Ram {s}', f + d * .1 + off, f + d * (length * .58) + off, .022, 'Metal', r2=.021, n=8, bevel=.002),
                 w_rigid(fore))
        add_part(cylinder(f'Ram gland {s}', f + d * (length * .57) + off, f + d * (length * .61) + off, .0175, 'Chrome', n=8),
                 w_rigid(fore))
        add_part(cylinder(f'Rod {s}', f + d * (length * .55) + off, h - d * .065 + off, .0125, 'Chrome', n=6), w_rigid(fore))
        add_part(cylinder(f'Elbow bolt {s}', f + d * .08 + outward * (s * .056), f + d * .08 + outward * (s * .066), .013, 'Chrome',
                          n=6), w_rigid(fore))
    mid = (f + d * .095).lerp(h - d * .065, .5)
    add_part(box('Strut', mid + back * .042, (.014, (length - .16) * .5, .0075), 'Metal', axes=A, bevel=.003, segments=1),
             w_rigid(fore))
    hose_mid = f.lerp(h, .5) - back * .062 + outward * .014
    add_part(tube('Hose', [f + d * .09 - back * .046, hose_mid, h - d * .058 - back * .042], [.0095, .0095, .0095], 'Hose', n=6,
                  step=.022, smooth=2), w_chain([f, h], [fore, hand], .3))
    add_part(cylinder('Wrist collar', h - d * .04, h + d * .012, .05, 'Metal', n=12, bevel=.003), w_rigid(hand))
    add_part(torus('Collar band', h - d * .014, d, .05, .0065, 'Chrome', n=12, m=5), w_rigid(hand))


def build_torn_edge():
    """Blood on the torn skin round the top of the saw arm, and raw flesh under it. Both are the gorilla's own jagged
    triangles again, a hair outside and inside, weighted exactly as the gorilla's are so they stretch with them; the blood
    gets thicker towards the torn tips (by how much each corner belonged to the forearm)."""
    body, gmesh = GT['body'], GT['mesh']

    def gone(i):
        return sum(w for b, w in zip(body.bone_indices[i], body.bone_weights[i]) if BONES[b] in SAW_SIDE_GONE)

    torn = [t for t in body.submeshes[0]
            if (gone(t[0]) + gone(t[1]) + gone(t[2])) / 3 <= CUT_WEIGHT and max(gone(i) for i in t) > .02]
    co = [v.co.copy() for v in gmesh.data.vertices]
    nrm = {}
    for t in torn:
        n = (co[t[1]] - co[t[0]]).cross(co[t[2]] - co[t[0]])
        for i in t:
            nrm[i] = nrm.get(i, V(0, 0, 0)) + n
    u_, f_ = J('upper_arm.R'), J('forearm.R')
    axis = (f_ - u_).normalized()
    for i in nrm:
        out = co[i] - u_
        out = out - axis * out.dot(axis)
        if nrm[i].dot(out) < 0:
            nrm[i] = -nrm[i]
        nrm[i] = nrm[i].normalized()

    def weights_of(i):
        ws = {}
        for b, w in zip(body.bone_indices[i], body.bone_weights[i]):
            if w > 0:
                ws[BONES[b]] = ws.get(BONES[b], 0.0) + w
        total = sum(ws.values()) or 1.0
        return {b: w / total for b, w in ws.items()}

    for name, offset, region in (('Blood on the torn arm', .0009, 'Blood'), ('Flesh under the torn arm', -.0014, 'Flesh')):
        verts, faces, vw, corner_uv = [], [], [], []
        for k, t in enumerate(torn):
            face = []
            for i in t:
                face.append(len(verts))
                verts.append(co[i] + nrm[i] * offset)
                vw.append(weights_of(i))
                corner_uv.append(blood_ramp_uv(gone(i), .1 + .8 * hash01(k, len(face), 31.0)))
            faces.append(tuple(face))
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in verts], [], faces)
        me.update()
        for poly in me.polygons:
            c = poly.center
            out = c - u_
            out = out - axis * out.dot(axis)
            if (poly.normal.dot(out) < 0) == (offset > 0):
                poly.flip()
            poly.use_smooth = True
        me.update()
        if region == 'Blood':
            uv = me.uv_layers.new(name='UV')
            for poly in me.polygons:
                for li in poly.loop_indices:
                    uv.data[li].uv = corner_uv[me.loops[li].vertex_index]
        obj = bpy.data.objects.new(name, me)
        collection('Monster').objects.link(obj)
        me.materials.append(MATS[region])
        part = Part(obj, None, math.radians(60))
        part.vertex_weights = vw
        PARTS.append(part)
    log(f'torn arm: {len(torn)} jagged triangles bloodied')


def blood_ramp_uv(amount, row):
    tx, ty, tw, th = TILES['BloodRamp']
    return ((tx + .5 + clamp01(amount) * (tw - 1)) / ATLAS, (ty + .5 + row * (th - 1)) / ATLAS)



SAW_FPS = 30
DEPLOY_FRAMES, RETRACT_FRAMES, RUN_FRAMES = 24, 18, 12
PALM_START, PALM_END = .012, .122
PALM_HALF_T, PALM_HALF_A = .028, .044
HINGE_T, HINGE_L = .02, PALM_END - .004
FINGER_A = (-.023, .023)
FINGER_HALF = (.011, .0105)
PROXIMAL, DISTAL = .056, .05
THUMB_PIVOT, THUMB_LENGTH = (-.004, .028, -PALM_HALF_A), .072
BAR_LENGTH, BAR_TAIL_HALF, NOSE_R, BAR_HALF_T = .35, .025, .018, .0035
BAR_STOWED_TIP, BAR_TRAVEL = .082, .30
CHAIN_PITCH = .02
CHAIN_IN, CHAIN_OUT, CHAIN_HALF_T = .0025, .0065, .0046
SPROCKET_R, SPROCKET_TEETH = .0135, 8
CHAIN_ROWS = (0.0, 5 / 8, 1.0)
SAW = {'pieces': []}


class SawPiece:
    def __init__(self, name, obj, parent, frame, rest, motion):
        self.name, self.obj, self.parent, self.frame, self.rest, self.motion = name, obj, parent, frame, rest, motion
        self.path = (parent.path + '/' if parent else '') + name
        self.slots = {}


def hand_axes():
    f, h = J('forearm.R'), J('hand.R')
    d = (h - f).normalized()
    T = V(1, 0, 0)
    T = (T - d * T.dot(d)).normalized()
    A = T.cross(d)
    return h, T, d, A


def HP(t, l, a):
    h, T, d, A = SAW['axes']
    return h + T * t + d * l + A * a


def hand_frame(pivot):
    h, T, d, A = SAW['axes']
    return frame_from(T, d, A, HP(*pivot))


def hbox(name, c, half, region, bevel=.003, taper=1.0, segments=1):
    """A box in the hand's frame (t across, l along, a front to back): centre and half sizes; taper narrows its far end."""
    h, T, d, A = SAW['axes']
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    for v in bm.verts:
        k = taper if v.co.y > 0 else 1.0
        v.co = V(v.co.x * half[0] * k, v.co.y * half[1], v.co.z * half[2] * k)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, offset_type='OFFSET', segments=segments, profile=.5,
                        affect='EDGES', clamp_overlap=True)
    bmesh.ops.transform(bm, matrix=frame_from(T, d, A, HP(*c)), verts=bm.verts)
    return new_object(name, mesh_from_bm(name, bm), region)


def hcyl(name, a, b, r, region, n=8, bevel=0.0):
    return cylinder(name, HP(*a), HP(*b), r, region, n=n, bevel=bevel)


def hprism(name, outline, l0, t_half, region):
    """An outline in the hand's (l, a) plane, starting l0 along it, made t_half thick either side."""
    n = len(outline)
    verts = [HP(-t_half, l0 + l, a) for l, a in outline] + [HP(t_half, l0 + l, a) for l, a in outline]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    for k in range(n):
        k2 = (k + 1) % n
        faces.append((k, k2, n + k2, n + k))
    return new_object(name, mesh_from(name, verts, faces), region)


def make_piece(name, objs, pivot, parent=None, motion=None):
    """Joins shapes into one rigid piece: origin at its pivot (a point in the hand's frame), axes the hand's, hung off the
    saw's root or another piece. motion(p) is how it moves in its own space with the saw p of the way out."""
    frame = hand_frame(pivot)
    inv = frame.inverted()
    region_of = {MATS[r].name: r for r in REGIONS}
    bm_all = bmesh.new()
    uv_all = bm_all.loops.layers.uv.new('UV')
    for o in objs:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.transform(inv @ o.matrix_world)
        uv_src = bm.loops.layers.uv.get('UV')
        mats = [REGIONS.index(region_of[m.name]) for m in o.data.materials]
        vmap = {v: bm_all.verts.new(v.co) for v in bm.verts}
        for f in bm.faces:
            try:
                nf = bm_all.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = mats[f.material_index]
            nf.smooth = True
            if uv_src:
                for l_new, l_old in zip(nf.loops, f.loops):
                    l_new[uv_all].uv = l_old[uv_src].uv
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(40):
                ne = bm_all.edges.get([vmap[e.verts[0]], vmap[e.verts[1]]])
                if ne:
                    ne.smooth = False
        bm.free()
        remove(o)
    me = bpy.data.meshes.new('Saw ' + name)
    bm_all.to_mesh(me)
    bm_all.free()
    for r in REGIONS:
        me.materials.append(MATS[r])
    obj = bpy.data.objects.new('Saw ' + name, me)
    collection('Monster').objects.link(obj)
    obj.rotation_mode = 'QUATERNION'
    obj.parent = parent.obj if parent else SAW['root']
    obj.matrix_parent_inverse = Matrix.Identity(4)
    rest = (parent.frame.inverted() @ frame) if parent else frame
    obj.matrix_basis = rest
    piece = SawPiece(name, obj, parent, frame, rest, motion)
    SAW['pieces'].append(piece)
    return piece


def bar_outline(n_nose=10, n_tail=6):
    """The bar's edge in its own (l, a) plane, tail at l = 0 and nose tip at BAR_LENGTH, anticlockwise."""
    pts = []
    nc = BAR_LENGTH - NOSE_R
    for k in range(n_nose + 1):
        ang = -math.pi / 2 + math.pi * k / n_nose
        pts.append((nc + NOSE_R * math.cos(ang), NOSE_R * math.sin(ang)))
    for k in range(n_tail + 1):
        ang = math.pi / 2 + math.pi * k / n_tail
        pts.append((BAR_TAIL_HALF + BAR_TAIL_HALF * math.cos(ang), BAR_TAIL_HALF * math.sin(ang)))
    return pts


def build_chain(l0):
    """The chain: a ribbon round the bar's edge on each face, with the cutters standing past the edge, and a band
    round the edge itself. u runs round the loop in whole repeats of the chain picture, so it scrolls seamlessly."""
    pts = bar_outline(14, 8)
    n = len(pts)
    normals = []
    for k in range(n):
        a, b, c = pts[k - 1], pts[k], pts[(k + 1) % n]
        e1 = (b[0] - a[0], b[1] - a[1])
        e2 = (c[0] - b[0], c[1] - b[1])
        n1 = (e1[1], -e1[0])
        n2 = (e2[1], -e2[0])
        l1, l2 = math.hypot(*n1) or 1, math.hypot(*n2) or 1
        nx, ny = n1[0] / l1 + n2[0] / l2, n1[1] / l1 + n2[1] / l2
        ln = math.hypot(nx, ny) or 1
        normals.append((nx / ln, ny / ln))
    lengths = [0.0]
    for k in range(n):
        a, b = pts[k], pts[(k + 1) % n]
        lengths.append(lengths[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    total = lengths[-1]
    repeats = max(1, round(total / CHAIN_PITCH))
    SAW['chain_repeats'] = repeats
    us = [s / total * repeats for s in lengths]
    verts, faces, uvs = [], [], []

    def ring(offset, t):
        base = len(verts)
        for k in range(n + 1):
            (l, a), (nx, ny) = pts[k % n], normals[k % n]
            verts.append(HP(t, l0 + l + nx * offset, a + ny * offset))
        return base

    def strip(r0, r1, v0, v1, flip):
        for k in range(n):
            q = (r0 + k, r0 + k + 1, r1 + k + 1, r1 + k)
            faces.append(q[::-1] if flip else q)
            uvs.append([(us[k], v0), (us[k + 1], v0), (us[k + 1], v1), (us[k], v1)][::-1] if flip else
                       [(us[k], v0), (us[k + 1], v0), (us[k + 1], v1), (us[k], v1)])

    for s in (-1, 1):
        inner, outer = ring(-CHAIN_IN, s * CHAIN_HALF_T), ring(CHAIN_OUT, s * CHAIN_HALF_T)
        strip(inner, outer, CHAIN_ROWS[0], CHAIN_ROWS[1], s > 0)
    lo, hi = ring(.0016, -CHAIN_HALF_T), ring(.0016, CHAIN_HALF_T)
    strip(lo, hi, CHAIN_ROWS[1], CHAIN_ROWS[2], True)
    me = bpy.data.meshes.new('Chain')
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    uv = me.uv_layers.new(name='UV')
    for poly, corners in zip(me.polygons, uvs):
        for li, c in zip(poly.loop_indices, corners):
            uv.data[li].uv = c
    obj = bpy.data.objects.new('Chain', me)
    collection('Monster').objects.link(obj)
    me.materials.append(MATS['Chain'])
    return obj


def build_saw_hand():
    SAW['axes'] = hand_axes()
    root = bpy.data.objects.new('Saw hand', None)
    root.empty_display_size = .02
    collection('Monster').objects.link(root)
    SAW['root'] = root
    ft, fw = FINGER_HALF

    def ease(a, b):
        return lambda p: smoothstep(a, b, p)

    fold, tip, thumb, slide = ease(0.0, .45), ease(.05, .45), ease(.05, .42), ease(.36, 1.0)

    mid = (PALM_START + PALM_END) / 2
    make_piece('Palm', [
        hbox('Palm shell', (0, mid, 0), (PALM_HALF_T, (PALM_END - PALM_START) / 2, PALM_HALF_A), 'Shell', bevel=.005),
        hbox('Palm window', (PALM_HALF_T + .0006, mid + .004, .008), (.0016, .031, .024), 'Glass', bevel=.0015),
        hcyl('Palm lamp', (PALM_HALF_T - .002, mid + .004, -.028), (PALM_HALF_T + .0032, mid + .004, -.028), .0045, 'Lens', n=6),
        hbox('Bar slot', (0, PALM_END + .0004, 0), (.0065, .0012, .03), 'Socket', bevel=0),
        hcyl('Knuckle pin', (HINGE_T, HINGE_L, -PALM_HALF_A - .004), (HINGE_T, HINGE_L, PALM_HALF_A + .004), .0072, 'Chrome'),
        hbox('Palm heel', (-.002, PALM_START + .011, 0), (PALM_HALF_T + .003, .011, PALM_HALF_A + .003), 'Metal', bevel=.003),
    ], (0, 0, 0))

    for k, fa in enumerate(FINGER_A):
        base = make_piece(f'Finger {k}', [
            hbox(f'Finger {k} base', (HINGE_T - ft, HINGE_L + PROXIMAL / 2, fa), (ft, PROXIMAL / 2, fw), 'Shell', bevel=.003),
            hcyl(f'Finger {k} joint', (HINGE_T, HINGE_L + PROXIMAL, fa - fw - .0015), (HINGE_T, HINGE_L + PROXIMAL, fa + fw + .0015),
                 .0058, 'Metal', n=6),
        ], (HINGE_T, HINGE_L, fa), motion=lambda p, f=fold: Matrix.Rotation(math.radians(lerp(12, -150, f(p))), 4, 'Z'))
        make_piece(f'Finger {k} tip', [
            hbox(f'Finger {k} tip', (HINGE_T - ft * .95, HINGE_L + PROXIMAL + DISTAL / 2, fa), (ft * .95, DISTAL / 2, fw * .95),
                 'Shell', bevel=.003, taper=.78),
            hbox(f'Finger {k} pad', (HINGE_T - ft * 1.9 - .0008, HINGE_L + PROXIMAL + DISTAL * .45, fa), (.0016, DISTAL * .32, fw * .66),
                 'Metal', bevel=.001),
        ], (HINGE_T, HINGE_L + PROXIMAL, fa), parent=base,
            motion=lambda p, f=tip: Matrix.Rotation(math.radians(lerp(18, -25, f(p))), 4, 'Z'))

    tt, tl, ta = THUMB_PIVOT
    make_piece('Thumb', [
        hbox('Thumb bar', (tt, tl + THUMB_LENGTH / 2, ta - .0085), (.0092, THUMB_LENGTH / 2, .0085), 'Shell', bevel=.003, taper=.82),
        hcyl('Thumb pin', (tt - .012, tl, ta - .006), (tt + .012, tl, ta - .006), .0062, 'Metal', n=6),
        hbox('Thumb pad', (tt, tl + THUMB_LENGTH * .58, ta - .0175), (.0065, THUMB_LENGTH * .3, .0012), 'Metal', bevel=.001),
    ], THUMB_PIVOT, motion=lambda p, f=thumb: Matrix.Rotation(math.radians(lerp(0, -80, f(p))), 4, 'X'))

    l0 = BAR_STOWED_TIP - BAR_LENGTH
    bar = make_piece('Bar', [hprism('Bar plate', bar_outline(), l0, BAR_HALF_T, 'Bar')], (0, l0, 0),
                     motion=lambda p, f=slide: Matrix.Translation((0, BAR_TRAVEL * f(p), 0)))
    SAW['bar'] = bar
    make_piece('Chain', [build_chain(l0)], (0, l0, 0), parent=bar)
    star = []
    for k in range(SPROCKET_TEETH * 2):
        ang = math.pi * k / SPROCKET_TEETH
        r = SPROCKET_R if k % 2 == 0 else SPROCKET_R * .68
        star.append((BAR_LENGTH - NOSE_R + r * math.cos(ang), r * math.sin(ang)))
    nose = (0, l0 + BAR_LENGTH - NOSE_R, 0)
    SAW['sprocket'] = make_piece('Sprocket', [
        hprism('Sprocket star', star, l0, CHAIN_HALF_T + .0004, 'Chrome'),
        hcyl('Sprocket hub', (-CHAIN_HALF_T - .0012, nose[1], 0), (CHAIN_HALF_T + .0012, nose[1], 0), .0042, 'Metal', n=6),
    ], nose, parent=bar)
    log('saw hand: ' + ', '.join(f'{pc.name} {len(pc.obj.data.polygons)}' for pc in SAW['pieces']) + ' faces')


def saw_pose(piece, p):
    return piece.rest @ piece.motion(p) if piece.motion else piece.rest


def set_saw(p):
    for pc in SAW['pieces']:
        pc.obj.matrix_basis = saw_pose(pc, p)


def key_saw_actions(chain_material):
    """'Saw deploy' and 'Saw retract' (every frame keyed, so the game can take them exactly as they are), 'Saw running'
    (the sprocket and the chain's scroll), and a preview timeline: out, run, back in, rest."""
    acts = {'Saw deploy': (DEPLOY_FRAMES, True), 'Saw retract': (RETRACT_FRAMES, False)}
    moving = [pc for pc in SAW['pieces'] if pc.motion]
    for name, (frames, out) in acts.items():
        act = bpy.data.actions.new(name)
        for pc in moving:
            o = pc.obj
            o.animation_data_create()
            o.animation_data.action = act
            prev = None
            for k in range(frames + 1):
                loc, rot, _ = saw_pose(pc, k / frames if out else 1 - k / frames).decompose()
                if prev is not None and rot.dot(prev) < 0:
                    rot.negate()
                prev = rot
                o.location, o.rotation_quaternion = loc, rot
                o.keyframe_insert('location', frame=1 + k)
                o.keyframe_insert('rotation_quaternion', frame=1 + k)
            pc.slots[name] = o.animation_data.action_slot
            o.animation_data.action = None
    run = bpy.data.actions.new('Saw running')
    spr = SAW['sprocket'].obj
    spr.animation_data_create()
    spr.animation_data.action = run
    rest_rot = SAW['sprocket'].rest.to_quaternion()
    for k in range(RUN_FRAMES + 1):
        spr.rotation_quaternion = rest_rot @ Matrix.Rotation(math.pi * k / RUN_FRAMES, 4, 'X').to_quaternion()
        spr.keyframe_insert('rotation_quaternion', frame=1 + k)
    spr.animation_data.action = None
    mapping = chain_material.node_tree.nodes.get('Mapping')
    nt = chain_material.node_tree
    if mapping:
        nt.animation_data_create()
        nt.animation_data.action = run
        for k, x in ((0, 0.0), (RUN_FRAMES, -3.0)):
            mapping.inputs['Location'].default_value[0] = x
            mapping.inputs['Location'].keyframe_insert('default_value', index=0, frame=1 + k)
        nt.animation_data.action = None
    for a in bpy.data.actions:
        for layer in a.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    for fc in bag.fcurves:
                        for kp in fc.keyframe_points:
                            kp.interpolation = 'LINEAR'

    out_end = 1 + DEPLOY_FRAMES
    back = out_end + RUN_FRAMES * 5
    for pc in moving:
        track = pc.obj.animation_data.nla_tracks.new()
        track.name = 'Saw'
        track.strips.new('Saw deploy', 1, bpy.data.actions['Saw deploy'])
        track.strips.new('Saw retract', back, bpy.data.actions['Saw retract'])
    for ad in [spr.animation_data] + ([nt.animation_data] if mapping else []):
        track = ad.nla_tracks.new()
        track.name = 'Saw'
        strip = track.strips.new('Saw running', out_end, run)
        strip.repeat = 5
        strip.extrapolation = 'NOTHING'
    scene = bpy.context.scene
    scene.render.fps = SAW_FPS
    scene.frame_start, scene.frame_end = 1, back + RETRACT_FRAMES + 16
    SAW['timeline'] = (scene.frame_start, scene.frame_end, out_end, back)


def finish():
    """Joins the monster's own parts (not the gorilla) into one object, skinned by vertex groups per bone. Parts that came
    with their own UVs (the skin patch, the blood) keep them; the rest are mapped onto the pixel atlas afterwards."""
    log('assembling', len(PARTS), 'parts')
    bm_all = bmesh.new()
    deform = bm_all.verts.layers.deform.verify()
    uv_all = bm_all.loops.layers.uv.new('UV')
    has_uv = bm_all.faces.layers.int.new('has_uv')
    region_of = {MATS[r].name: i for i, r in enumerate(REGIONS)}
    bone_index = {b: i for i, b in enumerate(BONES)}
    for part in PARTS:
        me = part.obj.data
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.transform(part.obj.matrix_world)
        uv_src = bm.loops.layers.uv.get('UV')
        mats = [region_of.get(m.name if m else '', 0) for m in me.materials]
        vmap = {}
        bm.verts.ensure_lookup_table()
        for v in bm.verts:
            nv = bm_all.verts.new(v.co)
            ws = part.vertex_weights[v.index] if part.vertex_weights is not None else part.weights(v.co)
            for bone, w in ws.items():
                if w > 1e-4:
                    nv[deform][bone_index[bone]] = w
            vmap[v] = nv
        for f in bm.faces:
            try:
                nf = bm_all.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = mats[f.material_index] if f.material_index < len(mats) else 0
            nf.smooth = f.smooth if uv_src else True
            if uv_src:
                nf[has_uv] = 1
                for l_new, l_old in zip(nf.loops, f.loops):
                    l_new[uv_all].uv = l_old[uv_src].uv
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > part.sharp:
                ne = bm_all.edges.get([vmap[e.verts[0]], vmap[e.verts[1]]])
                if ne:
                    ne.smooth = False
        bm.free()
    for part in PARTS:
        remove(part.obj)
    PARTS.clear()
    me = bpy.data.meshes.new('Chainsaw monster')
    bm_all.to_mesh(me)
    bm_all.free()
    obj = bpy.data.objects.new('Chainsaw monster parts', me)
    collection('Monster').objects.link(obj)
    for r in REGIONS:
        me.materials.append(MATS[r])
    for b in BONES:
        obj.vertex_groups.new(name=b)
    me.update()
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    log(f'monster parts: {len(me.vertices)} vertices, {tris} triangles')
    return obj



ATLAS = 128
TEXEL = .005
TILES = {'Plate': (0, 0, 64, 64), 'Blood': (0, 64, 64, 64), 'Metal': (64, 0, 64, 32), 'Chrome': (64, 32, 32, 32),
         'Hose': (96, 32, 16, 16), 'Socket': (112, 32, 16, 16), 'Lens': (96, 48, 16, 16), 'Flesh': (112, 48, 16, 16),
         'BloodRamp': (64, 64, 32, 32), 'Bar': (96, 64, 32, 32), 'Shell': (64, 96, 32, 32), 'Glass': (96, 96, 16, 16)}
CHAIN_W, CHAIN_H = 16, 8


def hash01(*a):
    h = 0.0
    for i, v in enumerate(a):
        h += v * (12.9898, 78.233, 37.719, 4.581, 91.17)[i % 5]
    return (math.sin(h) * 43758.5453) % 1.0


def map_atlas(obj):
    """UVs for the parts drawn from the atlas: the plate as one picture of the face, everything else face by face."""
    me = obj.data
    uv = me.uv_layers.get('UV') or me.uv_layers.new(name='UV')
    has_uv = me.attributes.get('has_uv')
    plate = [p for p in me.polygons if REGIONS[p.material_index] == 'Plate']
    if plate:
        xs = [me.vertices[i].co.x for p in plate for i in p.vertices]
        ys = [me.vertices[i].co.y for p in plate for i in p.vertices]
        GT['plate_box'] = (min(xs), min(ys), max(xs), max(ys))
    for poly in me.polygons:
        if has_uv and has_uv.data[poly.index].value:
            continue
        region = REGIONS[poly.material_index]
        if region == 'Chain':
            continue
        tx, ty, tw, th = TILES[region]
        if region == 'Plate':
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = plate_uv(co.x, co.y)
            continue
        n = poly.normal
        axis = max(range(3), key=lambda k: abs(n[k]))
        a, b = [k for k in range(3) if k != axis]
        cos = [me.vertices[me.loops[li].vertex_index].co for li in poly.loop_indices]
        ua = [c[a] / TEXEL for c in cos]
        vb = [c[b] / TEXEL for c in cos]
        sa, sb = max(ua) - min(ua), max(vb) - min(vb)
        scale = min(1.0, (tw - 2) / max(sa, 1e-6), (th - 2) / max(sb, 1e-6))
        h1, h2 = hash01(poly.index, 1.0), hash01(poly.index, 2.0)
        ox = tx + 1 + h1 * max(0.0, tw - 2 - sa * scale)
        oy = ty + 1 + h2 * max(0.0, th - 2 - sb * scale)
        for li, u_, v_ in zip(poly.loop_indices, ua, vb):
            uv.data[li].uv = ((ox + (u_ - min(ua)) * scale) / ATLAS, (oy + (v_ - min(vb)) * scale) / ATLAS)


def plate_uv(x, y):
    x0, y0, x1, y1 = GT['plate_box']
    tx, ty, tw, th = TILES['Plate']
    s = max(x1 - x0, y1 - y0)
    return ((tx + 1 + (x - x0) / s * (tw - 2)) / ATLAS, (ty + 1 + (y - y0) / s * (th - 2)) / ATLAS)


def tile_world(tile, i, j, box):
    """The model's x, y under pixel (i, j) of a tile mapped like plate_uv / blood_uv."""
    tx, ty, tw, th = TILES[tile]
    x0, y0, x1, y1 = box
    s = max(x1 - x0, y1 - y0)
    return x0 + (i - tx - 1 + .5) / (tw - 2) * s, y0 + (j - ty - 1 + .5) / (th - 2) * s


def paint_atlas():
    import numpy as np
    img = np.zeros((ATLAS, ATLAS, 4), dtype=np.float32)
    img[..., 3] = 1.0
    rng = np.random.default_rng(7)

    def put(i, j, c, a=1.0):
        img[j, i, 0], img[j, i, 1], img[j, i, 2], img[j, i, 3] = c[0], c[1], c[2], a

    def fill(tile, base, amp, streak=0.0):
        tx, ty, tw, th = TILES[tile]
        for j in range(ty, ty + th):
            for i in range(tx, tx + tw):
                n = (rng.random() - .5) * 2 * amp + (hash01(i // 3, j // 3, 5.0) - .5) * amp
                n += (hash01(i, 9.0) - .5) * streak
                put(i, j, [max(0.0, min(1.0, c + n)) for c in base])

    fill('Metal', (.2, .2, .215), .035)
    fill('Chrome', (.6, .6, .63), .05, .08)
    fill('Hose', (.05, .05, .055), .015)
    fill('Socket', (.018, .016, .016), .008)
    fill('Flesh', (.32, .04, .035), .07)
    tx, ty, tw, th = TILES['Flesh']
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            if hash01(i, j, 3.3) < .25:
                put(i, j, (.16, .01, .01))
    tx, ty, tw, th = TILES['Lens']
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            r = math.hypot(i - tx - 7.5, j - ty - 7.5) / 8
            put(i, j, (1.0, .25 * (1 - r) + .06, .05 + .1 * (1 - r)))

    blood, clot = (.36, .02, .02), (.19, .005, .005)
    tx, ty, tw, th = TILES['Plate']
    box = GT['plate_box']
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            x, y = tile_world('Plate', i, j, box)
            d = poly_distance(x, y, OUTLINE)
            c = .83 + (rng.random() - .5) * .07 + (hash01(i // 2, j // 2, 1.0) - .5) * .05
            c *= 1 - .1 * smoothstep(.27, .22, y)
            col = [c, c * .985, c * .955]
            if abs(y - .33) < .0025 and x < -.03:
                col = [.55, .54, .52]
            if hash01(i, j, 4.0) < .025:
                col = [.62, .61, .58]
            smear = .006 + .006 * hash01(i // 2, 2.0) + .012 * max(0.0, noise.noise(V(x * 55, y * 55, 1.0)))
            if d > -smear:
                col = list(clot if hash01(i, j, 6.0) < .3 else blood)
            elif d > -smear - .004 and hash01(i, j, 7.0) < .45:
                col = list(blood)
            put(i, j, col)

    tx, ty, tw, th = TILES['Blood']
    box = GT['blood_box']
    drips = {}
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            x, y = tile_world('Blood', i, j, box)
            d = poly_distance(x, y, OUTLINE)
            edge = .005 + .007 * max(0.0, noise.noise(V(x * 70, y * 70, 3.0))) + .004 * hash01(i // 2, j // 2, 8.0)
            col_i = i // 2
            if col_i not in drips:
                drips[col_i] = .012 + .045 * hash01(col_i, 11.0) if hash01(col_i, 12.0) < .45 else 0.0
            wet = d < edge
            if not wet and drips[col_i] > 0:
                k = 0.0
                while k < drips[col_i]:
                    k += .003
                    if point_in_poly(x, y + k, OUTLINE):
                        wet = poly_distance(x, y, OUTLINE) < drips[col_i] + .004
                        break
            if wet and d > -.001:
                put(i, j, clot if hash01(i, j, 13.0) < .28 else blood, 1.0)
            else:
                put(i, j, (0.0, 0.0, 0.0), 0.0)

    tx, ty, tw, th = TILES['BloodRamp']
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            u = (i - tx + .5) / tw
            density = smoothstep(.12, .7, u) + .25 * (hash01(i // 2, j // 3, 14.0) - .5)
            if hash01(i, j, 15.0) < density:
                put(i, j, clot if hash01(i, j, 16.0) < .3 else blood, 1.0)
            else:
                put(i, j, (0.0, 0.0, 0.0), 0.0)

    fill('Bar', (.47, .48, .51), .04, .12)
    tx, ty, tw, th = TILES['Shell']
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            c = .82 + (rng.random() - .5) * .07 + (hash01(i // 2, j // 2, 21.0) - .5) * .05
            col = [c, c * .985, c * .955]
            if hash01(i, j, 22.0) < .03:
                col = [.6, .59, .56]
            if hash01(i // 2, j // 2, 23.0) < .06:
                col = list(clot if hash01(i, j, 24.0) < .4 else blood)
            put(i, j, col)
    tx, ty, tw, th = TILES['Glass']
    for j in range(ty, ty + th):
        for i in range(tx, tx + tw):
            u, v = i - tx, j - ty
            c = (.04, .055, .07)
            if abs(u - v - 3) <= 1 or abs(u - v + 5) == 0:
                c = (.2, .24, .28)
            put(i, j, [x + (rng.random() - .5) * .015 for x in c])

    image = bpy.data.images.new('chainsaw_monster_parts', ATLAS, ATLAS, alpha=True)
    image.colorspace_settings.name = 'sRGB'
    image.pixels.foreach_set(img.ravel())
    image.pack()
    return image


def apply_atlas(obj, image):
    """The preview: the atlas on the robot parts and blood, unfiltered; the skin patch keeps the gorilla's colours."""
    MATS['Atlas'] = material('Chainsaw monster parts', (1, 1, 1), .6, image=image)
    MATS['Atlas'].surface_render_method = 'DITHERED'
    me = obj.data
    keep = {REGIONS.index('GT body'), REGIONS.index('GT face')}
    me.materials.append(MATS['Atlas'])
    atlas_slot = len(me.materials) - 1
    for poly in me.polygons:
        if poly.material_index not in keep:
            poly.material_index = atlas_slot


def paint_chain():
    """The chain, side on (rows 0-4: link plates with rivets, then the cutters, cut out) and edge on (rows 5-7)."""
    import numpy as np
    img = np.zeros((CHAIN_H, CHAIN_W, 4), dtype=np.float32)
    rng = np.random.default_rng(11)
    plate, rivet, gap = (.24, .24, .26), (.55, .55, .58), (.08, .08, .09)
    for j in range(CHAIN_H):
        for i in range(CHAIN_W):
            x = i % 8
            far = i >= 8
            c, a = None, 0.0
            if j <= 1:
                c, a = (gap if x == 7 else rivet if j == 1 and x in (1, 5) else plate), 1.0
            elif j <= 4:
                if (j == 2 and 1 <= x <= 6) or (j == 3 and 2 <= x <= 6) or (j == 4 and 4 <= x <= 6):
                    c, a = ((.78, .78, .8) if x == 6 else (.6, .6, .63)), 1.0
                    if far:
                        c = tuple(v * .78 for v in c)
            else:
                c, a = ((.12, .12, .13) if j != 6 else (.62, .62, .65) if 2 <= x <= 5 else (.3, .3, .32)), 1.0
            if c is not None:
                img[j, i, :3] = [max(0.0, min(1.0, v + (rng.random() - .5) * .03)) for v in c]
            img[j, i, 3] = a
    image = bpy.data.images.new('chainsaw_monster_chain', CHAIN_W, CHAIN_H, alpha=True)
    image.colorspace_settings.name = 'sRGB'
    image.pixels.foreach_set(img.ravel())
    image.pack()
    return image


def chain_material(image):
    """The chain's own material in the preview: its picture, unfiltered, through a Mapping node the running action scrolls."""
    m = material('Saw chain', (1, 1, 1), .4, .7, image=image)
    nt = m.node_tree
    tex = next(n for n in nt.nodes if n.type == 'TEX_IMAGE')
    coord = nt.nodes.new('ShaderNodeTexCoord')
    mapping = nt.nodes.new('ShaderNodeMapping')
    mapping.name = 'Mapping'
    nt.links.new(coord.outputs['UV'], mapping.inputs['Vector'])
    nt.links.new(mapping.outputs['Vector'], tex.inputs['Vector'])
    return m


def texture_saw(atlas_image, chain_image):
    """The saw pieces' UVs on the atlas (the chain has its own), and the preview materials."""
    chain_mat = chain_material(chain_image)
    for pc in SAW['pieces']:
        me = pc.obj.data
        map_atlas(pc.obj)
        me.materials[REGIONS.index('Chain')] = chain_mat
        atlas = REGIONS.index('Plate')
        me.materials[atlas] = MATS['Atlas']
        for poly in me.polygons:
            if REGIONS[poly.material_index] != 'Chain':
                poly.material_index = atlas
    return chain_mat



ROLE_OF = {'Plate': 'parts', 'Socket': 'parts', 'Lens': 'parts', 'Metal': 'parts', 'Chrome': 'parts', 'Hose': 'parts',
           'Flesh': 'parts', 'Blood': 'blood', 'GT body': 'skin_body', 'GT face': 'skin_face'}
ROLES = ['parts', 'blood', 'skin_body', 'skin_face']


def export(obj, regions_of_poly, image, chain_image, folder):
    """chainsaw_monster.gpmm (bones, vertices, sub-meshes by role), its atlas, and the rig description."""
    import struct
    os.makedirs(folder, exist_ok=True)
    me = obj.data
    me.calc_loop_triangles()
    uv = me.uv_layers['UV'].data
    group_bone = {g.index: g.name for g in obj.vertex_groups}
    bone_index = {b: i for i, b in enumerate(BONES)}
    weights = []
    for v in me.vertices:
        gs = sorted(((g.weight, bone_index[group_bone[g.group]]) for g in v.groups if g.weight > 1e-4), reverse=True)[:4]
        total = sum(w for w, _ in gs) or 1.0
        gs = [(w / total, b) for w, b in gs] + [(0.0, 0)] * (4 - len(gs))
        weights.append(gs)
    out_v, key, subs = [], {}, {r: [] for r in ROLES}
    for tri in me.loop_triangles:
        role = ROLE_OF[regions_of_poly[tri.polygon_index]]
        for li in tri.loops:
            vi = me.loops[li].vertex_index
            n = me.loops[li].normal
            u = uv[li].uv
            k = (vi, round(n.x, 4), round(n.y, 4), round(n.z, 4), round(u.x, 6), round(u.y, 6))
            if k not in key:
                key[k] = len(out_v)
                out_v.append((me.vertices[vi].co.copy(), n.copy(), (u.x, u.y), weights[vi]))
            subs[role].append(key[k])
    path = os.path.join(folder, 'chainsaw_monster.gpmm')
    with open(path, 'wb') as f:
        f.write(b'GPMM')
        f.write(struct.pack('<I', 2))
        f.write(struct.pack('<I', len(BONES)))
        for b in BONES:
            data = b.encode('utf-8')
            f.write(struct.pack('<H', len(data)) + data)
        f.write(struct.pack('<I', len(out_v)))
        for p, n, (u_, v_), ws in out_v:
            f.write(struct.pack('<8f', p.x, p.y, p.z, n.x, n.y, n.z, u_, v_))
            f.write(struct.pack('<4B', *[b for _, b in ws]))
            f.write(struct.pack('<4f', *[w for w, _ in ws]))
        f.write(struct.pack('<I', len(ROLES)))
        for r in ROLES:
            data = r.encode('utf-8')
            f.write(struct.pack('<H', len(data)) + data)
            f.write(struct.pack('<I', len(subs[r])))
            f.write(struct.pack(f'<{len(subs[r])}I', *subs[r]))
        write_saw(f)
    image.filepath_raw = os.path.join(folder, 'chainsaw_monster_parts.png')
    image.file_format = 'PNG'
    image.save()
    chain_image.filepath_raw = os.path.join(folder, 'chainsaw_monster_chain.png')
    chain_image.file_format = 'PNG'
    chain_image.save()
    p = GT['pupil']
    with open(os.path.join(folder, 'chainsaw_monster_rig.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('# The chainsaw monster\'s parts, built by Tests/Monster/Blender/build_monster.py. Body mesh space.\n')
        f.write('head 1\n')
        f.write('face 0 0.25 0.17\n')
        f.write(f'eye {p.x:.5f} {p.y:.5f} {p.z + .002:.5f} 0.0055\n')
        f.write(f'slim {BODY_SLIM} {TORSO_Z}\n')
        f.write(f'cutweight {CUT_WEIGHT} mean\n')
        f.write(f'cuthead {CUT_HEAD_WEIGHT} {CUT_MIN_Z}\n')
        f.write('cut ' + ' '.join(f'{x:.5f} {y:.5f}' for x, y in OUTLINE) + '\n')
        start = PALM_END - (BAR_STOWED_TIP - BAR_LENGTH + BAR_TRAVEL)
        f.write('saw hand.R\n')
        f.write(f'blade 0 {start:.5f} 0 0 {BAR_LENGTH:.5f} 0 {BAR_TAIL_HALF * .85 + CHAIN_OUT:.5f}\n')
        f.write(f'chain {SAW["chain_repeats"] / chain_length():.4f}\n')
        f.write(f'sprocket {SPROCKET_R:.5f}\n')
    log(f'exported {len(out_v)} vertices, ' + ', '.join(f'{r} {len(subs[r]) // 3}' for r in ROLES) + f' triangles to {folder}')


def chain_length():
    pts = bar_outline(14, 8)
    return sum(math.hypot(pts[(k + 1) % len(pts)][0] - pts[k][0], pts[(k + 1) % len(pts)][1] - pts[k][1]) for k in range(len(pts)))


def write_saw(f):
    """The saw's pieces (each its own small mesh in its own space, and where it rests in its parent's), then its actions
    as clips: every keyed frame of every moving piece, position and rotation in its parent's space."""
    import struct

    def text(s):
        data = s.encode('utf-8')
        f.write(struct.pack('<H', len(data)) + data)

    f.write(struct.pack('<I', len(SAW['pieces'])))
    for pc in SAW['pieces']:
        text(pc.name)
        text(pc.parent.name if pc.parent else '')
        loc, rot, _ = pc.rest.decompose()
        f.write(struct.pack('<7f', loc.x, loc.y, loc.z, rot.x, rot.y, rot.z, rot.w))
        me = pc.obj.data
        me.calc_loop_triangles()
        uv = me.uv_layers['UV'].data
        out_v, key, subs = [], {}, {'parts': [], 'chain': []}
        for tri in me.loop_triangles:
            role = 'chain' if REGIONS[me.polygons[tri.polygon_index].material_index] == 'Chain' else 'parts'
            for li in tri.loops:
                vi = me.loops[li].vertex_index
                n = me.loops[li].normal
                u = uv[li].uv
                k = (vi, round(n.x, 4), round(n.y, 4), round(n.z, 4), round(u.x, 6), round(u.y, 6))
                if k not in key:
                    key[k] = len(out_v)
                    out_v.append((me.vertices[vi].co.copy(), n.copy(), (u.x, u.y)))
                subs[role].append(key[k])
        f.write(struct.pack('<I', len(out_v)))
        for p, n, (u_, v_) in out_v:
            f.write(struct.pack('<8f', p.x, p.y, p.z, n.x, n.y, n.z, u_, v_))
        roles = [r for r in subs if subs[r]]
        f.write(struct.pack('<I', len(roles)))
        for r in roles:
            text(r)
            f.write(struct.pack('<I', len(subs[r])))
            f.write(struct.pack(f'<{len(subs[r])}I', *subs[r]))
    clips = ['Saw deploy', 'Saw retract']
    f.write(struct.pack('<I', len(clips)))
    for name in clips:
        act = bpy.data.actions[name]
        frames = DEPLOY_FRAMES if name == 'Saw deploy' else RETRACT_FRAMES
        moving = [pc for pc in SAW['pieces'] if name in pc.slots]
        text(name)
        f.write(struct.pack('<f', frames / SAW_FPS))
        f.write(struct.pack('<I', len(moving)))
        for pc in moving:
            bag = next(b for layer in act.layers for s in layer.strips for b in s.channelbags if b.slot == pc.slots[name])
            curves = {(fc.data_path, fc.array_index): fc for fc in bag.fcurves}
            text(pc.path)
            f.write(struct.pack('<I', frames + 1))
            for k in range(frames + 1):
                fr = 1 + k
                loc = [curves[('location', i)].evaluate(fr) for i in range(3)]
                w, x, y, z = [curves[('rotation_quaternion', i)].evaluate(fr) for i in range(4)]
                f.write(struct.pack('<8f', k / SAW_FPS, loc[0], loc[1], loc[2], x, y, z, w))
    log(f'saw: {len(SAW["pieces"])} pieces, clips ' + ', '.join(clips))



def look_at(cam, pos, target, up=V(0, 1, 0)):
    fwd = (target - pos).normalized()
    z = -fwd
    x = up.cross(z).normalized()
    y = z.cross(x)
    m = Matrix.Identity(4)
    for r in range(3):
        m[r][0], m[r][1], m[r][2], m[r][3] = x[r], y[r], z[r], pos[r]
    cam.matrix_world = m


def render_previews(folder):
    os.makedirs(folder, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = scene.render.resolution_y = 1000
    scene.render.film_transparent = False
    world = bpy.data.worlds.new('W')
    world.use_nodes = True
    bg = world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value = (.32, .33, .36, 1)
    bg.inputs[1].default_value = .9
    scene.world = world
    sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN'))
    sun.data.energy = 3.2
    scene.collection.objects.link(sun)
    try:
        scene.view_settings.view_transform = 'Standard'
    except Exception:
        pass
    mirror = bpy.data.objects.new('Mirror', None)
    scene.collection.objects.link(mirror)
    mirror.scale.x = -1.0
    for o in collection('Monster').objects:
        if o.parent is None:
            o.parent = mirror
    cam_data = bpy.data.cameras.new('Cam')
    cam_data.lens = 50
    cam_data.clip_start = .01
    cam = bpy.data.objects.new('Cam', cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    look_at(sun, V(.8, 1.4, 2.0), V(0, 0, 0))
    first, last, out_end, back = SAW['timeline']
    out = out_end + 6
    shots = [
        ('01_front', V(0, -.12, 2.5), V(0, -.17, 0), first),
        ('02_three_quarter', V(-1.3, .05, 2.05), V(0, -.15, 0), first),
        ('03_side', V(-2.5, -.1, .05), V(0, -.17, 0), first),
        ('04_back', V(.4, .0, -2.5), V(0, -.17, 0), first),
        ('05_face', V(0, .27, .72), V(0, .265, .1), first),
        ('06_face_three_quarter', V(.42, .31, .6), V(-.02, .27, .08), first),
        ('07_hydraulics', V(-.5, -.25, .72), V(-.25, -.43, -.05), first),
        ('08_elbow', V(-.55, -.12, .25), V(-.22, -.26, -.07), first),
        ('09_hand', V(-.62, -.5, .5), V(-.29, -.7, -.02), first),
        ('10_hand_opening', V(-.62, -.5, .5), V(-.29, -.7, -.02), first + 10),
        ('11_saw_out', V(-.85, -.55, .75), V(-.3, -.8, 0), out),
        ('12_saw_out_back', V(-.95, -.6, -.55), V(-.3, -.8, -.03), out),
        ('13_saw_stowed_side', V(-1.0, -.45, .05), V(-.27, -.5, -.05), first),
        ('14_front_saw_out', V(0, -.3, 2.8), V(0, -.33, 0), out),
    ]
    for name, pos, target, frame in shots:
        scene.frame_set(frame)
        look_at(cam, pos, target)
        scene.render.filepath = os.path.join(folder, name + '.png')
        bpy.ops.render.render(write_still=True)
    for o in list(collection('Monster').objects):
        if o.parent == mirror:
            o.parent = None
    bpy.data.objects.remove(mirror, do_unlink=True)
    log('previews in', folder)



def main():
    reset_scene()
    status('starting a new build', 'MATERIAL')
    load_gorilla()
    make_outline()
    build_gorilla(False, False)
    checkpoint('the game\'s own gorilla')
    replace_gorilla(True, False)
    checkpoint(f'slimmed: torso and arms {round((1 - BODY_SLIM) * 100)}% thinner')
    replace_gorilla(True, True)
    checkpoint('right forearm and hand taken off for the saw arm')
    build_hydraulics()
    checkpoint('hydraulic forearm: elbow ball, rams, chrome rods, strut, hose, wrist collar')
    build_saw_hand()
    checkpoint('robot hand: palm, two fingers, thumb; the saw bar stowed in the forearm')
    set_saw(.45)
    checkpoint('starting the saw: fingers pulled back, thumb swung out as a guard')
    set_saw(1.0)
    checkpoint('saw out: bar slid through the palm, chain round it, nose sprocket')
    set_saw(0.0)
    build_torn_edge()
    checkpoint('torn, jagged skin round the top of the saw arm, bloodied')
    replace_gorilla(True, True, True)
    build_skin_patch()
    checkpoint('left half of the face torn open, the skin round it patched back')
    build_half_face()
    checkpoint('robotic half-face sunk under the skin: plate, black-ringed socket, red pupil, rivets')
    parts = finish()
    regions = [REGIONS[p.material_index] for p in parts.data.polygons]
    map_atlas(parts)
    image = paint_atlas()
    apply_atlas(parts, image)
    chain_image = paint_chain()
    chain_mat = texture_saw(image, chain_image)
    key_saw_actions(chain_mat)
    tris = sum(len(p.vertices) - 2 for p in parts.data.polygons)
    saw_tris = sum(len(p.vertices) - 2 for pc in SAW['pieces'] for p in pc.obj.data.polygons)
    checkpoint(f'pixel texture and blood; saw actions playing: deploy, run, retract  ({tris:,} + saw {saw_tris:,} triangles)',
               play=SAW['timeline'][:2])
    if ARGS.out:
        export(parts, regions, image, chain_image, ARGS.out)
    if ARGS.preview:
        render_previews(ARGS.preview)
    if ARGS.blend:
        bpy.ops.wm.save_as_mainfile(filepath=ARGS.blend, check_existing=False)
    log('done')


main()
