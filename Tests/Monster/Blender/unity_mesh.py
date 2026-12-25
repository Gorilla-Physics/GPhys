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

# Reads a text-serialised Unity mesh asset (.asset, YAML): vertices, normals, UVs, bone weights, triangles per
# sub-mesh and bind poses. Used only to fit the monster's parts to the gorilla and to preview them on it; nothing read
# here is written into the monster's files.

import re
import struct

_SIZES = {0: 4, 1: 2, 2: 1, 3: 1, 4: 2, 5: 2, 6: 1, 7: 1, 8: 2, 9: 2, 10: 4, 11: 4}
_CODES = {0: 'f', 1: 'e', 2: 'B', 3: 'b', 4: 'H', 5: 'h', 6: 'B', 7: 'b', 8: 'H', 9: 'h', 10: 'I', 11: 'i'}
POSITION, NORMAL, TANGENT, COLOR, UV0, UV1 = 0, 1, 2, 3, 4, 5
BLEND_WEIGHT, BLEND_INDICES = 12, 13


class UnityMesh:
    def __init__(self):
        self.name = ''
        self.positions, self.normals, self.uvs, self.colors = [], [], [], []
        self.bone_indices, self.bone_weights = [], []
        self.submeshes = []
        self.bindposes = []


def _block(text, key):
    m = re.search(r'^(\s*)' + re.escape(key) + r':\s*\n', text, re.M)
    if not m:
        return ''
    indent = len(m.group(1))
    out = []
    for line in text[m.end():].split('\n'):
        stripped = line.lstrip(' ')
        lead = len(line) - len(stripped)
        if stripped and lead <= indent and not stripped.startswith('- '):
            break
        if stripped.startswith('- ') and lead < indent:
            break
        out.append(line)
    return '\n'.join(out)


def _value(text, key):
    m = re.search(r'^\s*' + re.escape(key) + r':\s*(.*)$', text, re.M)
    return m.group(1).strip() if m else ''


def load(path):
    with open(path, 'r', encoding='utf-8') as f:
        text = f.read()
    mesh = UnityMesh()
    mesh.name = _value(text, 'm_Name')

    subs = []
    for item in re.split(r'\n\s*- serializedVersion: 2\n', '\n' + _block(text, 'm_SubMeshes'))[1:]:
        subs.append({k: int(_value(item, k)) for k in ('firstByte', 'indexCount', 'topology', 'baseVertex')})

    bind = _block(text, 'm_BindPose')
    for item in re.split(r'\n\s*- ', '\n' + bind)[1:]:
        vals = {k: float(v) for k, v in re.findall(r'(e\d\d):\s*([-\d.eE+]+)', item)}
        if len(vals) == 16:
            mesh.bindposes.append([[vals[f'e{r}{c}'] for c in range(4)] for r in range(4)])

    index_format = int(_value(text, 'm_IndexFormat') or 0)
    ib = bytes.fromhex(_value(text, 'm_IndexBuffer'))
    vd = _block(text, 'm_VertexData')
    count = int(_value(vd, 'm_VertexCount'))
    channels = []
    for item in re.split(r'\n\s*- stream:', vd)[1:]:
        stream = int(item.split('\n')[0].strip())
        channels.append((stream, int(_value(item, 'offset')), int(_value(item, 'format')), int(_value(item, 'dimension'))))
    data = bytes.fromhex(_value(vd, '_typelessdata'))

    strides = {}
    for stream, offset, fmt, dim in channels:
        if dim:
            strides[stream] = max(strides.get(stream, 0), offset + _SIZES[fmt] * dim)
    starts, at = {}, 0
    for stream in sorted(strides):
        starts[stream] = at
        at += strides[stream] * count
        at = (at + 15) // 16 * 16

    def read(channel):
        if channel >= len(channels):
            return None
        stream, offset, fmt, dim = channels[channel]
        if not dim:
            return None
        code = '<' + _CODES[fmt] * dim
        out = []
        base, stride = starts[stream], strides[stream]
        for i in range(count):
            out.append(struct.unpack_from(code, data, base + i * stride + offset))
        return out

    mesh.positions = read(POSITION) or []
    mesh.normals = read(NORMAL) or []
    mesh.uvs = read(UV0) or [(0.0, 0.0)] * count
    mesh.colors = read(COLOR) or []
    w = read(BLEND_WEIGHT)
    b = read(BLEND_INDICES)
    if w and b:
        mesh.bone_weights = [tuple(x) + (0.0,) * (4 - len(x)) for x in w]
        mesh.bone_indices = [tuple(x) + (0,) * (4 - len(x)) for x in b]

    isz = 4 if index_format == 1 else 2
    code = '<I' if isz == 4 else '<H'
    for s in subs:
        idx = [struct.unpack_from(code, ib, s['firstByte'] + i * isz)[0] + s['baseVertex'] for i in range(s['indexCount'])]
        mesh.submeshes.append([tuple(idx[i:i + 3]) for i in range(0, len(idx) - 2, 3)])
    return mesh


if __name__ == '__main__':
    import sys
    m = load(sys.argv[1])
    print(m.name, len(m.positions), 'verts', [len(s) for s in m.submeshes], 'tris per sub-mesh', len(m.bindposes), 'bind poses',
          'weights' if m.bone_weights else 'no weights')
    for si, s in enumerate(m.submeshes):
        vs = sorted({i for t in s for i in t})
        lo = [min(m.positions[i][k] for i in vs) for k in range(3)]
        hi = [max(m.positions[i][k] for i in vs) for k in range(3)]
        print(f'  sub-mesh {si}: {len(vs)} verts, min {[round(v, 3) for v in lo]} max {[round(v, 3) for v in hi]}')
