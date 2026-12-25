import os
import shutil
import sys

SHARED = (
    "Models/hunter/ministrider_shader.mat",
    "Models/hunter/ministrider_shader.shadergraph",
    "Models/hunter/MinistriderRealtimeLighting.hlsl",
)


def copy_tree(src, dst, rel, metas=False):
    s = os.path.join(src, rel)
    d = os.path.join(dst, rel)
    for root, _, files in os.walk(s):
        sub = os.path.relpath(root, s)
        for name in files:
            if not metas and name.endswith(".meta"):
                continue
            out = os.path.join(d, sub, name) if sub != "." else os.path.join(d, name)
            os.makedirs(os.path.dirname(out), exist_ok=True)
            shutil.copy2(os.path.join(root, name), out)


def copy_file(src, dst, rel, metas=False):
    for suffix in (("", ".meta") if metas else ("",)):
        s_file = os.path.join(src, rel + suffix)
        if not os.path.exists(s_file):
            continue
        d_file = os.path.join(dst, rel + suffix)
        os.makedirs(os.path.dirname(d_file), exist_ok=True)
        shutil.copy2(s_file, d_file)


def main():
    unity, fixture = sys.argv[1], sys.argv[2]
    src = os.path.join(unity, "Assets/BundledAssets/GPhys")
    dst = os.path.join(fixture, "Assets/BundledAssets/GPhys")
    for bird in ("Crow", "Pigeon", "Seagull"):
        copy_tree(src, dst, "NPCs/" + bird)
    for rel in SHARED:
        copy_file(src, dst, rel, True)
    print("Bird fixture assets copied")


if __name__ == "__main__":
    main()
