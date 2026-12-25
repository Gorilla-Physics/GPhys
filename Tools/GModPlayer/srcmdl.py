"""Source .mdl (v44-v48) + .ani + .vvd + .vtx reader for baking HL2 models into Unity.
Ported from SDK 2013 public/studio.h, studio.cpp and bone_setup.cpp. Dev-time only."""
import struct, math
from pathlib import Path
from srctools.vpk import VPK

HL2 = Path(r'C:\Program Files (x86)\Steam\steamapps\common\Half-Life 2')
_packs = None
def packs():
    global _packs
    if _packs is None:
        _packs = [VPK(HL2 / 'hl2' / f'hl2_{s}_dir.vpk') for s in ('misc', 'pak', 'textures', 'sound_misc', 'sound_vo_english')]
        _packs += [VPK(HL2 / 'episodic' / 'ep1_pak_dir.vpk'), VPK(HL2 / 'ep2' / 'ep2_pak_dir.vpk')]
    return _packs

def get(path):
    path = path.lower().replace('\\', '/')
    for v in packs():
        if path in v:
            return v[path].read()
    return None

STUDIO_LOOPING, STUDIO_SNAP, STUDIO_DELTA, STUDIO_AUTOPLAY, STUDIO_POST = 1, 2, 4, 8, 0x10
ANIM_RAWPOS, ANIM_RAWROT, ANIM_ANIMPOS, ANIM_ANIMROT, ANIM_DELTA, ANIM_RAWROT2 = 1, 2, 4, 8, 0x10, 0x20
BONE_FIXED_ALIGNMENT = 0x00100000


def half(h):
    return struct.unpack('<e', struct.pack('<H', h))[0]


def angle_quat(x, y, z):
    sy, cy = math.sin(z * .5), math.cos(z * .5)
    sp, cp = math.sin(y * .5), math.cos(y * .5)
    sr, cr = math.sin(x * .5), math.cos(x * .5)
    srXcp, crXsp = sr * cp, cr * sp
    crXcp, srXsp = cr * cp, sr * sp
    return (srXcp * cy - crXsp * sy, crXsp * cy + srXcp * sy, crXcp * sy - srXsp * cy, crXcp * cy + srXsp * sy)


def quat_align(p, q):
    a = sum((p[i] - q[i]) ** 2 for i in range(4))
    b = sum((p[i] + q[i]) ** 2 for i in range(4))
    return tuple(-c for c in q) if a > b else q


def quat_norm(q):
    l = math.sqrt(sum(c * c for c in q))
    return tuple(c / l for c in q) if l > 0 else (0, 0, 0, 1)


def quat_blend(p, q, t):
    q = quat_align(p, q)
    return quat_norm(tuple((1 - t) * p[i] + t * q[i] for i in range(4)))


