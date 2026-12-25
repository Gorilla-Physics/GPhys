"""Bake Valve's w_combine_sniper and the npc_sniper sounds. Dev-time only: reads the HL2 VPKs, writes into GPhysUnity.

Valve's rifle is one static_prop bone with no hand or muzzle, and it points backwards. The hand is borrowed from the
AR2 prop, moved so the two pistol grips line up, and a muzzle bone is added at the end of the barrel."""
import io, re, struct, sys
from pathlib import Path
import numpy as np
from srctools.vpk import VPK
from srctools.vtf import VTF

HL2 = Path('C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2')
NPCS = Path(sys.argv[1] if len(sys.argv) > 1 else 'C:/Users/Admin/GPhysUnity') / 'Assets/BundledAssets/GPhys/NPCs'
PROPS, AUDIO = NPCS / 'Citizen/Props', NPCS / 'CombineSoldier/Audio'
KEY, HAND, HU = 'cit_prop_w_combine_sniper', 'valvebiped.bip01_r_hand', .019
MUZZLE = np.array([0., 1.4, -31.4]) * HU
# middle of the AR2's grip minus the middle of the sniper's, in the AR2's axes.
GRIP = np.array([-5.2, 2.7, 0.]) * HU
TURN = np.array([[0., 0, 1], [0, 1, 0], [-1, 0, 0]])
BASIS = np.array([[0., -1, 0], [0, 0, 1], [1, 0, 0]])
SOUNDS = {
    'npc_sniper_fire': 'sound/npc/sniper/echo1.wav',
    'npc_sniper_sonicboom': 'sound/npc/sniper/sniper1.wav',
    'npc_sniper_reload': 'sound/npc/sniper/reload1.wav',
    'npc_sniper_die': 'sound/npc/combine_soldier/die2.wav',
}


def ar2_hand():
    data = io.BytesIO((PROPS / 'cit_prop_w_irifle.bytes').read_bytes())
    read = lambda f: struct.unpack('<' + f, data.read(struct.calcsize('<' + f)))
    text = lambda: data.read(read('i')[0]).decode()
    assert read('4si') == (b'GSMD', 1)
    text()
    _, count = read('ii')
    for _ in range(count):
        name = text()
        read('i7f')
        m = read('12f')
        read('i')
        if name == HAND: return np.array(m[:9]).reshape(3, 3).T, np.array(m[9:])
    raise SystemExit('The AR2 prop has no hand bone.')


def quat(m):
    w = np.sqrt(max(0, 1 + np.trace(m))) / 2
    if w > 1e-3:
        return (m[2, 1] - m[1, 2]) / (4 * w), (m[0, 2] - m[2, 0]) / (4 * w), (m[1, 0] - m[0, 1]) / (4 * w), w
    values, vectors = np.linalg.eigh(m + m.T)
    return (*vectors[:, -1], 0.)


def bake_model():
    pack = VPK(HL2 / 'ep2/ep2_pak_dir.vpk')
    get = lambda path: pack[path].read()
    mdl, vvd, vtx = (get('models/weapons/w_combine_sniper' + e) for e in ('.mdl', '.vvd', '.dx90.vtx'))
    u = lambda d, o, f: struct.unpack_from('<' + f, d, o)
    i = lambda o, d=mdl: u(d, o, 'i')[0]
    assert i(8) == i(8, vvd) == i(16, vtx) and i(48, vvd) == 0
    rows = np.frombuffer(vvd, '<f4', count=i(16, vvd) * 12, offset=i(56, vvd)).reshape(-1, 12)
    model = i(236) + i(i(236) + 12)
    assert i(model + 72) == 1
    count = u(mdl, model + i(model + 76), '4i')[2]
    rows = rows[:count]
    body = i(32, vtx); vm = body + i(body + 4, vtx); lod = vm + i(vm + 4, vtx); mesh = lod + i(lod + 4, vtx)
    ids = []
    for k in range(i(mesh, vtx)):
        group = mesh + i(mesh + 4, vtx) + 25 * k
        n, vo, _, io_, strips, so = u(vtx, group, '6i')
        remap = [u(vtx, group + vo + 9 * x + 4, 'H')[0] for x in range(n)]
        for h in range(strips):
            size, start, _, _, _, flag = u(vtx, group + so + h * 27, '4ihB')
            assert flag == 1
            ids += [remap[x] for x in u(vtx, group + io_ + start * 2, f'{size}H')]
    ids = np.array(ids).reshape(-1, 3)
    xyz = rows[ids, 4:7]
    facing = np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]) * rows[ids, 7:10].mean(axis=1)
    if np.median(facing.sum(axis=1)) > 0: ids = ids[:, ::-1]

    rot, trans = ar2_hand()
    hand_rot, hand_trans = rot @ TURN, rot @ GRIP + trans
    muzzle_rot = np.diag([-1., 1, -1])
    muzzle_trans = -muzzle_rot @ MUZZLE
    bones = []
    for name, parent, r, t in ((HAND, -1, hand_rot, hand_trans), ('valvebiped.muzzle', 0, muzzle_rot, muzzle_trans)):
        world_rot, world_pos = r.T, -r.T @ t
        if parent < 0: local_rot, local_pos = world_rot, world_pos
        else: local_rot, local_pos = hand_rot @ world_rot, hand_rot @ world_pos + hand_trans
        bones.append((name, parent, local_pos, quat(local_rot), r, t))

    out = io.BytesIO()
    write = lambda f, *v: out.write(struct.pack('<' + f, *v))
    def text(value): write('i', len(value)); out.write(value.encode())
    write('4si', b'GSMD', 1); text(KEY); write('ii', 0, len(bones))
    for name, parent, pos, q, r, t in bones:
        text(name); write('i', parent); write('7f', *pos, *q); write('12fi', *r.T.flat, *t, 0)
    write('i', 0)
    write('iii', 0, 0, 1)
    text('w_sniper'); text(KEY + '_w_sniper'); write('ii', 0, count)
    for row in rows:
        write('3f3h2f6B', *(BASIS @ row[4:7] * HU), *np.rint(BASIS @ row[7:10] * 32767).clip(-32767, 32767).astype(int),
              row[10], 1 - row[11], 0, 0, 0, 255, 0, 0)
    write('i', ids.size); out.write(ids.astype('<i4').tobytes()); write('i', 0)
    (PROPS / (KEY + '.bytes')).write_bytes(out.getvalue())
    VTF.read(io.BytesIO(get('materials/models/weapons/w_sniper/w_sniper.vtf'))).get().to_PIL().save(PROPS / (KEY + '_w_sniper.png'))
    print('rifle', count, 'vertices', len(ids), 'triangles')


def bake_audio():
    pack = VPK(HL2 / 'hl2/hl2_sound_misc_dir.vpk')
    for name, path in SOUNDS.items(): (AUDIO / (name + '.wav')).write_bytes(pack[path].read())
    print('audio', len(SOUNDS))


if __name__ == '__main__':
    bake_model()
    bake_audio()
