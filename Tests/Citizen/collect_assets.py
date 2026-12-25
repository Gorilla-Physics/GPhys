"""Copies the citizen's bundle assets into an isolated fixture project.

Usage: python collect_assets.py <UnityProject> <Fixture>
Copies the baked faces, animation libraries, textures, response rules and scene bank, plus the
voice wavs whose sentence keys belong to the citizen (read from the bank's voice table).
"""
import os
import shutil
import struct
import sys

PREFIXES = {"npc_citizen", "ep1_citizen", "citizen"}


def read_string(b, pos):
    shift = 0
    size = 0
    while True:
        x = b[pos]
        pos += 1
        size |= (x & 0x7f) << shift
        if not x & 0x80:
            break
        shift += 7
    return b[pos:pos + size].decode("utf8", "replace"), pos + size


def citizen_voices(b):
    pos = 4
    while True:
        pack, pos = read_string(b, pos)
        if not pack:
            break
        count = struct.unpack_from("<i", b, pos)[0]
        pos += 4
        for _ in range(count):
            pos += 4
            length = struct.unpack_from("<i", b, pos)[0]
            pos += 4 + length
    settings = struct.unpack_from("<i", b, pos)[0]
    pos += 4
    for _ in range(settings):
        _, pos = read_string(b, pos)
        _, pos = read_string(b, pos)
        n = struct.unpack_from("<i", b, pos)[0]
        pos += 4
        for _ in range(n):
            _, pos = read_string(b, pos)
            pos += 8
    voices = struct.unpack_from("<i", b, pos)[0]
    pos += 4
    ids = set()
    for _ in range(voices):
        clip_id, pos = read_string(b, pos)
        citizen = False
        key_count = struct.unpack_from("<i", b, pos)[0]
        pos += 4
        for _ in range(key_count):
            name, pos = read_string(b, pos)
            _, pos = read_string(b, pos)
            prefix = name.split(".")[0].lower()
            if prefix in PREFIXES:
                citizen = True
        length = struct.unpack_from("<i", b, pos)[0]
        pos += 4 + length
        if citizen:
            ids.add(clip_id)
    return sorted(ids)


def main():
    unity, fixture = sys.argv[1], sys.argv[2]
    src = os.path.join(unity, "Assets/BundledAssets/GPhys")
    dst = os.path.join(fixture, "Assets/BundledAssets/GPhys")

    def copy_tree(rel):
        s = os.path.join(src, rel)
        d = os.path.join(dst, rel)
        for root, _, files in os.walk(s):
            sub = os.path.relpath(root, s)
            for name in files:
                if name.endswith(".meta"):
                    continue
                out = os.path.join(d, sub, name) if sub != "." else os.path.join(d, name)
                os.makedirs(os.path.dirname(out), exist_ok=True)
                shutil.copy2(os.path.join(root, name), out)

    copy_tree("NPCs/Citizen")
    for rel in ("Choreo/Citizen/dark_eyeball_l.mat", "Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                "Choreo/Citizen/dark_eyeball_l_iris.asset", "Shaders/Eyes.shadergraph", "Shaders/Eyes.hlsl",
                "Models/hunter/ministrider_shader.mat", "Models/hunter/ministrider_shader.shadergraph",
                "Models/hunter/MinistriderRealtimeLighting.hlsl"):
        for suffix in ("", ".meta"):
            s_file = os.path.join(src, rel + suffix)
            if not os.path.exists(s_file):
                continue
            d_file = os.path.join(dst, rel + suffix)
            os.makedirs(os.path.dirname(d_file), exist_ok=True)
            shutil.copy2(s_file, d_file)
    os.makedirs(os.path.join(dst, "Choreo"), exist_ok=True)
    bank = os.path.join(src, "Choreo/SourceScenes.bytes")
    shutil.copy2(bank, os.path.join(dst, "Choreo/SourceScenes.bytes"))
    ids = citizen_voices(open(bank, "rb").read())
    voice_src = os.path.join(src, "Choreo/Voice")
    voice_dst = os.path.join(dst, "Choreo/Voice")
    os.makedirs(voice_dst, exist_ok=True)
    copied = 0
    for clip_id in ids:
        wav = os.path.join(voice_src, clip_id + ".wav")
        if os.path.exists(wav):
            shutil.copy2(wav, os.path.join(voice_dst, clip_id + ".wav"))
            copied += 1
    for icon in ("Citizen", "Rebel", "Medic", "Refugee"):
        name = "CitizenIcon_" + icon + ".png"
        os.makedirs(os.path.join(dst, "Icons"), exist_ok=True)
        shutil.copy2(os.path.join(src, "Icons", name), os.path.join(dst, "Icons", name))
    print("Citizen fixture assets: {} voice lines ({} copied)".format(len(ids), copied))


if __name__ == "__main__":
    main()
