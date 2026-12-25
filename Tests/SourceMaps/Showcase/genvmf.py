import json, math, sys, os

ex = json.load(open('examples.json'))['examples']
out = []
nid = [1]
def new_id():
    nid[0] += 1
    return nid[0]

SKIP = {'worldspawn', 'info_player_start', 'sky_camera', 'light_environment', 'env_sun', 'env_fog_controller',
        'shadow_control', 'env_tonemap_controller', 'water_lod_control', 'func_areaportal', 'func_areaportalwindow',
        'info_landmark', 'trigger_transition', 'point_viewcontrol', 'logic_auto', 'light', 'light_spot',
        'func_water_analog', 'env_credits', 'script_intro', 'player_loadsaved', 'point_clientcommand',
        'point_servercommand', 'env_fade', 'env_screenoverlay', 'env_zoom', 'env_message', 'game_text',
        'func_occluder', 'info_lighting_relative', 'infodecal'}
CEILING = {'npc_barnacle', 'npc_turret_ceiling', 'npc_combine_camera'}
BIG = ['npc_strider', 'npc_combinegunship', 'npc_helicopter', 'npc_combinedropship', 'npc_antlionguard',
       'prop_vehicle_apc', 'prop_vehicle_crane', 'npc_dog', 'prop_vehicle_jeep', 'prop_vehicle_airboat',
       'prop_vehicle_prisoner_pod', 'npc_apcdriver', 'npc_cranedriver']
WATER = {'npc_ichthyosaur'}

def kv(d):
    return ''.join(f'\t"{k}" "{v}"\n' for k, v in d.items())

def side(plane, mat, uaxis, vaxis, disp=None):
    s = f'\tside\n\t{{\n\t"id" "{new_id()}"\n\t"plane" "{plane}"\n\t"material" "{mat}"\n\t"uaxis" "{uaxis}"\n\t"vaxis" "{vaxis}"\n\t"rotation" "0"\n\t"lightmapscale" "16"\n\t"smoothing_groups" "0"\n'
    if disp: s += disp
    return s + '\t}\n'

def box(mn, mx, mat, top=None, disp_top=None, sides_mat=None):
    x1, y1, z1 = mn; x2, y2, z2 = mx
    f = lambda *p: ' '.join(f'({a:g} {b:g} {c:g})' for a, b, c in p)
    tm = top or mat; sm = sides_mat or mat
    s = f'solid\n{{\n\t"id" "{new_id()}"\n'
    s += side(f((x1, y2, z2), (x2, y2, z2), (x2, y1, z2)), tm, '[1 0 0 0] 0.25', '[0 -1 0 0] 0.25', disp_top)
    s += side(f((x1, y1, z1), (x2, y1, z1), (x2, y2, z1)), sm, '[1 0 0 0] 0.25', '[0 -1 0 0] 0.25')
    s += side(f((x1, y2, z2), (x1, y1, z2), (x1, y1, z1)), sm, '[0 1 0 0] 0.25', '[0 0 -1 0] 0.25')
    s += side(f((x2, y2, z1), (x2, y1, z1), (x2, y1, z2)), sm, '[0 1 0 0] 0.25', '[0 0 -1 0] 0.25')
    s += side(f((x2, y2, z2), (x1, y2, z2), (x1, y2, z1)), sm, '[1 0 0 0] 0.25', '[0 0 -1 0] 0.25')
    s += side(f((x2, y1, z1), (x1, y1, z1), (x1, y1, z2)), sm, '[1 0 0 0] 0.25', '[0 0 -1 0] 0.25')
    return s + '}\n'

