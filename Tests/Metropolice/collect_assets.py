"""Copies Metropolice's bundle assets into an isolated fixture project.

Usage: python collect_assets.py <UnityProject> <Fixture>
Copies the baked face, animation library, textures, stunstick prop, the shared citizen
props, response rules and scene bank, and the material templates.
"""
import os
import shutil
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
                if name.endswith(".meta") or ".sentence." in name:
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

    copy_tree("NPCs/Metropolice")
    copy_tree("NPCs/Citizen/Props")
    for rel in SHARED:
        copy_file(rel, metas=rel != "NPCs/Citizen/ResponseRules.bytes")
    copy_file("Choreo/SourceScenes.bytes")
    print("Metropolice fixture assets copied")


if __name__ == "__main__":
    main()
