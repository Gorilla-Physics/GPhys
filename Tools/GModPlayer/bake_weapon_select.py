"""Bakes the HL2 weapon selection's icons (HALFLIFE2.ttf), its crosshairs and the brackets around them (HL2crosshairs.ttf), GMod's swep icons, the sounds it and weapon_fists use,
and where the hands of weapon_fists' viewmodel (c_arms_animations.mdl) go.
Dev-time only: reads the HL2 and GMod installs, writes GPhys/Hud/weapon_select.bin (gzip'd), which gets embedded in the DLL.
usage: python -I bake_weapon_select.py [preview.png]"""
import os, sys, site
sys.path[:0] = [site.getusersitepackages(), os.path.dirname(os.path.abspath(__file__))]
import gzip, io, struct
from pathlib import Path
import numpy as np
from PIL import Image, ImageFont, ImageDraw
from srctools.vpk import VPK
from srctools.vtf import VTF
import srcmdl

STEAM = Path(r'C:\Program Files (x86)\Steam\steamapps\common')
GMOD = STEAM / 'GarrysMod' / 'garrysmod'
OUT = Path(__file__).resolve().parents[2] / 'GPhys' / 'Hud' / 'weapon_select.bin'
S = 3   # 640x480 units to atlas pixels, so it's 1:1 at 1440p
TALL, BLUR, SCAN = 64 * S, 5 * S, 2 * S   # WeaponIcons / WeaponIconsSelected in clientscheme.res
SOUNDS = ['weapons/slam/throw', 'common/wpn_select', 'common/wpn_moveselect', 'common/wpn_hudoff', 'common/wpn_denyselect'] + \
         [f'physics/body/body_medium_impact_hard{i}' for i in range(1, 7)]

ttf = GMOD / 'resource' / 'HALFLIFE2.ttf'   # gmod's one has the physgun on h
raw = ttf.read_bytes()
table = {raw[o:o + 4]: struct.unpack_from('>I', raw, o + 8)[0] for o in range(12, 12 + 16 * struct.unpack_from('>H', raw, 4)[0], 16)}
upem = struct.unpack_from('>H', raw, table[b'head'] + 18)[0]
up, down = struct.unpack_from('>HH', raw, table[b'OS/2'] + 74)   # usWinAscent, usWinDescent
size = TALL * upem / (up + down)   # gdi's height is the whole cell, not the em
font = ImageFont.truetype(str(ttf), size)
ascent = TALL * up / (up + down)

def icon(ch):
    wide = font.getlength(ch)
    im = Image.new('L', (round(wide) + 2 * BLUR, TALL))
    ImageDraw.Draw(im).text((BLUR, ascent), ch, font=font, fill=255, anchor='ls')
    return np.asarray(im, np.float32)

# fonteffects.cpp ApplyGaussianBlurToTexture, then ApplyScanlineEffectToTexture. the font is additive so darker and fainter are the same thing.
def glow(a):
    x = np.arange(-BLUR, BLUR + 1)
    sigma = .683 * BLUR
    k = np.exp(-x * x / (2 * sigma * sigma)) / (np.sqrt(2 * np.pi) * sigma)
    for axis in (0, 1): a = np.apply_along_axis(lambda r: np.convolve(r, k, 'same'), axis, a)
    a = np.minimum(a, 255)
    dark = np.arange(a.shape[0]) % SCAN >= SCAN // 2 if SCAN > 2 else np.arange(a.shape[0]) % SCAN != 0
    a[dark] *= .7
    return a

def rgba(alpha):
    out = np.full(alpha.shape + (4,), 255, np.uint8)
    out[..., 3] = alpha.round()
    return Image.fromarray(out, 'RGBA')

def vtf(pack, path):
    t = VTF.read(io.BytesIO(pack[path].read())); t.load()
    return t.get().to_PIL().convert('RGBA')

gmod = VPK(GMOD / 'garrysmod_dir.vpk')
tiles = []
for ch in 'cmdealbgkijh':
    a = icon(ch)
    tiles += [(ch, rgba(a)), (ch + '_s', rgba(glow(a)))]
tiles += [('swep', vtf(gmod, 'materials/weapons/swep.vtf')), ('tool', vtf(gmod, 'materials/vgui/gmod_tool.vtf'))]

hl2 = VPK(STEAM / 'Half-Life 2' / 'hl2' / 'hl2_textures_dir.vpk')   # Panel::DrawBox's corners
tiles += [(f'corner{i}', vtf(hl2, f'materials/vgui/hud/800corner{i}.vtf')) for i in range(1, 5)] + [('white', Image.new('RGBA', (8, 8), (255,) * 4))]

# sprites/crosshairs, 24x24 each. blown up without smoothing and lined up with the mipmaps, so they're sharp at every size.
X = 4
CROSSHAIRS = {'ticks': (24, 0), 'cross': (0, 72), 'dot': (0, 0), 'circle': (72, 48), 'scope': (48, 48),
              'launcher': (48, 72), 'bolt': (0, 96), 'saltire': (72, 24)}