def dispinfo(mn, mx, height):
    n = 9
    x1, y1, z = mn[0], mn[1], mx[2]
    rows_n, rows_d, rows_a, rows_o = [], [], [], []
    for r in range(n):
        dn, dd, da = [], [], []
        for c in range(n):
            wx = x1 + (mx[0] - x1) * c / (n - 1); wy = y1 + (mx[1] - y1) * r / (n - 1)
            h = max(0.0, height(wx, wy))
            dn.append('0 0 1'); dd.append(f'{h:.2f}')
            da.append(f'{min(255.0, h * 1.6):.0f}')
        rows_n.append(' '.join(dn)); rows_d.append(' '.join(dd)); rows_a.append(' '.join(da))
        rows_o.append(' '.join(['0 0 0'] * n))
    block = lambda name, rows: f'\t\t{name}\n\t\t{{\n' + ''.join(f'\t\t"row{i}" "{row}"\n' for i, row in enumerate(rows)) + '\t\t}\n'
    s = f'\t\tdispinfo\n\t\t{{\n\t\t"power" "3"\n\t\t"startposition" "[{x1:g} {y1:g} {z:g}]"\n\t\t"flags" "0"\n\t\t"elevation" "0"\n\t\t"subdiv" "0"\n'
    s += block('normals', rows_n) + block('distances', rows_d) + block('offsets', rows_o)
    s += block('offset_normals', [' '.join(['0 0 1'] * n)] * n) + block('alphas', rows_a)
    s += block('triangle_tags', [' '.join(['9'] * 16)] * 8)
    s += '\t\tallowed_verts\n\t\t{\n\t\t"10" "-1 -1 -1 -1 -1 -1 -1 -1 -1 -1"\n\t\t}\n\t\t}\n'
    return s

world = []
ents = []
def ent(d, solids=''):
    e = 'entity\n{\n' + f'\t"id" "{new_id()}"\n' + kv({k: v for k, v in d.items() if k != '_outputs'})
    if d.get('_outputs'):
        e += '\tconnections\n\t{\n' + ''.join(f'\t"{o}" "{v}"\n' for o, v in d['_outputs']) + '\t}\n'
    ents.append(e + solids + '}\n')

def out_(target, inp, param='', delay=0, times=-1):
    return f'{target}\x1b{inp}\x1b{param}\x1b{delay:g}\x1b{times}'

H = 3072
TOP = 1792
CON = 'concrete/concretefloor001a'
WALL = 'concrete/concretewall008a'
SKY = 'tools/toolsskybox'
NODRAW = 'tools/toolsnodraw'

world.append(box((-H - 64, -H - 64, TOP), (H + 64, H + 64, TOP + 64), SKY))
world.append(box((-H - 64, -H - 64, -640), (-H, H + 64, TOP), SKY))
world.append(box((H, -H - 64, -640), (H + 64, H + 64, TOP), SKY))
world.append(box((-H, -H - 64, -640), (H, -H, TOP), SKY))
world.append(box((-H, H, -640), (H, H + 64, TOP), SKY))
world.append(box((-H - 64, -H - 64, -704), (H + 64, H + 64, -640), NODRAW))

PX1, PX2, PY1, PY2 = 2048, H, -H, -2048
world.append(box((-H, -H, -128), (PX1, H, 0), CON))
world.append(box((PX1, PY2, -128), (H, H, 0), CON))
world.append(box((PX1, PY1, -640), (H, PY2, -576), 'nature/dirtfloor003a' if False else CON))
world.append(box((PX1, PY1, -576), (H, PY2, -48), NODRAW, top='nature/water_canals_water2'))
world.append(box((PX1 - 64, PY1, -640), (PX1, PY2 + 64, -128), WALL))
world.append(box((PX1, PY2, -640), (H, PY2 + 64, -128), WALL))

# collision lane, north edge of the gallery
for i, mat in enumerate(('tools/toolsplayerclip', 'tools/toolsnpcclip', 'tools/toolsclip',
                         'metal/metalgrate013a', 'glass/glasswindowbreak070a')):
    x = -2880 + i * 144
    world.append(box((x - 36, 1640, 0), (x + 36, 1704, 96), mat))
ent({'classname': 'func_detail'}, box((-2196, 1640, 0), (-2124, 1704, 96), WALL))
for i, (kind, keys) in enumerate([
        ('func_brush', {'Solidity': '0', 'StartDisabled': '1'}),
        ('func_brush', {'Solidity': '1'}),
        ('func_brush', {'Solidity': '2', 'StartDisabled': '1'}),
        ('func_door', {'spawnflags': '8', 'movedir': '-90 0 0'}),
        ('func_door', {'movedir': '-90 0 0'}),
        ('func_ladder', {}),
        ('func_clip_vphysics', {})]):
    x = -2016 + i * 144
    if kind != 'func_ladder':
        keys['origin'] = f'{x} 1672 48'
    ent({'classname': kind, 'targetname': f'collision_brush_{i}', **keys},
        box((x - 36, 1640, 0), (x + 36, 1704, 96), 'tools/toolsinvisibleladder' if kind == 'func_ladder' else WALL) +
        (box((x - 36, 1704, 0), (x - 20, 1768, 96), WALL) if i == 4 else ''))
