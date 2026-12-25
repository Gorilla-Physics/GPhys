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

# A small Blender window that follows build_monster.py as it works: every time the build saves a snapshot (live.blend,
# with status.json saying which step it reached), the window swaps it in within a second, keeping your view.
#
#   blender --factory-startup -p 40 40 960 860 --python live_viewer.py -- <live folder>
#
# When a step comes with a timeline (the saw's deploy, run and retract actions) the window loops it.
#
# The model is built in the game's numbers (y up, z forward, left-handed); the view turns it z-up and mirrors it, so it
# looks as it will in the game, with the saw arm on its right.

import json
import math
import os
import sys
import time

import bpy
from mathutils import Euler

LIVE = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else os.path.join(os.path.dirname(__file__), 'live')
BLEND = os.path.join(LIVE, 'live.blend')
STATUS = os.path.join(LIVE, 'status.json')

state = {'mtime': 0.0, 'status_mtime': 0.0, 'ready': False, 'framed': False, 'label': 'waiting for the first build step',
         'shading': 'SOLID', 'loaded_at': '', 'count': 0, 'play': None, 'fps': 30}


def view3d():
    for win in bpy.context.window_manager.windows:
        for area in win.screen.areas:
            if area.type == 'VIEW_3D':
                return win, area
    return None, None


def root():
    r = bpy.data.objects.get('Live root')
    if r is None:
        r = bpy.data.objects.new('Live root', None)
        bpy.context.scene.collection.objects.link(r)
        r.rotation_euler = (math.pi / 2, 0.0, 0.0)
        r.scale = (-1.0, 1.0, 1.0)
        r.empty_display_size = .05
    return r


def setup():
    win, area = view3d()
    if not area:
        return False
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    try:
        with bpy.context.temp_override(window=win, area=area):
            bpy.ops.screen.screen_full_area()
    except Exception as e:
        print('live viewer: could not maximise the view:', e)
    win, area = view3d()
    space = area.spaces.active
    sh = space.shading
    sh.type = 'SOLID'
    sh.light = 'STUDIO'
    sh.color_type = 'MATERIAL'
    sh.show_cavity = True
    sh.cavity_type = 'BOTH'
    sh.show_specular_highlight = True
    sh.background_type = 'VIEWPORT'
    sh.background_color = (.09, .09, .1)
    ov = space.overlay
    ov.show_cursor = False
    ov.show_extras = False
    ov.show_relationship_lines = False
    ov.show_axis_y = False
    ov.show_axis_x = False
    space.show_region_toolbar = False
    space.show_region_ui = False
    space.lens = 50
    space.clip_start = .005
    root()
    return True


def frame(area):
    r3d = area.spaces.active.region_3d
    r3d.view_perspective = 'PERSP'
    r3d.view_rotation = Euler((math.radians(82), 0.0, math.radians(-28))).to_quaternion()
    r3d.view_location = (0.0, 0.0, -.17)
    r3d.view_distance = 2.4


def load():
    old = bpy.data.collections.get('Live')
    if old:
        for o in list(old.objects):
            bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.collections.remove(old)
    bpy.data.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
    with bpy.data.libraries.load(BLEND, link=False) as (src, dst):
        dst.collections = [c for c in src.collections if c == 'Monster']
    r = root()
    count = 0
    for c in dst.collections:
        if c is None:
            continue
        c.name = 'Live'
        bpy.context.scene.collection.children.link(c)
        for o in c.objects:
            if o.parent is None:
                o.parent = r
            if o.type == 'MESH':
                count += len(o.data.polygons)
    state['count'] = count


def read_status():
    try:
        with open(STATUS, 'r', encoding='utf-8') as f:
            s = json.load(f)
        state['label'] = s.get('label', state['label'])
        state['shading'] = s.get('shading', state['shading'])
        state['play'] = s.get('play')
        state['fps'] = s.get('fps') or 30
    except Exception:
        pass


def playback(win, area):
    """Loops the build's timeline (the saw's actions) when the step has one; otherwise holds still on its first frame."""
    scene = bpy.context.scene
    playing = win.screen.is_animation_playing
    play = state['play']
    with bpy.context.temp_override(window=win, area=area):
        if play:
            first, last = int(play[0]), int(play[1])
            if (scene.frame_start, scene.frame_end) != (first, last):
                scene.frame_start, scene.frame_end = first, last
                scene.render.fps = int(state['fps'])
            if not playing:
                scene.frame_set(first)
                bpy.ops.screen.animation_play()
        elif playing:
            bpy.ops.screen.animation_cancel(restore_frame=False)
            scene.frame_set(1)


def tick():
    try:
        if not state['ready']:
            state['ready'] = setup()
            return .5
        win, area = view3d()
        if not area:
            return 1.0
        if os.path.exists(STATUS):
            m = os.path.getmtime(STATUS)
            if m != state['status_mtime']:
                state['status_mtime'] = m
                read_status()
        if os.path.exists(BLEND):
            m = os.path.getmtime(BLEND)
            if m != state['mtime'] and time.time() - m > .4:
                state['mtime'] = m
                load()
                state['loaded_at'] = time.strftime('%H:%M:%S')
                if not state['framed']:
                    frame(area)
                    state['framed'] = True
        playback(win, area)
        space = area.spaces.active
        want = 'MATERIAL' if state['shading'] == 'MATERIAL' else 'SOLID'
        if space.shading.type != want:
            space.shading.type = want
        tail = f"   (updated {state['loaded_at']}, {state['count']:,} faces)" if state['loaded_at'] else ''
        area.header_text_set(f"GPhys monster, live:  {state['label']}{tail}")
    except Exception as e:
        print('live viewer:', e)
    return .5


bpy.app.timers.register(tick, first_interval=.5, persistent=True)
