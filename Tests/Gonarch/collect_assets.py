"""Copies what the Gonarch needs out of the Unity project: her own files, a baby headcrab, her mortar and the shared body shader."""
import os
import re
import shutil
import sys
from concurrent.futures import ThreadPoolExecutor

G = "Assets/BundledAssets/GPhys/"
PREFABS = [G + "Prefabs/" + n + ".prefab" for n in ("Gonarch_P", "Mortar_P", "MortarBoom_P", "BabyHeadcrab_P", "Ragdolls/BabyHeadcrabRagdoll_P")]
FOLDERS = [G + "NPCs/Gonarch", G + "Audio/Headcrab", G + "Audio/Gonarch/Lair", G + "Animations/HeadcrabClassic", G + "Animations/HeadcrabBlack"]
FILES = [G + "Models/hunter/" + n for n in ("ministrider_shader.mat", "ministrider_shader.shadergraph", "MinistriderRealtimeLighting.hlsl")]
FILES += [G + "Audio/BigMama/claw_strike%d.wav" % n for n in (1, 2, 3)]
TEXT = (".prefab", ".mat", ".controller", ".asset", ".overridecontroller", ".shadergraph", ".shadersubgraph", ".anim", ".mask", ".physicmaterial")
GUID = re.compile(r'guid(?:\\?")?:\s*(?:\\?")?([0-9a-f]{32})')


def guid_of(path):
    with open(path, encoding="utf-8", errors="ignore") as f:
        found = GUID.search(f.read(400))
    return (found.group(1), path[:-5]) if found else None


def main():
    unity, fixture = sys.argv[1], sys.argv[2]
    metas = [os.path.join(d, f) for d, _, files in os.walk(os.path.join(unity, "Assets")) for f in files if f.endswith(".meta")]
    with ThreadPoolExecutor(16) as pool:
        by_guid = dict(x for x in pool.map(guid_of, metas, chunksize=64) if x)
    stack = [os.path.join(unity, p) for p in PREFABS + FILES]
    for folder in FOLDERS:
        for d, _, files in os.walk(os.path.join(unity, folder)):
            stack += [os.path.join(d, f) for f in files if not f.endswith(".meta")]
    seen = set()
    while stack:
        path = os.path.normpath(stack.pop())
        if path in seen or not os.path.isfile(path) or path.endswith(".cs"):
            continue
        seen.add(path)
        source = path if path.lower().endswith(TEXT) else path + ".meta"
        if os.path.exists(source):
            with open(source, encoding="utf-8", errors="ignore") as f:
                stack += [by_guid[g] for g in set(GUID.findall(f.read())) if g in by_guid]
    old = [p for p in seen if "Models\\Gonarch\\source" in p or "Models\\Gonarch\\textures" in p]
    if old:
        sys.exit("still tied to the old Gonarch: " + ", ".join(old))
    for path in seen:
        out = os.path.join(fixture, os.path.relpath(path, unity))
        os.makedirs(os.path.dirname(out), exist_ok=True)
        shutil.copy2(path, out)
        if os.path.exists(path + ".meta"):
            shutil.copy2(path + ".meta", out + ".meta")
    print(len(seen), "assets copied")


main()