for i, flags in enumerate((2, 4, 8, 14)):
    x = -896 + 160 * i
    tile = dispinfo((x, 1600, 56), (x + 128, 1728, 72), lambda x, y: 0).replace('"flags" "0"', f'"flags" "{flags}"')
    world.append(box((x, 1600, 56), (x + 128, 1728, 72), NODRAW, top=CON, disp_top=tile))
for i, (kind, solid, flags) in enumerate([('prop_dynamic_override', 0, 0), ('prop_dynamic_override', 2, 0),
                                          ('prop_physics', 6, 12), ('prop_physics', 6, 8)]):
    ent({'classname': kind, 'model': 'models/props_junk/wood_crate001a.mdl', 'solid': str(solid),
         'origin': f'{64 + i * 128} 1672 48', 'targetname': f'collision_prop_{i}', 'spawnflags': str(flags),
         'disableshadows': str(i % 2)})

for i, model in enumerate(('props_junk/wood_crate001a', 'props_junk/watermelon01',
                           'props_c17/oildrum001_explosive', 'props_c17/oildrum001')):
    ent({'classname': 'prop_physics', 'targetname': f'pool_prop_{i}', 'model': f'models/{model}.mdl',
         'origin': f'{2200 + i * 220} -2630 20', 'solid': '6'})

TY1, TY2 = 1792, H
def hill(x, y):
    return 140 * (0.5 + 0.5 * math.sin(x / 420.0) * math.cos(y / 300.0)) * min(1.0, (y - TY1) / 400.0)
step = 512
for x in range(-H, H, step):
    for y in range(TY1, TY2, step):
        y2 = min(TY2, y + step)
        world.append(box((x, y, 0), (x + step, y2, 16), NODRAW, top='nature/blendrockgrass004a',
                         disp_top=dispinfo((x, y, 0), (x + step, y2, 16), hill)))

SC = (0, 0, -12000)
S = 16
SR = 1600
sz = SC[2] - 16
world.append(box((-SR - 64, -SR - 64, sz + 1200), (SR + 64, SR + 64, sz + 1264), SKY))
world.append(box((-SR - 64, -SR - 64, sz - 256), (-SR, SR + 64, sz + 1200), SKY))
world.append(box((SR, -SR - 64, sz - 256), (SR + 64, SR + 64, sz + 1200), SKY))
world.append(box((-SR, -SR - 64, sz - 256), (SR, -SR, sz + 1200), SKY))
world.append(box((-SR, SR, sz - 256), (SR, SR + 64, sz + 1200), SKY))
world.append(box((-SR - 64, -SR - 64, sz - 320), (SR + 64, SR + 64, sz - 256), NODRAW))
def skyhill(x, y):
    r = max(abs(x), abs(y))
    if r < 260: return 0.0
    return min(220.0, (r - 260) * 0.35) * (0.7 + 0.3 * math.sin(x / 90.0 + y / 130.0))
sstep = 400
for x in range(-SR, SR, sstep):
    for y in range(-SR, SR, sstep):
        world.append(box((x, y, sz - 32), (x + sstep, y + sstep, sz - 16), NODRAW, top='nature/blendrockgrass004a',
                         disp_top=dispinfo((x, y, sz - 32), (x + sstep, y + sstep, sz - 16), skyhill)))
ent({'classname': 'sky_camera', 'origin': f'{SC[0]} {SC[1]} {SC[2]}', 'scale': str(S), 'fogenable': '1',
     'fogcolor': '170 190 200', 'fogstart': '2000', 'fogend': '12000', 'angles': '0 0 0'})
