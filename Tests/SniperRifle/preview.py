# blender -b --factory-startup -P preview.py -- <folder from model_rifle.py>. pictures only, the game doesn't use this.
import bpy, json, sys
from mathutils import Vector
S = sys.argv[sys.argv.index('--') + 1] + '/'
d = json.load(open(S + 'rifle.json'))
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
m = bpy.data.materials.new('m'); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links
b = next(x for x in n if x.type == 'BSDF_PRINCIPLED')
def tex(f, colour):
    t = n.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(S + f)
    if not colour: t.image.colorspace_settings.name = 'Non-Color'
    return t
l.new(tex('color.png', 1).outputs[0], b.inputs['Base Color'])
nm = n.new('ShaderNodeNormalMap'); l.new(tex('normal.png', 0).outputs[0], nm.inputs['Color']); l.new(nm.outputs[0], b.inputs['Normal'])
b.inputs['Metallic'].default_value = .27; b.inputs['Roughness'].default_value = .62
obs = {}
for p in d['parts']:
    v = [p['v'][i:i + 8] for i in range(0, len(p['v']), 8)]
    me = bpy.data.meshes.new(p['name']); me.from_pydata([(r[0], r[2], r[1]) for r in v], [], [p['i'][i:i + 3][::-1] for i in range(0, len(p['i']), 3)])
    uv = me.uv_layers.new()
    for i, lp in enumerate(me.loops): uv.data[i].uv = v[lp.vertex_index][6:8]
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    me.normals_split_custom_set_from_vertices([(r[3], r[5], r[4]) for r in v]); me.materials.append(m)
    o = bpy.data.objects.new(p['name'], me); sc.collection.objects.link(o); obs[p['name']] = o
obs['Round'].location = (.12, .02, -.02); obs['Case'].location = (.12, -.05, -.02)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (.62, .66, .7, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1.1
s = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); s.data.energy = 3.2; s.rotation_euler = (.7, .3, .5); sc.collection.objects.link(s)
s = bpy.data.objects.new('s2', bpy.data.lights.new('s2', 'SUN')); s.data.energy = 2.2; s.rotation_euler = (.8, -.6, 3.4); sc.collection.objects.link(s)
sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.view_settings.view_transform = 'Standard'
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.clip_start = .01
sc.render.resolution_x, sc.render.resolution_y = 1500, 560
def shot(f, at, look, mm):
    cam.location = at; cam.data.lens = mm; cam.rotation_euler = (Vector(look) - Vector(at)).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = S + f; bpy.ops.render.render(write_still=True)
shot('p1.png', (1.3, .22, .35), (0, .38, .06), 34)
shot('p2.png', (-.62, -.38, .36), (0, .13, .05), 36)
shot('p4.png', (.02, -.42, .20), (0, 0, .12), 40)
obs['Pump'].location.y -= 3 * .019; obs['Bolt'].location.y -= 1.9 * .019
obs['Clip'].location.x -= .08
shot('p3.png', (.55, .0, .22), (0, .08, .05), 34)
