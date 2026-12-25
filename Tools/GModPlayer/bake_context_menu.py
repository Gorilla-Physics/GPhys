"""Bakes what the context menu is drawn with: the bits of GMod's derma skin it needs and every icon16.
Dev-time only: reads the GMod install, writes GPhys/Hud/context_menu.bin (gzip'd), which gets embedded in the DLL.
usage: python bake_context_menu.py [preview.png]"""
import gzip, io, struct, sys
from pathlib import Path
from PIL import Image
from srctools.vpk import VPK

GMOD = Path(r'C:\Program Files (x86)\Steam\steamapps\common\GarrysMod\garrysmod')
OUT = Path(__file__).resolve().parents[2] / 'GPhys' / 'Hud' / 'context_menu.bin'
vpk = VPK(GMOD / 'garrysmod_dir.vpk')
png = lambda path: Image.open(io.BytesIO(vpk[path].read())).convert('RGBA')

# lua/skins/default.lua: x, y, w, h, border.
SKIN = {
    'strip': (0, 128, 127, 21, 8), 'menu': (128, 192, 127, 63, 8), 'hover': (128, 256, 127, 31, 8), 'check': (448, 112, 15, 15, 0), 'arrow': (464, 112, 15, 15, 0),
    'radio': (464, 64, 15, 15, 0), 'radio_on': (448, 64, 15, 15, 0), 'list': (256, 384, 63, 63, 8), 'header': (320, 352, 63, 31, 8),
}
skin = png('materials/gwenskin/gmoddefault.png')
tiles = [(n, skin.crop((x, y, x + w, y + h)), b) for n, (x, y, w, h, b) in SKIN.items()]
tiles += [('white', Image.new('RGBA', (8, 8), (255,) * 4), 0)]
tiles += [('icon64/' + n, png(f'materials/icon64/{n}.png'), 0) for n in ('tool', 'playermodel')]
tiles += sorted(((f.filename[len('materials/'):-4], png(f.filename), 0) for f in vpk if f.filename.startswith('materials/icon16/') and f.filename.endswith('.png')),
                key=lambda t: t[0])

W, x, y, row, at = 1024, 0, 0, 0, []
for name, im, border in tiles:
    if x + im.width + 2 > W: x, y, row = 0, y + row, 0
    at.append((name, x + 1, y + 1, im.width, im.height, border)); x += im.width + 2; row = max(row, im.height + 2)
atlas = Image.new('RGBA', (W, (y + row + 3) // 4 * 4))
for (_, im, _), (_, x, y, w, h, _) in zip(tiles, at):
    # smear the edges outwards, or scaling mixes the neighbours in.
    for dx in (-1, 1, 0):
        for dy in (-1, 1, 0): atlas.paste(im, (x + dx, y + dy))
# clear pixels take a neighbour's colour through the filter, so give them one that doesn't show.
px = atlas.load()
for j in range(atlas.height):
    for i in range(W):
        if px[i, j][3] == 0: px[i, j] = (128, 128, 128, 0)
image = io.BytesIO(); atlas.save(image, 'PNG', optimize=True)
if len(sys.argv) > 1: p = Image.new('RGBA', atlas.size, (90, 120, 90, 255)); p.alpha_composite(atlas); p.save(sys.argv[1])

b = io.BytesIO(); b.write(b'GCM1')
b.write(struct.pack('<i', len(image.getvalue()))); b.write(image.getvalue()); b.write(struct.pack('<i', len(at)))
for name, *r in at: b.write(struct.pack('<B', len(name))); b.write(name.encode()); b.write(struct.pack('<5h', *r))
OUT.write_bytes(gzip.compress(b.getvalue(), 9, mtime=0))
print(atlas.size, len(at), 'tiles', OUT.stat().st_size, 'bytes')