for i, (px, py) in enumerate([(-700, 900), (800, 1100), (1200, -900), (-1100, -800), (300, 1400), (-1400, 300)]):
    ent({'classname': 'prop_static', 'model': 'models/props_wasteland/rockcliff_cluster01b.mdl' if i % 2 else 'models/props_wasteland/rockcliff01b.mdl',
         'origin': f'{px} {py} {sz + 40}', 'angles': f'0 {i * 50} 0', 'solid': '0', 'modelscale': '1'})

ent({'classname': 'light_environment', 'origin': '0 0 1500', 'angles': '-50 40 0', 'pitch': '-50',
     '_light': '255 238 210 420', '_ambient': '120 140 175 90', '_lightHDR': '-1 -1 -1 1', '_ambientHDR': '-1 -1 -1 1'})
ent({'classname': 'env_sun', 'origin': '0 0 1400', 'angles': '-50 40 0', 'pitch': '-50', 'rendercolor': '255 240 200', 'size': '16', 'overlaysize': '-1'})
ent({'classname': 'env_fog_controller', 'origin': '0 0 1300', 'fogenable': '1', 'fogcolor': '170 190 200', 'fogcolor2': '170 190 200',
     'fogstart': '2500', 'fogend': '14000', 'fogmaxdensity': '0.6', 'farz': '-1', 'fogblend': '0', 'fogdir': '1 0 0', 'angles': '0 0 0'})
ent({'classname': 'shadow_control', 'origin': '0 0 1250', 'angles': '80 30 0', 'color': '80 80 80', 'distance': '120'})
ent({'classname': 'env_tonemap_controller', 'origin': '0 0 1200', 'targetname': 'sc_tonemap'})
ent({'classname': 'water_lod_control', 'origin': '2400 -2400 64', 'cheapwaterstartdistance': '2000', 'cheapwaterenddistance': '5000'})
ent({'classname': 'env_cubemap', 'origin': '2560 -2560 96'})
ent({'classname': 'env_cubemap', 'origin': '0 0 160'})
ent({'classname': 'info_player_start', 'origin': '-2900 -2900 8', 'angles': '0 45 0'})
ent({'classname': 'env_soundscape', 'origin': '0 0 128', 'radius': '-1', 'soundscape': 'coast.outside_beach'})
for i, (lx, ly) in enumerate([(-1500, -1500), (1500, -1500), (-1500, 900), (1500, 900)]):
    ent({'classname': 'light', 'origin': f'{lx} {ly} 420', '_light': '255 220 180 900', '_lightHDR': '-1 -1 -1 1', '_quadratic_attn': '1'})
ent({'classname': 'light_spot', 'origin': '0 -600 600', 'angles': '-90 0 0', 'pitch': '-90', '_light': '200 220 255 2000',
     '_inner_cone': '30', '_cone': '45', '_exponent': '1', '_quadratic_attn': '1', '_lightHDR': '-1 -1 -1 1'})

for i in range(14):
    x = -2700 + i * 400; y = TY1 + 350 + (i % 3) * 260
    mdl = ['models/props_wasteland/rockcliff01b.mdl', 'models/props_wasteland/rockgranite02a.mdl',
           'models/props_foliage/tree_deciduous_01a.mdl', 'models/props_wasteland/rockcliff_cluster01b.mdl'][i % 4]
    ent({'classname': 'prop_static', 'model': mdl, 'origin': f'{x} {y} {hill(x, y) - 8:.0f}', 'angles': f'0 {i * 37 % 360} 0', 'solid': '6', 'skin': '0'})
ent({'classname': 'prop_static', 'model': 'models/props_c17/fence01a.mdl', 'origin': '-2600 1600 0', 'angles': '0 0 0', 'solid': '6'})
ent({'classname': 'prop_static', 'model': 'models/props_wasteland/cargo_container01.mdl', 'origin': '-2200 1600 0', 'angles': '0 90 0', 'solid': '6'})

