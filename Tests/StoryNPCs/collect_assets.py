import os
import shutil
import struct
import sys

SHARED = (
    "NPCs/Citizen/ResponseRules.bytes",
    "Choreo/Citizen/dark_eyeball_l.mat",
    "Choreo/Citizen/dark_eyeball_l.asset",
    "Choreo/Citizen/dark_eyeball_l_basetexture.asset",
    "Choreo/Citizen/dark_eyeball_l_iris.asset",
    "Shaders/Eyes.shadergraph",
    "Shaders/Eyes.hlsl",
    "Models/hunter/ministrider_shader.mat",
    "Models/hunter/ministrider_shader.shadergraph",
    "Models/hunter/MinistriderRealtimeLighting.hlsl",
)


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


def is_story_key(name):
    name = name.lower()
    if "." not in name:
        return False
    pack, local = name.split(".", 1)
    if pack in ("eli_lab", "k_lab", "k_lab2", "breencast"):
        return True
    story = ("eli", "kleiner", "mossman", "breen", "gman", "magnusson")
    if local.startswith(("kl_", "mo_", "mag_", "gman", "eli", "kleiner", "mossman", "breen", "br_")):
        return True
    if pack.startswith(("ep_01", "ep_02", "episode")) and any(s in local for s in story):
        return True
    if pack in ("citadel", "trainride", "outland_ep02", "novaprospekt", "canals", "outland_11", "outland_12", "outtro") and any(s in local for s in story):
        return True
    return False


def story_voices(b):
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
        story = False
        key_count = struct.unpack_from("<i", b, pos)[0]
        pos += 4
        for _ in range(key_count):
            name, pos = read_string(b, pos)
            _, pos = read_string(b, pos)
            if is_story_key(name):
                story = True
        length = struct.unpack_from("<i", b, pos)[0]
        pos += 4 + length
        if story:
            ids.add(clip_id)
    return sorted(ids)


def main():
    unity, fixture = sys.argv[1], sys.argv[2]
    src = os.path.join(unity, "Assets/BundledAssets/GPhys")
    dst = os.path.join(fixture, "Assets/BundledAssets/GPhys")

    def copy_tree(rel, metas=False, skip=()):
        s = os.path.join(src, rel)
        d = os.path.join(dst, rel)
        for root, _, files in os.walk(s):
            sub = os.path.relpath(root, s)
            for name in files:
                if not metas and name.endswith(".meta"):
                    continue
                if any(token in name for token in skip):
                    continue
                out = os.path.join(d, sub, name) if sub != "." else os.path.join(d, name)
                os.makedirs(os.path.dirname(out), exist_ok=True)
                shutil.copy2(os.path.join(root, name), out)

    def copy_file(rel, metas=False):
        for suffix in (("", ".meta") if metas else ("",)):
            s_file = os.path.join(src, rel + suffix)
            if not os.path.exists(s_file):
                continue
            d_file = os.path.join(dst, rel + suffix)
            os.makedirs(os.path.dirname(d_file), exist_ok=True)
            shutil.copy2(s_file, d_file)

    copy_tree("NPCs/StoryNpcs")
    for rel in SHARED:
        copy_file(rel, metas=rel != "NPCs/Citizen/ResponseRules.bytes")
    os.makedirs(os.path.join(dst, "Choreo"), exist_ok=True)
    bank = os.path.join(src, "Choreo/SourceScenes.bytes")
    shutil.copy2(bank, os.path.join(dst, "Choreo/SourceScenes.bytes"))
    ids = story_voices(open(bank, "rb").read())
    voice_src = os.path.join(src, "Choreo/Voice")
    voice_dst = os.path.join(dst, "Choreo/Voice")
    os.makedirs(voice_dst, exist_ok=True)
    copied = 0
    for clip_id in ids:
        wav = os.path.join(voice_src, clip_id + ".wav")
        if os.path.exists(wav):
            shutil.copy2(wav, os.path.join(voice_dst, clip_id + ".wav"))
            copied += 1
    print("Story NPC fixture assets: {} voice lines ({} copied)".format(len(ids), copied))


if __name__ == "__main__":
    main()
