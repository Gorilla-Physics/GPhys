"""Bakes Garry's Mod's player animations (models/m_anm.mdl) into GPhys' studio animation library format.
Dev-time only: reads the GMod VPK, writes GPhys/Animations/gmod_player_anims.bin (gzip'd GSAL v1), which gets embedded in the DLL.
usage: python -I bake_player_anims.py [path to GarrysMod]"""
import sys, os, site
sys.path[:0] = [site.getusersitepackages(), os.path.dirname(os.path.abspath(__file__))]
import gzip, io, re, struct
from pathlib import Path
from srctools.vpk import VPK
import srcmdl

GMOD = Path(sys.argv[1] if len(sys.argv) > 1 else r'C:\Program Files (x86)\Steam\steamapps\common\GarrysMod')
OUT = Path(__file__).resolve().parents[2] / 'GPhys' / 'Animations' / 'gmod_player_anims.bin'
pack = VPK(GMOD / 'garrysmod' / 'garrysmod_dir.vpk')
srcmdl.get = lambda p: pack[p].read() if p in pack else None

HOLD = ['', '_PISTOL', '_REVOLVER', '_SMG1', '_AR2', '_SHOTGUN', '_RPG', '_PHYSGUN', '_CROSSBOW', '_GRENADE', '_MELEE', '_FIST']
WANT = {f'ACT_HL2MP_{a}{h}' for h in HOLD for a in ('IDLE', 'WALK', 'RUN', 'IDLE_CROUCH', 'WALK_CROUCH', 'JUMP', 'SWIM', 'SWIM_IDLE')}
WANT |= {f'ACT_HL2MP_GESTURE_{a}{h}' for h in HOLD for a in ('RANGE_ATTACK', 'RELOAD')}
WANT |= {'ACT_HL2MP_JUMP_SLAM', 'ACT_LAND', 'ACT_GMOD_NOCLIP_LAYER'}
NAMES = {'reference', 'sit_rollercoaster', 'drive_jeep', 'drive_airboat', 'body_rot_z'}


class W:
    def __init__(self): self.b = io.BytesIO()
    def i(self, *v): self.b.write(struct.pack(f'<{len(v)}i', *v))
    def f(self, *v): self.b.write(struct.pack(f'<{len(v)}f', *v))
    def s(self, t): e = t.encode('utf8'); self.i(len(e)); self.b.write(e)


m = srcmdl.Mdl('models/m_anm.mdl')
keep = []
def add(i):
    if i in keep: return
    keep.append(i)
    for l in m.seqs[i]['autolayers']: add(l['seq'])
for i, s in enumerate(m.seqs):
    if s['activity'] in WANT or s['name'] in NAMES: add(i)
keep.sort()
seq_at = {old: new for new, old in enumerate(keep)}
anims = sorted({a for i in keep for row in m.seqs[i]['anims'] for a in row})
anim_at = {old: new for new, old in enumerate(anims)}

w = W(); blob = io.BytesIO(); seen = {}
w.b.write(b'GSAL'); w.i(1, len(m.bones))
for b in m.bones:
    w.s(b['name']); w.i(b['parent'])
    w.f(*b['pos'], *b['quat'], *b['rot'], *b['posscale'], *b['rotscale'], *b['qalign']); w.i(b['flags'])
w.i(len(m.pose_params))
for p in m.pose_params: w.s(p['name']); w.f(p['start'], p['end'], p['loop'])
w.i(len(m.attachments))
for a in m.attachments: w.s(a['name']); w.i(a['bone']); w.f(*a['local'])
w.i(len(m.ikchains))
for c in m.ikchains: w.s(c['name']); w.i(len(c['links']), *c['links'])
w.i(len(anims))
for ai in anims:
    a = m.anims[ai]
    nf, sf = a['numframes'], a['sectionframes']
    w.s(a['name']); w.f(a['fps']); w.i(a['flags'], nf, sf)
    if sf:
        secs = [(m.i(o), m.i(o + 4), sf + 1) for o in (a['offset'] + a['sectionindex'] + 8 * k for k in range(nf // sf + (2 if nf > sf else 1)))]
    else: secs = [(a['animblock'], a['animindex'], nf)]
    w.i(len(secs))
    for block, index, frames in secs:
        d, o = m.anim_block(block, index, a)
        if d is None: w.i(-1); continue
        st, en = srcmdl.chain_extent(d, o, frames)
        data = d[st:en]
        if data not in seen:
            seen[data] = blob.tell(); blob.write(data); blob.write(b'\0' * (-blob.tell() % 4))
        w.i(seen[data])
    w.i(len(a['movements']))
    for mv in a['movements']: w.i(mv['endframe'], mv['flags']); w.f(mv['v0'], mv['v1'], mv['angle'], *mv['vector'], *mv['position'])
    w.i(0)   # ikrules are all feet, and gorillas don't have any
w.i(len(keep))
for old in keep:
    sq = m.seqs[old]; so = m.i(192) + 212 * old
    w.s(sq['name']); w.s(sq['activity']); w.i(sq['actweight'], sq['flags']); w.f(sq['fadein'], sq['fadeout'])
    gx, gy = sq['groupsize']
    w.i(gx, gy, *sq['paramindex']); w.f(*sq['paramstart'], *sq['paramend'])
    if sq['posekeys']: w.i(1); w.f(*[sq['posekeys'][p][x] for p in range(2) for x in range(gx)])
    else: w.i(0)
    for row in sq['anims']: w.i(*[anim_at[a] for a in row])
    w.f(*sq['weights'])
    w.i(-1, 0, len(sq['autolayers']))
    for l in sq['autolayers']: w.i(seq_at[l['seq']], l['pose'], l['flags']); w.f(l['start'], l['peak'], l['tail'], l['end'])
    w.s(''); w.i(0, m.i(so + 180)); w.f(*struct.unpack_from('<6f', m.d, so + 32))
w.i(blob.tell()); w.b.write(blob.getvalue())
raw = w.b.getvalue()
OUT.write_bytes(gzip.compress(raw, 9, mtime=0))
have = {m.seqs[i]['activity'] for i in keep}
print(f'{len(keep)} sequences, {len(anims)} anims, {len(raw) >> 10} KB -> {OUT.stat().st_size >> 10} KB gz')
print('missing', sorted(WANT - have))
print('autoplay', [(m.seqs[i]['name'], hex(m.seqs[i]['flags'])) for i in keep if m.seqs[i]['flags'] & 8])