classes = sorted(c for c in ex if c not in SKIP and c not in BIG)
COLS = 22
CELL = 240
X0, Y0 = -2600, -2850
placed = {}
def place_brush(cls, keys, c):
    x, y = c
    mat = 'tools/toolstrigger' if cls.startswith('trigger_') else \
          'tools/toolsclip' if cls in ('func_clip_vphysics', 'func_vehicleclip') else \
          'tools/toolsnodraw' if cls in ('func_dustmotes', 'func_dustcloud', 'func_smokevolume', 'env_bubbles', 'npc_heli_avoidbox', 'npc_heli_nobomb', 'info_apc_missile_hint') else \
          'glass/glasswindow001b' if cls == 'func_breakable_surf' else \
          'metal/metalwall001a'
    h = 96 if cls not in ('func_door', 'func_door_rotating', 'func_movelinear', 'func_tracktrain', 'func_train') else 128
    sx = 8 if cls in ('func_breakable_surf',) else 48
    d = dict(keys); d.pop('model', None)
    d['origin'] = f'{x} {y} {h / 2 + 4:g}'
    if cls == 'func_breakable_surf':
        d['upperleft'] = f'{x - 48} {y} {h + 4}'; d['upperright'] = f'{x + 48} {y} {h + 4}'
        d['lowerleft'] = f'{x - 48} {y} 4'; d['lowerright'] = f'{x + 48} {y} 4'
        d['error'] = '0'
        solid = box((x - 48, y - 2, 4), (x + 48, y + 2, h + 4), NODRAW)
        parts = solid.split('side\n')
        parts[-1] = parts[-1].replace('tools/toolsnodraw', 'glass/glasswindow001b', 1)
        solid = 'side\n'.join(parts)
    else:
        solid = box((x - sx, y - sx, 4), (x + sx, y + sx, h + 4), mat)
    ent(d, solid)

def place_point(cls, keys, c, z=8):
    x, y = c
    d = dict(keys)
    if d.get('model', '').startswith('*'): d.pop('model')
    try: ox, oy, oz = map(float, keys.get('origin', '0 0 0').split())
    except ValueError: ox = oy = oz = 0.0
    for key in ('point0', 'point1', 'mins', 'maxs', 'position2', 'attachpoint', 'slideaxis', 'hingeaxis', 'axis', 'LookAt'):
        for real in [k for k in d if k.lower() == key.lower()]:
            try:
                px, py, pz = map(float, d[real].split())
                d[real] = f'{x + px - ox:g} {y + py - oy:g} {z + pz - oz:g}'
            except ValueError: pass
    d['origin'] = f'{x} {y} {z}'
    if cls.startswith('npc_'):
        flags = int(d.get('spawnflags', '0') or 0)
        d['spawnflags'] = str(flags & ~(1 | 128 | 2048 | 16))
        d['sleepstate'] = '0'
        if cls == 'npc_antlion': d['startburrowed'] = '0'
        if cls == 'npc_strider': d['target'] = 'walker_0'
        if cls == 'npc_combinegunship':
            d.update(target='flight_0', InitialSpeed='350', origin='-2060 530 1152')
        if cls in ('npc_template_maker', 'npc_maker', 'npc_antlion_template_maker'):
            d['StartDisabled'] = '1'
    if cls.startswith('prop_') or cls.startswith('npc_') or cls.startswith('item_') or cls.startswith('weapon_'):
        d['targetname'] = 'sc_' + cls
    if cls in ('trigger_changelevel',):
        d['spawnflags'] = '2'
    ent(d)

for i, cls in enumerate(classes):
    col, row = i % COLS, i // COLS
    c = (X0 + col * CELL, Y0 + row * CELL)
    keys = ex[cls]['keys']
    if cls in WATER:
        place_point(cls, keys, (2560, -2560), -300); placed[cls] = (2560, -2560); continue
    if ex[cls]['brush']:
        place_brush(cls, keys, c)
    elif cls in CEILING:
        world.append(box((c[0] - 80, c[1] - 80, 176), (c[0] + 80, c[1] + 80, 208), WALL))
        world.append(box((c[0] - 80, c[1] - 88, 0), (c[0] - 72, c[1] - 80, 176), WALL))
        place_point(cls, keys, c, 176)
    else:
        place_point(cls, keys, c)
    placed[cls] = c
rows_used = (len(classes) + COLS - 1) // COLS
grid_top = Y0 + rows_used * CELL

