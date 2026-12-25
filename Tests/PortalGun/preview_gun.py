"""blender -b <portalgun.blend> -P preview_gun.py -- <picture folder>. backfaces are culled like they are in game, so a hole looks like a hole."""
import bpy, sys
from mathutils import Vector
OUT = sys.argv[sys.argv.index('--') + 1]
sc = bpy.context.scene; rig = bpy.data.objects['PortalGun']; mesh = bpy.data.objects['Body']
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.clip_start = .01
sc.render.engine = 'BLENDER_WORKBENCH'; look = sc.display.shading; look.light = 'STUDIO'; look.color_type = 'TEXTURE'
look.show_backface_culling = True; look.show_cavity = True; look.background_type = 'WORLD'
sc.world = bpy.data.worlds.new('w'); sc.world.color = (.42, .5, .58)
sc.render.resolution_x, sc.render.resolution_y = 1000, 620
for t in rig.animation_data.nla_tracks: t.mute = True
def pose(name, frame):
    rig.animation_data.action = bpy.data.actions[name]
    if hasattr(rig.animation_data, 'action_slot'): rig.animation_data.action_slot = bpy.data.actions[name].slots[0]
    sc.frame_set(frame)
def shot(name, way, size=.66, at=(0, .32, .045)):
    way = Vector(way).normalized(); cam.location = Vector(at) + way * 3
    cam.rotation_euler = (-way).to_track_quat('-Z', 'Y').to_euler()
    if abs(way.z) > .99: cam.rotation_euler = (0 if way.z > 0 else 3.14159265, 0, -1.5707963)
    cam.data.ortho_scale = size; sc.render.filepath = f'{OUT}/gun_{name}.png'; bpy.ops.render.render(write_still=True)
pose('idle', 0)
for name, way in dict(left=(-1, 0, 0), right=(1, 0, 0), top=(0, 0, 1), bottom=(0, 0, -1), front=(0, 1, 0), back=(0, -1, 0), low=(-.6, -.8, -.7), high=(.7, -.7, .6), inside=(.4, -1, -.45), nose=(-.5, 1, .3)).items(): shot(name, way)
for name, frame in (('fire1', 3), ('pickup', 11), ('release', 0), ('fizzle', 6)):
    pose(name, frame); shot(f'{name}{frame}', (-.7, .8, .45))