# the one everything really uses, "Q" in the Crosshairs font, 40 tall. too small for a font to get it sharp, so it's drawn.
dots = np.zeros((24, 24), np.float32)
for dx, dy in (10, 10), (0, 10), (20, 10), (10, 2), (10, 18): dots[dy:dy + 2, dx:dx + 2] = 255
tiles.append(('x_dots', rgba(dots.repeat(X, 0).repeat(X, 1))))
sheet = vtf(hl2, 'materials/sprites/crosshairs.vtf').convert('RGB').convert('L')
for name, (cx, cy) in CROSSHAIRS.items():
    a = np.asarray(sheet.crop((cx, cy, cx + 24, cy + 24)).resize((24 * X, 24 * X), Image.NEAREST), np.float32)
    tiles.append(('x_' + name, rgba(np.where(a > 160, 255, 0).astype(np.float32))))   # the grey bits belong to the tile above
# QuickInfo in clientscheme.res, 28 tall.
qttf = GMOD / 'resource' / 'HL2crosshairs.ttf'
qraw = qttf.read_bytes()
qtable = {qraw[o:o + 4]: struct.unpack_from('>I', qraw, o + 8)[0] for o in range(12, 12 + 16 * struct.unpack_from('>H', qraw, 4)[0], 16)}
qup, qdown = struct.unpack_from('>HH', qraw, qtable[b'OS/2'] + 74)
qfont = ImageFont.truetype(str(qttf), 28 * X * struct.unpack_from('>H', qraw, qtable[b'head'] + 18)[0] / (qup + qdown))
for name, ch in ('q_left', '['), ('q_right', ']'), ('q_left_empty', '{'), ('q_right_empty', '}'):
    im = Image.new('L', (round(qfont.getlength(ch) / X) * X, 28 * X))
    ImageDraw.Draw(im).text((0, 28 * X * qup / (qup + qdown)), ch, font=qfont, fill=255, anchor='ls')
    tiles.append((name, rgba(np.asarray(im, np.float32))))

x = y = row = 0; W = 2048; at = []
for name, im in tiles:
    if x + im.width + 4 > W: x, y, row = 0, (y + row + 4 + 7) // 8 * 8, 0
    at.append((name, x, y, im.width, im.height)); x += (im.width + 4 + 7) // 8 * 8; row = max(row, im.height)
atlas = Image.new('RGBA', (W, (y + row + 3) // 4 * 4), (255, 255, 255, 0))
for (name, x, y, w, h), (_, im) in zip(at, tiles): atlas.paste(im, (x, y))
png = io.BytesIO(); atlas.save(png, 'PNG', optimize=True)
if len(sys.argv) > 1:
    p = Image.new('RGB', atlas.size, (30, 30, 34)); p.paste(Image.new('RGB', atlas.size, (255, 220, 0)), mask=atlas.getchannel('A')); p.save(sys.argv[1])

snd = VPK(STEAM / 'Half-Life 2' / 'hl2' / 'hl2_sound_misc_dir.vpk')
def pcm(path):
    b = snd[f'sound/{path}.wav'].read(); pos = 12; fmt = data = None
    while pos + 8 <= len(b):
        tag, n = struct.unpack_from('<4sI', b, pos)
        if tag == b'fmt ': fmt = struct.unpack_from('<HHIIHH', b, pos + 8)
        if tag == b'data': data = b[pos + 8:pos + 8 + n]
        pos += 8 + n + (n & 1)
    assert fmt[0] == 1 and fmt[1] == 1, (path, fmt)
    if fmt[5] == 8: s = (np.frombuffer(data, np.uint8).astype(np.int16) - 128) * 256
    else: s = np.frombuffer(data[:len(data) // 2 * 2], '<i2')
    return fmt[2], s.astype('<i2').tobytes()

w = io.BytesIO()
def s(t): e = t.encode(); w.write(bytes([len(e)]) + e)
w.write(b'GWS2' + struct.pack('<ii', S, len(png.getvalue())) + png.getvalue())
w.write(struct.pack('<i', len(at)))
for name, *r in at: s(name); w.write(struct.pack('<4i', *r))
w.write(struct.pack('<i', len(SOUNDS)))
for path in SOUNDS:
    rate, data = pcm(path)
    s(path.rsplit('/', 1)[1]); w.write(struct.pack('<ii', rate, len(data) // 2) + data)

# hand and its rotation, left then right, seen from the eye in metres.
srcmdl.get = lambda p: gmod[p].read() if p in gmod else None
arms = srcmdl.Mdl('models/weapons/c_arms_animations.mdl')
FISTS = {'fists_draw': 1, 'fists_left': 1, 'fists_right': 1, 'fists_uppercut': 1, 'fists_idle_01': 5, 'fists_idle_02': 5}   # idles barely move
w.write(struct.pack('<i', len(FISTS)))
for seq in arms.seqs:
    if seq['name'] not in FISTS: continue
    a, step = arms.anims[seq['anims'][0][0]], FISTS[seq['name']]
    frames = range(0, a['numframes'], step)
    s(seq['name']); w.write(struct.pack('<fi', a['fps'] / step, len(frames)))
    for f in frames:
        pose = srcmdl.world_pose(arms.bones, arms.frame(seq['anims'][0][0], f)[0])
        for side in 'lr':
            p, q = pose[arms.bone_index[f'valvebiped.bip01_{side}_hand']]
            w.write(struct.pack('<7f', *(c * .019 for c in srcmdl.u_vec(p)), *srcmdl.u_quat(q)))
OUT.write_bytes(gzip.compress(w.getvalue(), 9, mtime=0))
print(f'atlas {atlas.size}, {len(SOUNDS)} sounds, {OUT.stat().st_size >> 10} KB; cell {[(n, a, b) for n, _, _, a, b in at if len(n) == 1]}')