for i, cls in enumerate([b for b in BIG if b in ex]):
    c = (-2500 + i * 440, grid_top + 260)
    place_point(cls, ex[cls]['keys'], c, 8 if cls != 'npc_combinegunship' and cls != 'npc_helicopter' and cls != 'npc_combinedropship' else 700)
    placed[cls] = c

ent({'classname': 'ai_relationship', 'origin': '0 0 64', 'targetname': 'sc_rel_npcs', 'subject': 'sc_npc_*', 'target': 'npc_*',
     'disposition': '3', 'rank': '99', 'radius': '0', 'StartActive': '1', 'Reciprocal': '1'})
ent({'classname': 'ai_relationship', 'origin': '0 0 80', 'targetname': 'sc_rel_player', 'subject': 'npc_*', 'target': 'player',
     'disposition': '3', 'rank': '99', 'radius': '0', 'StartActive': '1', 'Reciprocal': '1'})

AY = -2960
ent({'classname': 'env_global', 'targetname': 'demo_passive', 'globalstate': 'citizens_passive',
     'initialstate': '1', 'spawnflags': '1', 'origin': f'-2700 {AY} 80'})
ent({'classname': 'npc_metropolice', 'targetname': 'test_cop', 'origin': f'-2700 {AY} 8',
     'angles': '0 0 0', 'additionalequipment': 'weapon_pistol'})
ent({'classname': 'npc_citizen', 'targetname': 'test_civilian', 'origin': f'-2570 {AY} 8',
     'angles': '0 180 0', 'citizentype': '1', 'additionalequipment': '0'})
ent({'classname': 'npc_metropolice', 'targetname': 'demo_cop', 'origin': f'-2400 {AY} 8', 'angles': '0 0 0',
     'additionalequipment': 'weapon_stunstick', 'target': 'demo_pc1', 'spawnflags': '0'})
for i in range(4):
    nxt = f'demo_pc{(i + 1) % 4 + 1}'
    ent({'classname': 'path_corner', 'targetname': f'demo_pc{i + 1}', 'target': nxt,
         'origin': f'{[-2400, -2000, -2000, -2400][i]} {[AY, AY, AY + 60, AY + 60][i]} 8',
         '_outputs': [('OnPass', out_('demo_counter', 'Add', '1'))]})
for i, (x, y) in enumerate([(-2500, 530), (-2500, 1440), (-1560, 1440), (-1560, 980)]):
    ent({'classname': 'path_corner', 'targetname': f'walker_{i}', 'target': f'walker_{(i + 1) % 4}',
         'origin': f'{x} {y} 8', 'wait': '1', 'speed': '240',
         '_outputs': [('OnPass', out_('demo_counter', 'Add', '2'))]})
for i, (x, y, z) in enumerate([(-2060, 530, 1152), (-1900, 1920, 1200), (1620, 1900, 1280), (1640, 480, 1140)]):
    ent({'classname': 'path_track', 'targetname': f'flight_{i}', 'target': f'flight_{(i + 1) % 4}',
         'origin': f'{x} {y} {z}', 'speed': str(300 + i * 50),
         '_outputs': [('OnPass', out_('demo_counter', 'Add', '3'))]})
ent({'classname': 'math_counter', 'targetname': 'demo_counter', 'origin': f'-2450 {AY} 64', 'max': '1000'})
ent({'classname': 'npc_citizen', 'targetname': 'demo_waver', 'origin': f'-1700 {AY} 8', 'angles': '0 90 0', 'citizentype': '1', 'spawnflags': '0'})
ent({'classname': 'scripted_sequence', 'targetname': 'demo_wave', 'origin': f'-1700 {AY} 8', 'angles': '0 90 0', 'm_iszEntity': 'demo_waver',
     'm_iszPlay': 'Wave', 'm_flRadius': '0', 'm_fMoveTo': '0', 'spawnflags': '16',
     '_outputs': [('OnEndSequence', out_('demo_wave', 'BeginSequence', '', 2))]})