class Mdl:
    def __init__(self, path, data=None):
        self.path = path
        d = self.d = data if data is not None else get(path)
        if d is None:
            raise FileNotFoundError(path)
        self.version = self.i(4)
        self.ani = get(path[:-4] + '.ani') if self.i(352) else None
        self.flags = self.i(152)
        self.eye_position = self.f3(80)
        self.hull = (self.f3(104), self.f3(116))
        self.read_bones()
        self.read_attachments()
        self.read_pose_params()
        self.read_ikchains()
        self.read_hitboxes()
        self.read_animdescs()
        self.read_sequences()
        self.includes = [self.rs(self.i(340) + 8 * k + 4, base=self.i(340) + 8 * k) for k in range(self.i(336))]

    # raw readers
    def i(self, o, d=None): return struct.unpack_from('<i', d or self.d, o)[0]
    def f(self, o, d=None): return struct.unpack_from('<f', d or self.d, o)[0]
    def f3(self, o, d=None): return struct.unpack_from('<3f', d or self.d, o)
    def s(self, o, d=None):
        d = d or self.d
        return d[o:d.index(0, o)].decode('latin1')
    def rs(self, field, base=None, d=None):
        """string at base + int(field) (Source's sz*index convention)."""
        base = field if base is None else base
        off = self.i(field, d)
        return self.s(base + off, d) if off else ''

    def read_bones(self):
        self.bones = []
        for k in range(self.i(156)):
            o = self.i(160) + 216 * k
            b = dict(name=self.rs(o), parent=self.i(o + 4), pos=self.f3(o + 32),
                     quat=struct.unpack_from('<4f', self.d, o + 44), rot=self.f3(o + 60),
                     posscale=self.f3(o + 72), rotscale=self.f3(o + 84),
                     pose_to_bone=struct.unpack_from('<12f', self.d, o + 96),
                     qalign=struct.unpack_from('<4f', self.d, o + 144), flags=self.i(o + 160),
                     surfaceprop=self.rs(o + 176, base=o))
            self.bones.append(b)
        self.bone_index = {b['name'].lower(): k for k, b in enumerate(self.bones)}

    def read_attachments(self):
        self.attachments = []
        for k in range(self.i(240)):
            o = self.i(244) + 92 * k
            self.attachments.append(dict(name=self.rs(o), bone=self.i(o + 8), local=struct.unpack_from('<12f', self.d, o + 12)))

    def read_pose_params(self):
        self.pose_params = []
        for k in range(self.i(300)):
            o = self.i(304) + 20 * k
            self.pose_params.append(dict(name=self.rs(o), start=self.f(o + 8), end=self.f(o + 12), loop=self.f(o + 16)))

    def read_ikchains(self):
        self.ikchains = []
        for k in range(self.i(284)):
            o = self.i(288) + 16 * k
            links = [self.i(o + self.i(o + 12) + 28 * j) for j in range(self.i(o + 8))]
            self.ikchains.append(dict(name=self.rs(o), links=links))

    def read_hitboxes(self):
        self.hitboxes = []
        if not self.i(172):
            return
        o = self.i(176)
        for j in range(self.i(o + 4)):
            h = o + self.i(o + 8) + 68 * j
            self.hitboxes.append(dict(bone=self.i(h), group=self.i(h + 4), min=self.f3(h + 8), max=self.f3(h + 20)))

    def read_animdescs(self):
        self.anims = []
        for k in range(self.i(180)):
            o = self.i(184) + 100 * k
            a = dict(offset=o, name=self.rs(o + 4, base=o), fps=self.f(o + 8), flags=self.i(o + 12),
                     numframes=self.i(o + 16), animblock=self.i(o + 52), animindex=self.i(o + 56),
                     numikrules=self.i(o + 60), ikruleindex=self.i(o + 64), animblockikruleindex=self.i(o + 68),
                     sectionindex=self.i(o + 80), sectionframes=self.i(o + 84))
            a['movements'] = []
            for m in range(self.i(o + 20)):
                mo = o + self.i(o + 24) + 44 * m
                a['movements'].append(dict(endframe=self.i(mo), flags=self.i(mo + 4), v0=self.f(mo + 8), v1=self.f(mo + 12),
                                           angle=self.f(mo + 16), vector=self.f3(mo + 20), position=self.f3(mo + 32)))
            self.anims.append(a)

    def read_sequences(self):
        self.seqs = []
        nb = len(self.bones)
        for k in range(self.i(188)):
            o = self.i(192) + 212 * k
            sq = dict(name=self.rs(o + 4, base=o), activity=self.rs(o + 8, base=o), flags=self.i(o + 12),
                      actweight=self.i(o + 20), groupsize=(self.i(o + 68), self.i(o + 72)),
                      paramindex=(self.i(o + 76), self.i(o + 80)), paramstart=(self.f(o + 84), self.f(o + 88)),
                      paramend=(self.f(o + 92), self.f(o + 96)), fadein=self.f(o + 104), fadeout=self.f(o + 108),
                      nextseq=self.i(o + 136))
            sq['events'] = []
            for e in range(self.i(o + 24)):
                eo = o + self.i(o + 28) + 80 * e
                sq['events'].append(dict(cycle=self.f(eo), event=self.i(eo + 4), type=self.i(eo + 8),
                                         options=self.s(eo + 12), name=self.rs(eo + 76, base=eo)))
            gx, gy = sq['groupsize']
            sq['anims'] = [[struct.unpack_from('<h', self.d, o + self.i(o + 60) + 2 * (y * gx + x))[0] for x in range(gx)] for y in range(gy)]
            sq['weights'] = struct.unpack_from(f'<{nb}f', self.d, o + self.i(o + 156)) if nb else ()
            pk = o + self.i(o + 160)
            sq['posekeys'] = [[self.f(pk + 4 * (p * gx + x)) for x in range(gx)] for p in range(2)] if self.i(o + 160) else None
            sq['autolayers'] = []
            for a in range(self.i(o + 148)):
                ao = o + self.i(o + 152) + 24 * a
                seq_i, pose_i = struct.unpack_from('<hh', self.d, ao)
                sq['autolayers'].append(dict(seq=seq_i, pose=pose_i, flags=self.i(ao + 4), start=self.f(ao + 8),
                                             peak=self.f(ao + 12), tail=self.f(ao + 16), end=self.f(ao + 20)))
            kv = self.i(o + 176)
            sq['keyvalues'] = self.d[o + self.i(o + 172):o + self.i(o + 172) + kv].decode('latin1').rstrip('\0') if kv else ''
            self.seqs.append(sq)

    # animation decoding (bone_setup.cpp CalcAnimation for a non-virtual model)
    def anim_block(self, block, index, a):
        if block == -1:
            return None, None
        if block == 0:
            return self.d, a['offset'] + index
        o = self.i(356) + 8 * block
        start = self.i(o)
        return self.ani, start + index

    def anim_ptr(self, a, frame):
        block, index = a['animblock'], a['animindex']
        if a['sectionframes']:
            sf, nf = a['sectionframes'], a['numframes']
            if nf > sf and frame == nf - 1:
                frame, section = 0, nf // sf + 1
            else:
                section = frame // sf
                frame -= section * sf
            so = a['offset'] + a['sectionindex'] + 8 * section
            block, index = self.i(so), self.i(so + 4)
        d, o = self.anim_block(block, index, a)
        return d, o, frame

    @staticmethod
    def extract(d, p, frame, scale, blend):
        if p is None:
            return (0.0, 0.0)
        valid, total = d[p], d[p + 1]
        def val(n): return struct.unpack_from('<h', d, p + 2 * n)[0] * scale
        if total == 1 and valid == 1:
            v = val(1)
            return (v, v)
        k = frame
        while total <= k:
            k -= total
            p += 2 * (valid + 1)
            valid, total = d[p], d[p + 1]
            if total == 0:
                return (0.0, 0.0)
        if valid > k:
            v1 = val(k + 1)
            if valid > k + 1:
                v2 = val(k + 2)
            else:
                v2 = v1 if total > k + 1 else val(valid + 2)
        else:
            v1 = val(valid)
            v2 = v1 if total > k + 1 else val(valid + 2)
        return (v1, v2 if blend else v1)

    def bone_quat(self, d, o, flags, frame, s, b):
        data = o + 4
        if flags & ANIM_RAWROT:
            x, y, zw = struct.unpack_from('<HHH', d, data)
            z, wneg = zw & 0x7fff, zw >> 15
            q = [(x - 32768) / 32768.0, (y - 32768) / 32768.0, (z - 16384) / 16384.0]
            w = math.sqrt(max(0.0, 1 - q[0] ** 2 - q[1] ** 2 - q[2] ** 2))
            return (q[0], q[1], q[2], -w if wneg else w)
        if flags & ANIM_RAWROT2:
            v = struct.unpack_from('<Q', d, data)[0]
            x, y, z, wneg = v & 0x1fffff, (v >> 21) & 0x1fffff, (v >> 42) & 0x1fffff, v >> 63
            q = [(c - 1048576) * (1 / 1048576.5) for c in (x, y, z)]
            w = math.sqrt(max(0.0, 1 - sum(c * c for c in q)))
            return (q[0], q[1], q[2], -w if wneg else w)
        if not flags & ANIM_ANIMROT:
            return (0.0, 0.0, 0.0, 1.0) if flags & ANIM_DELTA else b['quat']
        offs = struct.unpack_from('<3h', d, data)
        ptr = [data + offs[j] if offs[j] > 0 else None for j in range(3)]
        sc = b['rotscale']
        a = [self.extract(d, ptr[j], frame, sc[j], s > .001) for j in range(3)]
        delta = flags & ANIM_DELTA
        e1 = [a[j][0] + (0 if delta else b['rot'][j]) for j in range(3)]
        e2 = [a[j][1] + (0 if delta else b['rot'][j]) for j in range(3)]
        if s > .001 and e1 != e2:
            q = quat_blend(angle_quat(*e1), angle_quat(*e2), s)
        else:
            q = angle_quat(*e1)
        if not delta and b['flags'] & BONE_FIXED_ALIGNMENT:
            q = quat_align(b['qalign'], q)
        return q

    def bone_pos(self, d, o, flags, frame, s, b):
        data = o + 4
        if flags & ANIM_RAWPOS:
            off = data + (6 if flags & ANIM_RAWROT else 0) + (8 if flags & ANIM_RAWROT2 else 0)
            return tuple(half(h) for h in struct.unpack_from('<3H', d, off))
        if not flags & ANIM_ANIMPOS:
            return (0.0, 0.0, 0.0) if flags & ANIM_DELTA else b['pos']
        vp = data + (6 if flags & ANIM_ANIMROT else 0)
        offs = struct.unpack_from('<3h', d, vp)
        out = []
        for j in range(3):
            v1, v2 = self.extract(d, vp + offs[j] if offs[j] > 0 else None, frame, b['posscale'][j], s > .001)
            v = v1 * (1 - s) + v2 * s if s > .001 else v1
            out.append(v + (0 if flags & ANIM_DELTA else b['pos'][j]))
        return tuple(out)

    def frame(self, anim_index, frame_f):
        """Local (pos, quat) per bone at fractional frame, Source space."""
        a = self.anims[anim_index]
        nf = a['numframes']
        frame_f = max(0.0, min(frame_f, nf - 1))
        iframe = int(frame_f)
        s = frame_f - iframe
        d, o, local = self.anim_ptr(a, iframe)
        delta = a['flags'] & STUDIO_DELTA
        rest = [((0, 0, 0), (0, 0, 0, 1)) if delta else (b['pos'], b['quat']) for b in self.bones]
        out = list(rest)
        if d is None:
            return out, False
        while True:
            bone, flags = d[o], d[o + 1]
            nxt = struct.unpack_from('<h', d, o + 2)[0]
            if bone < len(self.bones):
                b = self.bones[bone]
                out[bone] = (self.bone_pos(d, o, flags, local, s, b), self.bone_quat(d, o, flags, local, s, b))
            if not nxt:
                break
            o += nxt
        return out, True

    def ikrules(self, anim_index):
        a = self.anims[anim_index]
        rules = []
        if a['numikrules'] == 0:
            return rules
        if a['ikruleindex']:
            d, base = self.d, a['offset'] + a['ikruleindex']
        elif a['animblockikruleindex'] and self.ani:
            d, base = self.anim_block(a['animblock'], a['animblockikruleindex'], a)
        else:
            return rules
        for k in range(a['numikrules']):
            o = base + 152 * k
            rules.append(dict(type=self.i(o + 4, d), chain=self.i(o + 8, d), bone=self.i(o + 12, d), slot=self.i(o + 16, d),
                              height=self.f(o + 20, d), radius=self.f(o + 24, d), floor=self.f(o + 28, d),
                              start=self.f(o + 76, d), peak=self.f(o + 80, d), tail=self.f(o + 84, d), end=self.f(o + 88, d),
                              contact=self.f(o + 96, d), drop=self.f(o + 100, d), top=self.f(o + 104, d)))
        return rules