ent({'classname': 'npc_citizen', 'targetname': 'demo_actor', 'origin': f'-1300 {AY} 8', 'angles': '0 90 0', 'citizentype': '2'})
ent({'classname': 'logic_choreographed_scene', 'targetname': 'demo_scene', 'origin': f'-1300 {AY} 64',
     'SceneFile': 'scenes/trainyard/male01/cit_watchclock_lookleft.vcd', 'target1': 'demo_actor', 'busyactor': '1',
     '_outputs': [('OnCompletion', out_('demo_scene', 'Start', '', 1.5))]})
ent({'classname': 'npc_citizen', 'targetname': 'demo_tmpl', 'origin': f'-900 {AY} 8', 'spawnflags': '2048', 'citizentype': '3'})
ent({'classname': 'npc_template_maker', 'targetname': 'demo_maker', 'origin': f'-900 {AY + 40} 8', 'TemplateName': 'demo_tmpl',
     'MaxNPCCount': '3', 'MaxLiveChildren': '3', 'SpawnFrequency': '4', 'StartDisabled': '0', 'Radius': '96', 'spawnflags': '256',
     '_outputs': [('OnSpawnNPC', out_('demo_counter', 'Add', '100'))]})
ent({'classname': 'npc_vortigaunt', 'targetname': 'demo_leader', 'origin': f'-400 {AY} 8', 'target': 'demo_lp1'})
ent({'classname': 'path_corner', 'targetname': 'demo_lp1', 'target': 'demo_lp2', 'origin': f'-400 {AY} 8'})
ent({'classname': 'path_corner', 'targetname': 'demo_lp2', 'target': 'demo_lp1', 'origin': f'200 {AY} 8'})
ent({'classname': 'npc_citizen', 'targetname': 'demo_follower', 'origin': f'-480 {AY} 8', 'citizentype': '1'})
ent({'classname': 'ai_goal_follow', 'targetname': 'demo_follow', 'origin': f'-450 {AY + 40} 8', 'actor': 'demo_follower',
     'goal': 'demo_leader', 'StartActive': '1', 'Formation': '0'})
ent({'classname': 'npc_combine_s', 'targetname': 'demo_runner', 'origin': f'500 {AY} 8', 'additionalequipment': 'weapon_ar2', 'model': 'models/combine_soldier.mdl'})
ent({'classname': 'info_target', 'targetname': 'demo_goal_a', 'origin': f'1100 {AY} 8'})
ent({'classname': 'info_target', 'targetname': 'demo_goal_b', 'origin': f'500 {AY} 8'})
ent({'classname': 'aiscripted_schedule', 'targetname': 'demo_sched_a', 'origin': f'500 {AY + 40} 8', 'm_iszEntity': 'demo_runner',
     'goalent': 'demo_goal_a', 'schedule': '1', 'forcestate': '0', 'interruptability': '0', 'spawnflags': '4',
     '_outputs': [('OnScheduleDone' if False else 'OnUser1', out_('demo_sched_b', 'StartSchedule', '', 0))]})
ent({'classname': 'aiscripted_schedule', 'targetname': 'demo_sched_b', 'origin': f'540 {AY + 40} 8', 'm_iszEntity': 'demo_runner',
     'goalent': 'demo_goal_b', 'schedule': '2', 'forcestate': '0', 'interruptability': '0', 'spawnflags': '4'})
ent({'classname': 'logic_timer', 'targetname': 'demo_sched_timer', 'origin': f'560 {AY + 60} 8', 'RefireTime': '6', 'StartDisabled': '0',
     'UseRandomTime': '0', '_outputs': [('OnTimer', out_('demo_sched_a', 'StartSchedule', '', 0)), ('OnTimer', out_('demo_sched_b', 'StartSchedule', '', 3))]})
ent({'classname': 'ai_script_conditions', 'targetname': 'demo_cond', 'origin': f'900 {AY + 40} 8', 'Actor': 'demo_runner',
     'StartDisabled': '0', 'MinimumState': '1', 'MaximumState': '3', 'PlayerActorProximity': '0', 'RequiredTime': '0',
     '_outputs': [('OnConditionsSatisfied', out_('demo_counter', 'Add', '10000', 0, 1))]})
ent({'classname': 'prop_physics', 'targetname': 'demo_barrel', 'model': 'models/props_c17/oildrum001_explosive.mdl', 'origin': f'1500 {AY} 8'})
ent({'classname': 'env_explosion', 'targetname': 'demo_boom', 'origin': f'1500 {AY} 24', 'iMagnitude': '0', 'spawnflags': '1'})
ent({'classname': 'logic_relay', 'targetname': 'demo_boom_relay', 'origin': f'1520 {AY + 40} 8',
     '_outputs': [('OnTrigger', out_('demo_barrel', 'Ignite', '', 0)), ('OnTrigger', out_('demo_barrel', 'Break', '', 4))]})

ZC = 360
tour = []
lane_y = list(range(Y0 - 260, grid_top + 400, 480))
for li, ly in enumerate(lane_y):
    xs = (-2800, 2000) if li % 2 == 0 else (2000, -2800)
    tour.append((xs[0], ly, ZC)); tour.append((xs[1], ly, ZC))
tour += [(-1800, grid_top + 500, ZC + 200), (0, grid_top + 300, ZC + 300), (1800, TY1 - 300, ZC + 200),
         (2500, -1500, ZC), (2500, -2100, ZC), (0, -2500, 220), (-2600, -2500, 220)]
for i, (x, y, z) in enumerate(tour):
    d = {'classname': 'path_corner', 'targetname': f'tour_{i}', 'origin': f'{x} {y} {z}', 'speed': '0'}
    if i + 1 < len(tour): d['target'] = f'tour_{i + 1}'
    if i == len(tour) - 1: d['_outputs'] = [('OnPass', out_('sc_tourcam', 'Disable', '', 1))]
    ent(d)
ent({'classname': 'point_viewcontrol', 'targetname': 'sc_tourcam', 'origin': f'{tour[0][0]} {tour[0][1]} {tour[0][2]}', 'angles': '38 90 0',
     'moveto': 'tour_0', 'speed': '420', 'acceleration': '200', 'deceleration': '200', 'wait': '10', 'spawnflags': '12'})
ent({'classname': 'logic_auto', 'origin': '-2950 -2950 64', 'spawnflags': '1',
     '_outputs': [('OnMapSpawn', out_('sc_tourcam', 'Enable', '', 1.0)), ('OnMapSpawn', out_('demo_wave', 'BeginSequence', '', 2)),
                  ('OnMapSpawn', out_('demo_scene', 'Start', '', 3)), ('OnMapSpawn', out_('demo_boom_relay', 'Trigger', '', 20)),
                  ('OnMapSpawn', out_('sc_npc_combinegunship', 'StartPatrol', '', .25)),
                  ('OnMapSpawn', out_('demo_maker', 'Enable', '', 2))]})

vmf = 'versioninfo\n{\n\t"editorversion" "400"\n\t"editorbuild" "8000"\n\t"mapversion" "1"\n\t"formatversion" "100"\n\t"prefab" "0"\n}\n'
vmf += 'visgroups\n{\n}\nviewsettings\n{\n\t"bSnapToGrid" "1"\n\t"bShowGrid" "1"\n\t"bShowLogicalGrid" "0"\n\t"nGridSpacing" "64"\n\t"bShow3DGrid" "0"\n}\n'
vmf += 'world\n{\n\t"id" "1"\n\t"mapversion" "1"\n\t"classname" "worldspawn"\n\t"skyname" "sky_day01_01"\n\t"maxpropscreenwidth" "-1"\n\t"detailvbsp" "detail.vbsp"\n\t"detailmaterial" "detail/detailsprites"\n'
vmf += ''.join(world) + '}\n' + ''.join(ents)
vmf += 'cameras\n{\n\t"activecamera" "-1"\n}\ncordon\n{\n\t"mins" "(-1024 -1024 -1024)"\n\t"maxs" "(1024 1024 1024)"\n\t"active" "0"\n}\n'
open('gphys_showcase.vmf', 'w', newline='\r\n').write(vmf)
json.dump({'placed': placed, 'tour': tour, 'classes': sorted(placed)}, open('layout.json', 'w'), indent=1)
print(len(placed), 'classes placed,', len(ents), 'entities,', len(world), 'world solids,', len(tour), 'tour corners')