# Source (x fwd, y left, z up, right handed) -> Unity (x right, y up, z fwd, left handed)
def u_vec(v): return (-v[1], v[2], v[0])
def u_quat(q): return (q[1], -q[2], -q[0], q[3])


def quat_mul(a, b):
    ax, ay, az, aw = a; bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
            aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def quat_rot(q, v):
    qv = (v[0], v[1], v[2], 0.0)
    conj = (-q[0], -q[1], -q[2], q[3])
    r = quat_mul(quat_mul(q, qv), conj)
    return r[:3]


def world_pose(bones, local):
    """local: list of (pos, quat) in Source space; returns world (pos, quat)."""
    out = []
    for k, b in enumerate(bones):
        p, q = local[k]
        if b['parent'] < 0:
            out.append((p, q))
        else:
            pp, pq = out[b['parent']]
            wp = quat_rot(pq, p)
            out.append(((pp[0] + wp[0], pp[1] + wp[1], pp[2] + wp[2]), quat_mul(pq, q)))
    return out


def stream_end(d, p, frames):
    """byte offset just past an RLE anim value stream covering `frames` frames."""
    k = 0
    while k < frames:
        valid, total = d[p], d[p + 1]
        if total == 0:
            break
        k += total
        p += 2 * (valid + 1)
    return p


def chain_extent(d, o, frames):
    """[start, end) of an mstudioanim_t chain plus every value stream it points at."""
    start, end = o, o
    while True:
        flags = d[o + 1]
        nxt = struct.unpack_from('<h', d, o + 2)[0]
        data = o + 4
        end = max(end, data)
        if flags & ANIM_RAWROT: end = max(end, data + 6)
        if flags & ANIM_RAWROT2: end = max(end, data + 8)
        if flags & ANIM_RAWPOS: end = max(end, data + (6 if flags & ANIM_RAWROT else 0) + (8 if flags & ANIM_RAWROT2 else 0) + 6)
        ptrs = []
        if flags & ANIM_ANIMROT: ptrs.append(data)
        if flags & ANIM_ANIMPOS: ptrs.append(data + (6 if flags & ANIM_ANIMROT else 0))
        for vp in ptrs:
            end = max(end, vp + 6)
            for j, off in enumerate(struct.unpack_from('<3h', d, vp)):
                if off > 0:
                    end = max(end, stream_end(d, vp + off, frames))
        if not nxt:
            break
        o += nxt
    return start, end
